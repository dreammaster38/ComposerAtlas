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

namespace ComposerAtlas.App;

/// <summary>
/// Finds the state of an instrument: a Cubase state assigned by the user, a stored state, or a new one from the installed plug-in.
/// </summary>
internal sealed class InstrumentStateLoader(string databasePath, IReadOnlyList<PluginAtlasInstrument> inventory, CancellationToken cancellation)
    : IDisposable
{
    private const int ParallelCaptures = 3;
    private readonly Dictionary<string, PluginAtlasInstrument> plugins =
        inventory.ToDictionary(plugin => plugin.ClassId, StringComparer.OrdinalIgnoreCase);
    private readonly string? nucleusLibrary = NucleusCatalog.FindLibrary();
    private readonly SemaphoreSlim slots = new(ParallelCaptures);
    private readonly SemaphoreSlim storeAccess = new(1);
    private readonly ConcurrentDictionary<string, Lazy<Task<NativeInstrumentSource>>> captures = new(StringComparer.OrdinalIgnoreCase);

    private PluginAtlasInstrument Kontakt => plugins.GetValueOrDefault(NucleusCatalog.KontaktClassId)
        ?? new(NucleusCatalog.KontaktClassId, "Kontakt 8", "Native Instruments", "", NucleusCatalog.KontaktModule);

    public static bool IsExpected(Exception error) => error is IOException or UnauthorizedAccessException or InvalidOperationException
        or InvalidDataException or Win32Exception or OverflowException;

    /// <summary>Loads several items at once. An item whose instrument cannot be read yields null.</summary>
    public Task<SavedVst3Preset?[]> LoadAllAsync<T>(IReadOnlyList<T> items, Func<T, string> name, Func<T, Task<SavedVst3Preset?>> load,
        IProgress<(int Done, string Name)> progress)
    {
        var done = 0;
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
        if (patch.Library == NucleusCatalog.Library)
            return new(name, patch, 1, await LoadedPatchAsync(Kontakt, patch));
        return plugins.TryGetValue(patch.Library.LibraryId, out var plugin) ? new(name, patch, 1, await DefaultStateAsync(plugin)) : null;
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

    private async Task<NativeInstrumentSource> LoadedPatchAsync(PluginAtlasInstrument plugin, PatchReference patch)
    {
        var file = new FileInfo(NucleusCatalog.ResolvePatch(nucleusLibrary, patch.RelativePath));
        var stamp = string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"{plugin.Version}|{file.Length}|{file.LastWriteTimeUtc.Ticks}");
        if (await WithStore(store => store.ReadPatchState(patch, stamp)) is { } stored)
            return stored;
        var captured = await Vst3StateCapture.CapturePatchAsync(plugin.ModulePath, plugin.ClassId, file.FullName, cancellation);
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
