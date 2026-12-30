// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Collections.Concurrent;
using System.Text.Json;
using ComposerAtlas.Core;
using ComposerAtlas.Core.Export;

namespace ComposerAtlas.App;

internal sealed record PickerSelection(Template Template, IReadOnlyList<string> Failed, int EmptyKontakt, int Unrouted);
internal sealed record DirectExport(string? Path, int Tracks, IReadOnlyList<string> Skipped);

internal sealed partial class EditorViewModel
{
    /// <summary>Last routing chosen in the quick selection. It applies until the app closes.</summary>
    public AutomaticRouting PickerRouting { get; set; }

    public static string DirectExportFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Composer Atlas", "Cubase-Import");

    public async Task<PickerEntry[]> LoadPickerAsync()
    {
        await EnsureOpusLibrariesAsync();
        try
        {
            if (kontakt is null || spitfire is null)
                await ScanLibrariesAsync();
        }
        // The other instruments stay usable.
        catch (OperationCanceledException) { }
        return await Task.Run(ReadPicker);
    }

    private PickerEntry[] ReadPicker()
    {
        var plugins = Available(() => PluginAtlasInventory.Read());
        var vendors = InstrumentPicker.PluginVendors(plugins);
        var hasRetrologue = vendors.ContainsKey(RetrologueCatalog.ClassId);
        return Available(() => BrowsePluginAtlas(""))
            .Concat(Available(() => Browse("", false)))
            .Concat(Available(() => RetrologueCatalog.Search(""))
                .Where(patch => !hasRetrologue || patch.Reference.RelativePath != RetrologueCatalog.DefaultPreset))
            .Concat(Available(() => BrowseNativePresets("")))
            .Concat(Available(() => BrowseLibraries("")))
            .Select(patch => PickerEntry.FromPatch(patch, vendors)).ToArray();
    }

    /// <summary>The effects that Plugin Atlas found.</summary>
    public static PluginAtlasInstrument[] Effects() => Available(() => PluginAtlasInventory.ReadEffects());

    public Dictionary<string, string> PluginVendors() => InstrumentPicker.PluginVendors(Available(() => PluginAtlasInventory.Read()));

    /// <summary>
    /// Builds tracks for the selection. Instruments whose state cannot be read are reported by name.
    /// Kontakt loads its patches in the background. If that fails, a direct export opens Kontakt without the patch
    /// and a template keeps the open assignment for the later setup.
    /// </summary>
    public Task<PickerSelection> PrepareSelectionAsync(IReadOnlyList<PickerEntry> entries, Func<PickerEntry, string?> folder, bool direct, AutomaticRouting routing, string name,
        IProgress<(int Done, string Name)> progress, CancellationToken cancellation) => Task.Run(async () =>
    {
        var emptyPatches = new ConcurrentDictionary<PatchReference, bool>();
        using var loader = new InstrumentStateLoader(databasePath, Available(() => PluginAtlasInventory.Read()), [], cancellation);
        var prepared = await loader.LoadAllAsync(entries, entry => entry.Patch.Name, PrepareAsync, progress);

        var addition = new TemplateEditor(new Template(name, [], []));
        var failed = new List<string>();
        var folders = new Dictionary<string, string?>(StringComparer.Ordinal);
        var emptyKontakt = 0;
        var kontaktChannel = Editor.Current.Tracks.Count(KontaktCatalog.NeedsKontaktSetup);
        foreach (var (entry, preset) in entries.Zip(prepared))
        {
            string id;
            if (entry.Kind == PickerKind.Opus && preset is null && !(direct && OpusCatalog.IsPlayPatch(entry.Patch.Reference)))
                id = addition.AddInstrumentTrack(new(entry.Patch.Name, entry.Patch.Reference));
            else if (preset is not null)
                id = addition.AddSavedVst3Preset(preset);
            else if (entry.Kind == PickerKind.Kontakt && !direct)
                id = addition.AddInstrumentTrack(new(entry.Patch.Name, entry.Patch.Reference), kontaktChannel++ % 16 + 1);
            else
            {
                failed.Add(entry.Patch.Name);
                continue;
            }
            folders[id] = folder(entry);
            emptyKontakt += emptyPatches.ContainsKey(entry.Patch.Reference) ? 1 : 0;
        }
        var tracks = addition.Current.Tracks.Select(track => track with { Folder = folders[track.Id] }).ToArray();
        // A direct export stands alone. Tracks for the template continue its colors and use its hall channels.
        var (template, unrouted) = TrackRouting.RouteByFamily(addition.Current with
        {
            Tracks = AssignColors(tracks, direct ? [] : Editor.Current.Tracks),
            Halls = direct ? null : TrackRouting.Halls(Editor.Current)
        }, routing);
        return new PickerSelection(template, failed, emptyKontakt, unrouted);

        async Task<SavedVst3Preset?> PrepareAsync(PickerEntry entry)
        {
            var patch = entry.Patch;
            // The export of the template loads PLAY patches later.
            if (entry.Kind == PickerKind.Opus && !(direct && OpusCatalog.IsPlayPatch(patch.Reference)))
                return null;
            if (entry.Kind == PickerKind.SavedPreset)
                return await loader.ReadNativePresetAsync(patch.Reference);
            try { return await loader.LoadAsync(patch.Name, patch.Reference); }
            catch (Exception error) when (entry.Kind == PickerKind.Kontakt && InstrumentStateLoader.IsExpected(error))
            {
                emptyPatches[patch.Reference] = true;
                return direct ? await loader.EmptyKontaktAsync(patch.Name, patch.Reference) : null;
            }
        }
    }, cancellation);

    /// <summary>
    /// Loads the instruments and insert effects that exported channels only name, so that Cubase creates them on import.
    /// The open template stays unchanged. A track whose instrument cannot be loaded keeps its open setup.
    /// </summary>
    public async Task<Template> LoadMissingPluginsAsync(Template snapshot, IProgress<(int Done, string Name)> progress,
        CancellationToken cancellation)
    {
        if (snapshot.Tracks.Any(track => OpusCatalog.IsPlayPatch(track.Patch)))
            await EnsureOpusLibrariesAsync();
        return await Task.Run(() => LoadMissingAsync(snapshot, progress, cancellation), cancellation);
    }

    private async Task<Template> LoadMissingAsync(Template snapshot, IProgress<(int Done, string Name)> progress, CancellationToken cancellation)
    {
        var missing = MissingInstruments.Find(snapshot);
        using var loader = new InstrumentStateLoader(databasePath, Available(() => PluginAtlasInventory.Read()),
            Effects(), cancellation);
        var loaded = await loader.LoadAllAsync(missing, track => track.Name, track => loader.LoadAsync(track.Name, track.Patch), progress);
        var effects = MissingEffects.Find(snapshot);
        var states = await loader.LoadAllAsync(effects, effect => effect.PluginName, loader.LoadEffectAsync, progress, missing.Length);
        var complete = MissingInstruments.Apply(snapshot, missing.Zip(loaded).Where(item => item.Second is not null)
            .ToDictionary(item => item.First.Id, item => item.Second!, StringComparer.Ordinal));
        return MissingEffects.Apply(complete, effects.Zip(states).Where(item => item.Second is not null)
            .ToDictionary(item => item.First.ClassId, item => item.Second!, StringComparer.OrdinalIgnoreCase));
    }

    public async Task<DirectExport> ExportSelectionAsync(PickerSelection selection, bool german)
    {
        var skipped = selection.Failed.ToList();
        if (selection.Template.Tracks.Count == 0)
            return new(null, 0, skipped);
        var target = ExportTarget;
        var extension = target == CubaseExportTarget.Pro ? "xml" : "dawproject";
        var review = await ReviewCubaseExportAsync(selection.Template, target);
        if (review.ExceedsLimits)
            throw new CubaseLimitException(review.Issues.Where(issue => issue.ExceedsLimit).ToArray());
        var ready = review.ReadyTemplate.Tracks.Select(track => track.Id).ToHashSet(StringComparer.Ordinal);
        skipped.AddRange(selection.Template.Tracks.Where(track => !ready.Contains(track.Id)).Select(track => track.Name));
        if (ready.Count == 0)
            return new(null, 0, skipped);
        var folder = Directory.CreateDirectory(DirectExportFolder).FullName;
        var path = Path.Combine(folder, $"{selection.Template.Name}.{extension}");
        for (var number = 2; File.Exists(path); number++)
            path = Path.Combine(folder, $"{selection.Template.Name} ({number}).{extension}");
        await ExportCubaseAsync(review.ReadyTemplate, path, target, package: false, german);
        return new(path, ready.Count, skipped);
    }

    /// <summary>Checks the number of tracks before instruments are loaded, which can take minutes.</summary>
    public void CheckSelectionSize(int count, bool direct)
    {
        var limits = CubaseLimits.For(ExportTarget);
        var tracks = count + (direct ? 0 : CubaseChannelUsage.Of(Editor.Current).Tracks);
        var issues = new CubaseChannelUsage(tracks, 0, 0, []).Exceeded(limits, Editor.Current.Name);
        if (issues.Count != 0)
            throw new CubaseLimitException(issues);
    }

    private static InstrumentTrack[] AssignColors(IReadOnlyList<InstrumentTrack> added, IReadOnlyList<InstrumentTrack> existing)
    {
        var vendors = Available(() => PluginAtlasInventory.Read())
            .ToDictionary(plugin => plugin.ClassId, plugin => plugin.Vendor, StringComparer.OrdinalIgnoreCase);
        return TrackColors.Assign(added, existing, ReadCubasePalette().Colors, track =>
            vendors.GetValueOrDefault(track.NativeSource?.ClassId ?? track.Patch.Library.LibraryId)
                ?? track.NativeSource?.PluginName ?? track.Patch.Library.LibraryId);
    }

    private static bool IsUnavailable(Exception error) => error is IOException or UnauthorizedAccessException or JsonException
        or InvalidDataException or Microsoft.Data.Sqlite.SqliteException;

    // One unavailable library must not hide the others.
    private static T[] Available<T>(Func<T[]> read)
    {
        try { return read(); }
        catch (Exception error) when (IsUnavailable(error)) { return []; }
    }
}
