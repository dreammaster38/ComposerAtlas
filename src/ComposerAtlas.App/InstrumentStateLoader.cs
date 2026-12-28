// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Collections.Concurrent;
using System.ComponentModel;
using ComposerAtlas.Core;
using ComposerAtlas.Core.Export;

namespace ComposerAtlas.App;

/// <summary>
/// Finds the state of an instrument: a Cubase state assigned by the user, a stored state, or a new one from the installed plug-in.
/// Insert effects use a stored state or a new one.
/// </summary>
internal sealed class InstrumentStateLoader(string databasePath, IReadOnlyList<PluginAtlasInstrument> inventory,
    IReadOnlyList<PluginAtlasInstrument> effectInventory, CancellationToken cancellation)
    : IDisposable
{
    private const int ParallelCaptures = 3;
    private readonly Dictionary<string, PluginAtlasInstrument> plugins =
        inventory.ToDictionary(plugin => plugin.ClassId, StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, PluginAtlasInstrument> effects =
        effectInventory.ToDictionary(plugin => plugin.ClassId, StringComparer.OrdinalIgnoreCase);
    private readonly Lazy<Dictionary<LibraryReference, string>> kontaktLibraries = new(() => KontaktCatalog.InstrumentRoots());
    private readonly SemaphoreSlim slots = new(ParallelCaptures);
    private readonly SemaphoreSlim storeAccess = new(1);
    private readonly ConcurrentDictionary<string, Lazy<Task<NativeInstrumentSource>>> captures = new(StringComparer.OrdinalIgnoreCase);

    private PluginAtlasInstrument Kontakt => plugins.GetValueOrDefault(KontaktCatalog.KontaktClassId)
        ?? new(KontaktCatalog.KontaktClassId, "Kontakt 8", "Native Instruments", "", KontaktCatalog.KontaktModule);

    private PluginAtlasInstrument Opus => plugins.GetValueOrDefault(OpusCatalog.OpusClassId)
        ?? new(OpusCatalog.OpusClassId, "Opus", "East West", "", OpusCatalog.FindInstallation()?.ModulePath
            ?? throw new FileNotFoundException("The VST3 host or instrument module was not found."));

    public static bool IsExpected(Exception error) => error is IOException or UnauthorizedAccessException or InvalidOperationException
        or InvalidDataException or Win32Exception or OverflowException;

    /// <summary>Loads several items at once. An item whose plug-in cannot be read yields null.</summary>
    public Task<TResult?[]> LoadAllAsync<T, TResult>(IReadOnlyList<T> items, Func<T, string> name, Func<T, Task<TResult?>> load,
        IProgress<(int Done, string Name)> progress, int done = 0) where TResult : class
    {
        return Task.WhenAll(items.Select(async item =>
        {
            await slots.WaitAsync(cancellation);
            try
            {
                progress.Report((Volatile.Read(ref done), name(item)));
                return await load(item);
            }
            catch (Exception error) when (IsExpected(error)) { return null; }
            finally
            {
                progress.Report((Interlocked.Increment(ref done), name(item)));
                slots.Release();
            }
        }));
    }

    /// <summary>Reads the instrument of a catalog entry. Returns null if its plug-in is unknown.</summary>
    public async Task<SavedVst3Preset?> LoadAsync(string name, PatchReference patch)
    {
        if (patch.Library == RetrologueCatalog.Library)
        {
            var state = await Vst3StateCapture.CaptureAsync(RetrologueCatalog.ModulePath, RetrologueCatalog.ClassId,
                RetrologueCatalog.ResolvePreset(patch.RelativePath), cancellation);
            return new(name, patch, 1, state.CreateInstrument("Retrologue", RetrologueCatalog.ClassId));
        }
        // A Cubase state assigned by the user takes precedence.
        if (await WithStore(store => store.ReadCatalogBinding(new(name, patch, false, false, null))) is { } assigned)
            return assigned;
        if (KontaktCatalog.IsPatch(patch))
            return new(name, patch, 1, await LoadedPatchAsync(Kontakt, patch, KontaktCatalog.ResolvePatch(kontaktLibraries.Value, patch)));
        if (SpitfireCatalog.FindPlugin(patch) is { } spitfire)
        {
            var preset = SpitfireCatalog.ResolvePatch(SpitfireCatalog.PresetRoots(), patch);
            var installed = plugins.GetValueOrDefault(spitfire.ClassId)
                ?? new(spitfire.ClassId, spitfire.Name, SpitfireCatalog.Vendor, "", spitfire.ModulePath);
            return new(name, patch, 1, await LoadedPatchAsync(installed, patch, preset, () => Vst3StateCapture.CaptureStateAsync(
                installed.ModulePath, installed.ClassId, SpitfireCatalog.ReadState(preset, spitfire), cancellation)));
        }
        if (OpusCatalog.IsPlayPatch(patch))
            return new(name, patch, 1, await LoadedPatchAsync(Opus, patch,
                OpusCatalog.ResolvePatch(await WithStore(store => store.InstrumentRoots()), patch)));
        return plugins.TryGetValue(patch.Library.LibraryId, out var plugin) ? new(name, patch, 1, await DefaultStateAsync(plugin)) : null;
    }

    /// <summary>Reads the default state of an effect. Returns null if the plug-in is not installed.</summary>
    public async Task<InsertEffect?> LoadEffectAsync(InsertEffect effect)
    {
        if (!effects.TryGetValue(effect.ClassId, out var plugin))
            return null;
        if (await WithStore(store => store.ReadEffectState(plugin.ClassId, plugin.Version)) is { } stored)
            return stored;
        var captured = await Vst3StateCapture.CaptureEffectAsync(plugin.ModulePath, plugin.ClassId, cancellation);
        var loaded = captured.CreateInsert(plugin.Name, plugin.ClassId);
        await WithStore(store => { store.SaveEffectState(loaded, plugin.Version); return true; });
        return loaded;
    }

    public Task<SavedVst3Preset> ReadNativePresetAsync(PatchReference patch) => WithStore(store => store.ReadNativePreset(patch));

    public async Task<SavedVst3Preset> EmptyKontaktAsync(string name, PatchReference patch) =>
        new(name, patch, 1, await DefaultStateAsync(Kontakt));

    public void Dispose()
    {
        slots.Dispose();
        storeAccess.Dispose();
    }

    // Many entries can share one plug-in, which is then read only once.
    private Task<NativeInstrumentSource> DefaultStateAsync(PluginAtlasInstrument plugin) =>
        captures.GetOrAdd(plugin.ClassId, _ => new(() => ReadDefaultStateAsync(plugin))).Value;

    private async Task<NativeInstrumentSource> ReadDefaultStateAsync(PluginAtlasInstrument plugin)
    {
        if (await WithStore(store => store.ReadDefaultState(plugin.ClassId, plugin.Version)) is { } stored)
            return stored;
        var captured = await Vst3StateCapture.CaptureAsync(plugin.ModulePath, plugin.ClassId, null, cancellation);
        var source = captured.CreateInstrument(plugin.Name, plugin.ClassId);
        await WithStore(store => { store.SaveDefaultState(source, plugin.Version); return true; });
        return source;
    }

    private async Task<NativeInstrumentSource> LoadedPatchAsync(PluginAtlasInstrument plugin, PatchReference patch, string path,
        Func<Task<CapturedVst3State>>? capture = null)
    {
        var file = new FileInfo(path);
        var stamp = string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"{plugin.Version}|{file.Length}|{file.LastWriteTimeUtc.Ticks}");
        if (await WithStore(store => store.ReadPatchState(patch, stamp)) is { } stored)
            return stored;
        var captured = await (capture?.Invoke() ?? Vst3StateCapture.CapturePatchAsync(plugin.ModulePath, plugin.ClassId, file.FullName, cancellation));
        if (OpusCatalog.IsPatch(patch))
            captured = captured.WithOpusPatch(patch);
        var source = captured.CreateInstrument(plugin.Name, plugin.ClassId);
        await WithStore(store => { store.SavePatchState(patch, stamp, source); return true; });
        return source;
    }

    private async Task<T> WithStore<T>(Func<OpusCatalogStore, T> action)
    {
        await storeAccess.WaitAsync(cancellation);
        try
        {
            using var store = new OpusCatalogStore(databasePath);
            return action(store);
        }
        finally { storeAccess.Release(); }
    }
}
