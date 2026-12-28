// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ComposerAtlas.Core;
using ComposerAtlas.Core.Export;
using Microsoft.Data.Sqlite;

namespace ComposerAtlas.Core.Tests;

internal static class OpusCatalogTests
{
    /// <summary>The Hollywood Strings instrument folder below a test directory.</summary>
    internal static Dictionary<LibraryReference, string> Libraries(string directory) =>
        new() { [OpusCatalog.Library] = Path.Combine(directory, OpusCatalog.InstrumentFolder) };

    public static void Run()
    {
        CheckLibraries();
        CheckEarlierCatalog();
        var temporary = Directory.CreateTempSubdirectory("composer-atlas-catalog-");
        var root = Path.Combine(temporary.FullName, OpusCatalog.LibraryFolder);
        var instruments = Path.Combine(root, OpusCatalog.InstrumentFolder);
        var shorts = Path.Combine(instruments, "1st Violins", "02 Short");
        var celli = Path.Combine(instruments, "Celli");
        var patch = Path.Combine(shorts, "1st Violins Stac RRx14.oib");
        var otherPatch = Path.Combine(celli, "Celli Legato.oib");
        var performance = Path.Combine(shorts, "Setup.opb");
        var config = Path.Combine(temporary.FullName, "LibraryFolders.json");
        var report = Path.Combine(temporary.FullName, "scan.json");
        var module = Path.Combine(temporary.FullName, "Opus.vst3");
        var database = Path.Combine(temporary.FullName, "catalog.sqlite3");
        try
        {
            Directory.CreateDirectory(shorts);
            Directory.CreateDirectory(celli);
            foreach (var file in new[] { patch, otherPatch, performance, module })
                File.WriteAllText(file, "");
            File.WriteAllText(config, JsonSerializer.Serialize(new
            {
                libraryFolders = new[] { new { path = temporary.FullName } }
            }));

            var standalone = OpusCatalog.Open(libraryConfiguration: config);
            Check(standalone.Count == 2, "Only native .oib patches must be indexed.");
            var found = standalone.Search("short RRX14").Single();
            Check(found.Reference == new PatchReference(new LibraryReference("eastwest", "hollywood-strings"),
                "1st Violins/02 Short/1st Violins Stac RRx14.oib"), "Expected the portable patch reference from Phase 1.");
            Check(!standalone.Search("unknown").Any(), "An unmatched query must return no patches.");

            File.WriteAllText(report, JsonSerializer.Serialize(new
            {
                protocolVersion = 1,
                modulePath = module,
                classes = new[] { new { classId = OpusCatalog.OpusClassId, version = "1.6.7" } }
            }));
            Check(OpusCatalog.FindInstallation(report) == new OpusInstallation(module, "Plugin Atlas", "1.6.7"),
                "Expected Opus identification from the Plugin Atlas scanner protocol.");
            Check(OpusCatalog.Open(root).Search("").SequenceEqual(standalone.Search("")),
                "A configured path and an explicit path must yield the same catalog.");
            Console.WriteLine("PASS: Opus native patch catalog, token search and Plugin Atlas report.");

            var custom = new PatchReference(OpusCatalog.Library, "Celli/My Patch.oib");
            using (var store = new OpusCatalogStore(database))
            {
                store.Refresh(standalone);
                store.AddCustom("Mein Übergang", custom);
                store.SetFavorite(custom, true);
                store.SetFavorite(found.Reference, true);
            }

            using (var store = new OpusCatalogStore(database))
            {
                Check(store.Count == 3 && store.Libraries().Single() == new OpusLibrary(OpusCatalog.Library, "Hollywood Strings Diamond", instruments), "The initial scan must survive reopening.");
                Check(store.Search("mein übergang", favoritesOnly: true).Single() is
                    { Favorite: true, Custom: true, Available: null }, "Saved custom favorites must be searchable by display name.");
                Check(store.Search("RRx14", favoritesOnly: true).Single() is
                    { Favorite: true, Custom: false, Available: true }, "Imported favorites must survive reopening.");
                File.Delete(patch);
                store.Refresh(OpusCatalog.Open(root));
                Check(store.Search("RRx14", favoritesOnly: true).Single().Available == false,
                    "Refresh must retain a favorite whose file went missing.");
                store.AddCustom("Überarbeiteter Übergang", custom);
                store.SetFavorite(found.Reference, false);
            }

            using (var store = new OpusCatalogStore(database))
            {
                Check(store.Search("", favoritesOnly: true).Single().Name == "Überarbeiteter Übergang",
                    "An edited custom name and a removed favorite must persist after refresh.");
            }
            Console.WriteLine("PASS: SQLite persists scan, custom entries and favorites across reopen and refresh.");
        }
        finally
        {
            foreach (var file in new[] { patch, otherPatch, performance, config, report, module, database })
                File.Delete(file);
            foreach (var folder in new[] { shorts, Path.GetDirectoryName(shorts)!, celli, instruments, root, temporary.FullName })
                if (Directory.Exists(folder))
                    Directory.Delete(folder);
        }
    }

    /// <summary>Several libraries on two drives, with native patches, PLAY patches or no patches at all.</summary>
    private static void CheckLibraries()
    {
        var temporary = Directory.CreateTempSubdirectory("composer-atlas-libraries-");
        try
        {
            string Add(string path, string content = "")
            {
                var file = Path.Combine(temporary.FullName, path);
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.WriteAllText(file, content);
                return file;
            }
            Add("A/EW Hollywood Strings Diamond/Hollywood Strings Opus Instruments/Violins/Same.oib");
            Add("A/EW Hollywood Brass Diamond/Hollywood Brass Instruments/Horns/Old.ewi");
            Add("A/EW Hollywood Brass Diamond/Hollywood Brass Opus Instruments/Violins/Same.oib");
            Add("A/EW Hollywood Orchestrator/HOrch Instruments/Setup.opb");
            Add("A/EW Empty/Readme.txt");
            var drum = Add("B/EW Stormdrum 3/SD3 Instruments/Big Drums/Ocean Drum.ewi");
            Add("B/EW Stormdrum 3/SD3 Samples/Ignored.ewi");
            Add("B/EW Hollywood Brass Diamond/Hollywood Brass Opus Instruments/Second copy.oib");
            var config = Add("LibraryFolders.json", JsonSerializer.Serialize(new
            {
                libraryFolders = new[] { "A", "Disconnected", "B" }.Select(name => new { path = Path.Combine(temporary.FullName, name) })
            }));
            var catalog = OpusCatalog.Open(libraryConfiguration: config);
            var brass = new LibraryReference("eastwest", "hollywood-brass-diamond");
            var storm = new LibraryReference("eastwest", "stormdrum-3");
            Check(catalog.Libraries.Select(library => library.Reference).ToHashSet().SetEquals([OpusCatalog.Library, brass, storm])
                && catalog.Libraries.Single(library => library.Reference == storm).Name == "Stormdrum 3",
                "Every library with patches must be found once, a disconnected folder and empty libraries are skipped.");
            Check(catalog.Search("").Select(patch => patch.Reference).ToHashSet().SetEquals([new(OpusCatalog.Library, "Violins/Same.oib"),
                new(brass, "Violins/Same.oib"), new(storm, "Big Drums/Ocean Drum.ewi")]), "Native Opus patches replace the PLAY patches of the same library.");
            Check(OpusCatalog.Open(Path.Combine(temporary.FullName, "B", "EW Stormdrum 3")).Libraries.Single().Reference == storm,
                "A single library folder can be opened directly.");
            Throws<DirectoryNotFoundException>(() => OpusCatalog.Open(Path.Combine(temporary.FullName, "A", "EW Empty")));

            var database = Path.Combine(temporary.FullName, "catalog.sqlite3");
            using (var store = new OpusCatalogStore(database))
            {
                store.Refresh(catalog);
                store.SetFavorite(new(brass, "Violins/Same.oib"), true);
                Check(store.Search("same", favoritesOnly: true).Single() is { LibraryName: "Hollywood Brass Diamond" } favorite
                    && favorite.Reference.Library == brass, "Equal paths in two libraries must stay separate.");
                Check(store.Search("stormdrum ocean").Single().Reference == new PatchReference(storm, "Big Drums/Ocean Drum.ewi"),
                    "The search must cover the library name.");
                Check(PickerEntry.FromPatch(store.Search("ocean").Single(), new Dictionary<string, string>()) is
                    { Kind: PickerKind.Opus, Vendor: "EastWest", Library: "Stormdrum 3", Folder: "Big Drums" }, "The picker must name the library.");
                CheckPlayPatch(store.InstrumentRoots(), new(storm, "Big Drums/Ocean Drum.ewi"), temporary.FullName);

                store.Refresh(OpusCatalog.Open(Path.Combine(temporary.FullName, "A", "EW Hollywood Brass Diamond")));
                Check(store.Search("").All(patch => patch.Available == true), "Reading one library must not affect the others.");
                Directory.Delete(Path.Combine(temporary.FullName, "B", "EW Stormdrum 3"), recursive: true);
                store.Refresh(OpusCatalog.Open(libraryConfiguration: config));
                Check(store.Search("ocean").Single().Available == false && store.Search("same").All(patch => patch.Available == true),
                    "The patches of a removed library must be marked as missing.");
            }
            Console.WriteLine("PASS: EastWest libraries on several drives, PLAY patches, equal paths and removed libraries.");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            temporary.Delete(recursive: true);
        }
    }

    private static void CheckPlayPatch(Dictionary<LibraryReference, string> roots, PatchReference drum, string directory)
    {
        Check(OpusCatalog.IsPlayPatch(drum) && !OpusCatalog.IsPlayPatch(drum with { RelativePath = "A.oib" })
            && !OpusCatalog.IsPlayPatch(new(new("plugin-atlas", "x"), "A.ewi")), "Only EastWest .ewi files are PLAY patches.");
        Check(File.Exists(OpusCatalog.ResolvePatch(roots, drum)), "The patch file must be found through its library.");
        Throws<InvalidDataException>(() => OpusCatalog.ResolvePatch(roots, drum with { RelativePath = "../Other.ewi" }));
        Throws<FileNotFoundException>(() => OpusCatalog.ResolvePatch(roots, drum with { RelativePath = "Other.ewi" }));
        Throws<InvalidDataException>(() => OpusCatalog.ResolvePatch(null, drum));

        var editor = new TemplateEditor(new("Drums", [], []));
        var id = editor.AddInstrumentTrack(new("Ocean Drum", drum));
        var module = editor.CaptureModule("Drums", [id]);
        Check(module.Tracks.Single().Patch == drum, "Tracks of every EastWest library can be saved as a module.");
        var waiting = CubaseExportValidation.Review(editor.Current, roots, true, true);
        Check(waiting.ReadyTemplate.Tracks.Count == 1 && waiting.Issues.Single() is
            { Kind: CubaseExportIssueKind.OpusSetupRequired, BlocksExport: false } && CubaseSetupPackage.IsNeeded(waiting.ReadyTemplate),
            "Without a loaded state Cubase Pro gets a setup package.");
        Check(CubaseExportValidation.Review(editor.Current, roots, true, true, target: CubaseExportTarget.Artist).ReadyTemplate.Tracks.Count == 0,
            "DAWproject needs the loaded state.");
        var package = Path.Combine(directory, "package.zip");
        CubaseSetupPackage.Export(editor.Current, roots, package, CubaseTrackPalette.Default, german: false);
        using (var zip = ZipFile.OpenRead(package))
        using (var reader = new StreamReader(zip.GetEntry("Cubase-Setup.txt")!.Open()))
            Check(reader.ReadToEnd().Contains("load the patch Big Drums/Ocean Drum.ewi"), "The package must name the patch to load.");

        // Opus stores a dropped patch with its library but without its path.
        var file = Path.Combine(Path.GetDirectoryName(OpusCatalog.ResolvePatch(roots, drum))!, "State.oib");
        using (var stream = File.Create(file))
        {
            stream.Write(new byte[20]);
            using var gzip = new GZipStream(stream, CompressionMode.Compress);
            gzip.Write(Encoding.UTF8.GetBytes("""{"class":"Instrument","name":"Ocean Drum","locator":"//com.eastwest.51//"}"""));
        }
        var component = CubaseArchiveExporter.CreateOpusPreviewState(roots, drum with { RelativePath = "Big Drums/State.oib" });
        File.Delete(file);
        var captured = CapturedVst3State.Parse(["audio-out 3", "event-in 16 MIDI", "READY"], component, []).WithOpusPatch(drum);
        Check(Locator(captured.Component) == "//com.eastwest.51/Big Drums/Ocean Drum.ewi", "The stored state must name its patch.");
        Check(captured.WithOpusPatch(drum with { RelativePath = "Other.ewi" }).Component.SequenceEqual(captured.Component),
            "A complete reference must stay as it is.");
        var editorState = component.AsSpan(component.AsSpan().IndexOf("{\"bounds\":"u8));
        Check(captured.Component.AsSpan().EndsWith(editorState), "The editor settings behind the patch must be kept.");

        var loaded = MissingInstruments.Apply(editor.Current, new Dictionary<string, SavedVst3Preset>
        {
            [id] = new("Ocean Drum", drum, 1, captured.CreateInstrument("Opus", OpusCatalog.OpusClassId))
        });
        var review = CubaseExportValidation.Review(loaded, roots, true, true);
        Check(review.Issues.Count == 0 && loaded.Tracks.Single().Patch == drum, "A loaded patch must be ready for export.");
        var output = Path.Combine(directory, "drums.xml");
        CubaseArchiveExporter.Export(review.ReadyTemplate, roots, output);
        Check(CubaseArchiveImporter.Import(output).Template.Tracks.Single().NativeSource?.ClassId == OpusCatalog.OpusClassId,
            "The exported track must contain Opus with its state.");
        CubaseDawProjectExporter.Export(loaded, roots, Path.Combine(directory, "drums.dawproject"));
    }

    private static string? Locator(byte[] state)
    {
        using var gzip = new GZipStream(new MemoryStream(state, 20, state.Length - 20), CompressionMode.Decompress);
        using var json = new MemoryStream();
        // The editor settings follow directly behind the compressed part.
        try { gzip.CopyTo(json); }
        catch (InvalidDataException) { }
        return JsonNode.Parse(json.ToArray())?["zones"]?[0]?["instrument"]?["locator"]?.GetValue<string>();
    }

    /// <summary>Databases of version 1.1 hold the patches of a single library.</summary>
    private static void CheckEarlierCatalog()
    {
        var database = Path.Combine(Path.GetTempPath(), $"composer-atlas-{Guid.NewGuid():N}.sqlite3");
        try
        {
            using (var connection = new SqliteConnection($"Data Source={database};Pooling=False"))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = """
                    CREATE TABLE opus_patches (relative_path TEXT NOT NULL PRIMARY KEY COLLATE NOCASE, name TEXT NOT NULL,
                        favorite INTEGER NOT NULL DEFAULT 0, custom INTEGER NOT NULL DEFAULT 0, available INTEGER);
                    CREATE TABLE opus_scan (id INTEGER PRIMARY KEY CHECK (id = 1), library_root TEXT NOT NULL);
                    INSERT INTO opus_patches VALUES ('Violins/A.oib', 'A', 1, 0, 1), ('Own/B.oib', 'Mine', 0, 1, NULL);
                    INSERT INTO opus_scan VALUES (1, 'C:\Old');
                    """;
                command.ExecuteNonQuery();
            }
            var favorite = new PatchReference(OpusCatalog.Library, "Violins/A.oib");
            using (var store = new OpusCatalogStore(database))
            {
                Check(store.Libraries().Length == 0 && store.Count == 2, "The catalog of an earlier version must be scanned again.");
                Check(store.Search("", favoritesOnly: true).Single() is { LibraryName: "Hollywood Strings Diamond", Available: true } old
                    && old.Reference == favorite && store.Search("mine").Single() is { Custom: true, Available: null },
                    "Favorites and custom entries must be taken over.");
                store.SetFavorite(favorite, false);
            }
            using (var store = new OpusCatalogStore(database))
                Check(store.Search("", favoritesOnly: true).Length == 0 && store.Count == 2, "Earlier entries must only be taken over once.");
            Console.WriteLine("PASS: The catalog of an earlier version keeps favorites and custom entries.");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(database);
        }
    }

    private static void Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Expected {typeof(T).Name}.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
