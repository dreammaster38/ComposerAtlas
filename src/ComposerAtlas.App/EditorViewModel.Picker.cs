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

    public Task<PickerEntry[]> LoadPickerAsync() => Task.Run(() =>
    {
        var plugins = Available(() => PluginAtlasInventory.Read());
        var vendors = InstrumentPicker.PluginVendors(plugins);
        PickerEntry Entry(StoredPatch patch, PickerKind kind, string library) =>
            PickerEntry.FromPatch(patch, kind, InstrumentPicker.VendorOf(patch, vendors), library);
        var hasRetrologue = vendors.ContainsKey(RetrologueCatalog.ClassId);
        return Available(() => BrowsePluginAtlas("")).Select(patch => Entry(patch, PickerKind.Plugin, patch.Name))
            .Concat(Available(() => Browse("", false, false)).Select(patch => Entry(patch, PickerKind.Opus, "Hollywood Strings Diamond")))
            .Concat(Available(() => RetrologueCatalog.Search(""))
                .Where(patch => !hasRetrologue || patch.Reference.RelativePath != RetrologueCatalog.DefaultPreset)
                .Select(patch => Entry(patch, PickerKind.Retrologue, "Retrologue")))
            .Concat(Available(() => BrowseNativePresets("")).Select(patch => Entry(patch, PickerKind.SavedPreset, patch.NativePluginName ?? "")))
            .Concat(Available(() => BrowseNucleus("", false)).Select(patch => Entry(patch, PickerKind.Nucleus, "Nucleus")))
            .ToArray();
    });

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
        using var loader = new InstrumentStateLoader(databasePath, Available(() => PluginAtlasInventory.Read()), cancellation);
        var prepared = await loader.LoadAllAsync(entries, entry => entry.Patch.Name, PrepareAsync, progress);

        var addition = new TemplateEditor(new Template(name, [], []));
        var failed = new List<string>();
        var folders = new Dictionary<string, string?>(StringComparer.Ordinal);
        var emptyKontakt = 0;
        var kontaktChannel = Editor.Current.Tracks.Count(NucleusCatalog.NeedsKontaktSetup);
        foreach (var (entry, preset) in entries.Zip(prepared))
        {
            string id;
            if (entry.Kind == PickerKind.Opus)
                id = addition.AddInstrumentTrack(new(entry.Patch.Name, entry.Patch.Reference));
            else if (preset is not null)
                id = addition.AddSavedVst3Preset(preset);
            else if (entry.Kind == PickerKind.Nucleus && !direct)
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
            if (entry.Kind == PickerKind.Opus)
                return null;
            if (entry.Kind == PickerKind.SavedPreset)
                return await loader.ReadNativePresetAsync(patch.Reference);
            try { return await loader.LoadAsync(patch.Name, patch.Reference); }
            catch (Exception error) when (entry.Kind == PickerKind.Nucleus && InstrumentStateLoader.IsExpected(error))
            {
                emptyPatches[patch.Reference] = true;
                return direct ? await loader.EmptyKontaktAsync(patch.Name, patch.Reference) : null;
            }
        }
    }, cancellation);

    /// <summary>
    /// Loads the instruments of all exported tracks that only name one, so that Cubase creates the tracks on import.
    /// The open template stays unchanged. A track whose instrument cannot be loaded keeps its open setup.
    /// </summary>
    public Task<Template> LoadMissingInstrumentsAsync(Template snapshot, IProgress<(int Done, string Name)> progress,
        CancellationToken cancellation) => Task.Run(async () =>
    {
        var missing = MissingInstruments.Find(snapshot);
        using var loader = new InstrumentStateLoader(databasePath, Available(() => PluginAtlasInventory.Read()), cancellation);
        var loaded = await loader.LoadAllAsync(missing, track => track.Name, track => loader.LoadAsync(track.Name, track.Patch), progress);
        return MissingInstruments.Apply(snapshot, missing.Zip(loaded).Where(item => item.Second is not null)
            .ToDictionary(item => item.First.Id, item => item.Second!, StringComparer.Ordinal));
    }, cancellation);

    public async Task<DirectExport> ExportSelectionAsync(PickerSelection selection, bool german)
    {
        var skipped = selection.Failed.ToList();
        if (selection.Template.Tracks.Count == 0)
            return new(null, 0, skipped);
        var review = await ReviewCubaseExportAsync(selection.Template);
        var ready = review.ReadyTemplate.Tracks.Select(track => track.Id).ToHashSet(StringComparer.Ordinal);
        skipped.AddRange(selection.Template.Tracks.Where(track => !ready.Contains(track.Id)).Select(track => track.Name));
        if (ready.Count == 0)
            return new(null, 0, skipped);
        var folder = Directory.CreateDirectory(DirectExportFolder).FullName;
        var path = Path.Combine(folder, $"{selection.Template.Name}.xml");
        for (var number = 2; File.Exists(path); number++)
            path = Path.Combine(folder, $"{selection.Template.Name} ({number}).xml");
        await ExportCubaseAsync(review.ReadyTemplate, review.OpusLibraryRoot, path, package: false, german);
        return new(path, ready.Count, skipped);
    }

    private static InstrumentTrack[] AssignColors(IReadOnlyList<InstrumentTrack> added, IReadOnlyList<InstrumentTrack> existing)
    {
        var vendors = Available(() => PluginAtlasInventory.Read())
            .ToDictionary(plugin => plugin.ClassId, plugin => plugin.Vendor, StringComparer.OrdinalIgnoreCase);
        return TrackColors.Assign(added, existing, ReadCubasePalette().Colors, track =>
            vendors.GetValueOrDefault(track.NativeSource?.ClassId ?? track.Patch.Library.LibraryId)
                ?? track.NativeSource?.PluginName ?? track.Patch.Library.LibraryId);
    }

    // One unavailable library must not hide the others.
    private static T[] Available<T>(Func<T[]> read)
    {
        try { return read(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException
            or InvalidDataException or Microsoft.Data.Sqlite.SqliteException) { return []; }
    }
}
