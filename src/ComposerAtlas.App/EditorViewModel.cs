// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using ComposerAtlas.Core;
using ComposerAtlas.Core.Export;
using System.Text.Json;

namespace ComposerAtlas.App;

internal sealed partial class EditorViewModel
{
    private readonly string databasePath;
    private volatile KontaktCatalog? kontakt;
    private volatile StoredPatch[]? spitfire;
    private Task? opusScan;
    private readonly Lock opusAccess = new();
    private readonly Lock libraryAccess = new();

    public EditorViewModel(string initialName)
    {
        databasePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ComposerAtlas", "catalog.sqlite3");
        ReplaceDocument(new Template(initialName, [], []), null);
    }

    public TemplateEditor Editor { get; private set; } = null!;
    public Template Saved { get; private set; } = null!;
    public string? FilePath { get; private set; }
    public bool IsDirty => !ReferenceEquals(Editor.Current, Saved);

    public void New(string name) => ReplaceDocument(new Template(name, [], []), null);

    public StoredPatch[] Browse(string query, bool favoritesOnly)
    {
        using var store = new OpusCatalogStore(databasePath);
        return store.Search(query, favoritesOnly);
    }

    public bool NeedsOpusScan()
    {
        using var store = new OpusCatalogStore(databasePath);
        return store.Libraries().Length == 0;
    }

    /// <summary>Searches the EastWest folders in the background. Callers share a scan that is already running. Called on the UI thread.</summary>
    public Task ScanOpusAsync()
    {
        if (opusScan is not { IsCompleted: false })
            opusScan = Task.Run(() => ReadOpus(null));
        return opusScan;
    }

    // The search paths are read inside the lock, so the last scan always knows the latest ones.
    private void ReadOpus(string? removedFolder)
    {
        lock (opusAccess)
        {
            using var store = new OpusCatalogStore(databasePath);
            if (removedFolder is not null)
                store.Forget(removedFolder);
            store.Refresh(OpusCatalog.Open());
        }
    }

    /// <summary>
    /// Searches the changed folders and returns the number of libraries. A scan that already runs may not know the change, so this always
    /// starts a new one. EastWest libraries do not depend on the registry.
    /// </summary>
    public async Task<int> ApplySearchPathsAsync(bool foldersChanged, string? removedFolder)
    {
        var libraries = ScanLibrariesAsync();
        if (foldersChanged)
        {
            opusScan = Task.Run(() => ReadOpus(removedFolder));
            try { await opusScan; }
            // The folders do not have to contain EastWest libraries.
            catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException) { }
        }
        await libraries;
        return await Task.Run(() => OpusLibraries().Values.Count(Directory.Exists) + (kontakt?.Libraries.Count ?? 0)
            + (spitfire ?? []).DistinctBy(patch => patch.Reference.Library).Count()
            // The first entry is the instrument without a preset.
            + (RetrologueCatalog.Search("").Length > 1 ? 1 : 0));
    }

    public StoredPatch[] BrowseNativePresets(string query)
    {
        using var store = new OpusCatalogStore(databasePath);
        return store.SearchNativePresets(query);
    }

    public PatchReference SaveNativePreset(string name, InstrumentTrack track)
    {
        using var store = new OpusCatalogStore(databasePath);
        return store.SaveNativePreset(name, track);
    }

    public int CountPresetBindings(IEnumerable<PatchReference> presets)
    {
        using var store = new OpusCatalogStore(databasePath);
        return presets.Sum(store.CountBindings);
    }

    public void DeleteNativePresets(IEnumerable<PatchReference> presets)
    {
        using var store = new OpusCatalogStore(databasePath);
        store.DeleteNativePresets(presets);
    }

    /// <summary>Finds the Kontakt libraries and the Spitfire and Retrologue presets. Until then BrowseLibraries returns no patches.</summary>
    public Task ScanLibrariesAsync(bool refresh = false) => Task.Run(() =>
    {
        if (refresh)
            LibrarySearch.Forget();
        lock (libraryAccess)
        {
            kontakt = KontaktCatalog.Open();
            spitfire = SpitfireCatalog.Read();
            RetrologueCatalog.ScanAddedFolders();
        }
    });

    public string KontaktLibraryName(LibraryReference reference) =>
        kontakt?.Libraries.FirstOrDefault(library => library.Reference == reference)?.Name ?? reference.LibraryId;

    public StoredPatch[] BrowseLibraries(string query)
    {
        using var store = new OpusCatalogStore(databasePath);
        var bound = store.CatalogBindings();
        var terms = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return (kontakt?.Patches ?? []).Concat(spitfire ?? []).Where(patch => terms.All(term =>
                patch.Reference.RelativePath.Contains(term, StringComparison.OrdinalIgnoreCase)
                || patch.LibraryName!.Contains(term, StringComparison.OrdinalIgnoreCase)))
            .Select(patch => patch with { HasBoundState = bound.Contains(OpusCatalogStore.BindingKey(patch.Reference)) }).ToArray();
    }

    public StoredPatch[] BrowsePluginAtlas(string query)
    {
        var instruments = PluginAtlasInventory.Read();
        using var store = new OpusCatalogStore(databasePath);
        var bindings = store.CatalogBindings();
        var terms = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return instruments.Where(instrument => terms.All(term => instrument.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
            || instrument.Vendor.Contains(term, StringComparison.OrdinalIgnoreCase)))
            .Select(instrument => new StoredPatch(instrument.Name, instrument.Reference, false, false,
                Path.Exists(instrument.ModulePath), HasBoundState: bindings.Contains(OpusCatalogStore.BindingKey(instrument.Reference)),
                CatalogDetail: $"Plugin Atlas · {instrument.Vendor} · {instrument.Version}")).ToArray();
    }

    public string AddCatalogTracks(IReadOnlyList<StoredPatch> patches)
    {
        var addition = new TemplateEditor(new Template("", [], []));
        using var store = new OpusCatalogStore(databasePath);
        var kontaktCount = Editor.Current.Tracks.Count(KontaktCatalog.NeedsKontaktSetup);
        foreach (var patch in patches)
        {
            if (KontaktCatalog.IsPatch(patch.Reference) || SpitfireCatalog.IsPatch(patch.Reference) || PluginAtlasInventory.IsDiscovered(patch.Reference))
            {
                if (store.ReadCatalogBinding(patch) is { } preset)
                    addition.AddSavedVst3Preset(preset);
                else if (KontaktCatalog.IsPatch(patch.Reference))
                    addition.AddInstrumentTrack(new(patch.Name, patch.Reference), kontaktCount++ % 16 + 1);
                else
                    addition.AddInstrumentTrack(new(patch.Name, patch.Reference));
            }
            else if (patch.NativePluginName is not null)
                addition.AddSavedVst3Preset(store.ReadNativePreset(patch.Reference));
            else
                addition.AddInstrumentTrack(new(patch.Name, patch.Reference));
        }
        Editor.AppendTracks(addition.Current with { Tracks = AssignColors(addition.Current.Tracks, Editor.Current.Tracks) });
        return addition.Current.Tracks[0].Id;
    }

    public void BindCatalogPresets(IReadOnlyList<(CatalogPatch Patch, InstrumentTrack Source)> assignments)
    {
        using var store = new OpusCatalogStore(databasePath);
        store.BindCatalogPresets(assignments);
    }

    /// <summary>Waits for the first scan. Without EastWest the other instruments stay usable.</summary>
    public async Task EnsureOpusLibrariesAsync()
    {
        try
        {
            if (NeedsOpusScan())
                await ScanOpusAsync();
        }
        catch (Exception error) when (IsUnavailable(error)) { }
    }

    public Dictionary<LibraryReference, string> OpusLibraries()
    {
        using var store = new OpusCatalogStore(databasePath);
        return store.InstrumentRoots();
    }

    public async Task OpenAsync(string path)
    {
        var template = await TemplateFile.LoadAsync(path);
        ReplaceDocument(template, path);
    }

    public async Task SaveAsync(string path)
    {
        Editor.SaveProductionCheckpointIfStarted();
        var snapshot = Editor.Current;
        await TemplateFile.SaveAsync(path, snapshot);
        FilePath = path;
        Saved = snapshot;
    }

    /// <summary>The Cubase edition of the user, or null before the first choice. It belongs to the computer, not to the template.</summary>
    public static CubaseExportTarget? ChosenEdition { get; private set; } =
        Enum.GetValues<CubaseExportTarget>().Cast<CubaseExportTarget?>().FirstOrDefault(edition => edition.ToString() == Preference.Load("cubase"));

    /// <summary>Editor, export check, export and quick pick all follow this edition.</summary>
    public static CubaseExportTarget ExportTarget
    {
        get => ChosenEdition ?? CubaseExportTarget.Pro;
        set
        {
            ChosenEdition = value;
            Preference.Save("cubase", value.ToString());
        }
    }

    // Product names stay the same in every language.
    public static string[] EditionNames { get; } = Enum.GetNames<CubaseExportTarget>().Select(name => $"Cubase {name}").ToArray();
    public static string EditionName => EditionNames[(int)ExportTarget];

    public async Task<CubaseExportReview> ReviewCubaseExportAsync(Template snapshot, CubaseExportTarget target)
    {
        if (snapshot.Tracks.Any(track => OpusCatalog.IsPatch(track.Patch)))
            await EnsureOpusLibrariesAsync();
        return await Task.Run(() => ReviewCubaseExport(snapshot, target));
    }

    private CubaseExportReview ReviewCubaseExport(Template snapshot, CubaseExportTarget target)
    {
        IReadOnlySet<string>? atlasClasses = null;
        try { atlasClasses = PluginAtlasInventory.Read().Where(plugin => Path.Exists(plugin.ModulePath))
            .Select(plugin => plugin.ClassId).ToHashSet(StringComparer.OrdinalIgnoreCase); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or InvalidDataException) { }
        return CubaseExportValidation.Review(snapshot, OpusLibraries(), OpusCatalog.FindInstallation() is not null,
            Path.Exists(RetrologueCatalog.ModulePath), snapshot.Tracks.Any(KontaktCatalog.NeedsKontaktSetup) ? KontaktCatalog.InstrumentRoots() : null,
            Path.Exists(KontaktCatalog.KontaktModule), atlasClasses,
            Effects().Where(plugin => Path.Exists(plugin.ModulePath)).Select(plugin => plugin.ClassId).ToHashSet(StringComparer.OrdinalIgnoreCase),
            target);
    }

    public Task ExportCubaseAsync(Template snapshot, string path, CubaseExportTarget target, bool package, bool german)
    {
        return Task.Run(() =>
        {
            var library = OpusLibraries();
            if (target != CubaseExportTarget.Pro)
                CubaseDawProjectExporter.Export(snapshot, library, path);
            else if (package)
                CubaseSetupPackage.Export(snapshot, library, path, ReadCubasePalette(), german);
            else
                CubaseArchiveExporter.Export(snapshot, library, path, ReadCubasePalette());
        });
    }

    public async Task<CubaseImportResult> ImportCubaseAsync(string path)
    {
        var result = await Task.Run(() => CubaseArchiveImporter.Import(path, ReadCubasePalette()));
        Editor.AppendTracks(result.Template);
        return result;
    }

    private static CubaseTrackPalette ReadCubasePalette()
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Steinberg", "Cubase 15_64", "Defaults.xml");
        try { return CubaseTrackPalette.FromCubasePreferences(path); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or InvalidDataException or System.Xml.XmlException)
        {
            return CubaseTrackPalette.Default;
        }
    }

    private void ReplaceDocument(Template template, string? path)
    {
        Editor = new TemplateEditor(template)
        {
            BeforeChange = (current, next) => CubaseChannelUsage.CheckChange(current, next, CubaseLimits.For(ExportTarget))
        };
        Saved = template;
        FilePath = path;
    }
}
