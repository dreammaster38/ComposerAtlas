// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Text;
using System.Text.Json;
using ComposerAtlas.Core;
using Microsoft.Data.Sqlite;

namespace ComposerAtlas.Core.Tests;

internal static class SearchPathTests
{
    public static void Run()
    {
        var directory = Directory.CreateTempSubdirectory("composer-atlas-paths-");
        try
        {
            CheckStorage(directory.CreateSubdirectory("storage").FullName);
            CheckEastWest(directory.CreateSubdirectory("eastwest").FullName);
            CheckOthers(directory.CreateSubdirectory("others").FullName);
            CheckCancellation(directory.CreateSubdirectory("cancel").FullName);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            directory.Delete(recursive: true);
        }
        Console.WriteLine("PASS: shared search folders for all vendors, the registry choice, storage and removal.");
    }

    private static void CheckStorage(string root)
    {
        var file = Path.Combine(root, "settings", "search-paths.json");
        var paths = new SearchPaths(file);
        var folder = Path.Combine(root, "Klänge");
        Check(paths.Folders.Length == 0 && paths.UseRegistry, "Without a file there are no added folders, and the registry is searched.");
        Check(paths.Add(folder + "\\") && !paths.Add(folder.ToUpperInvariant()) && paths.Add(root),
            "Several folders can be added, each only once whatever its spelling.");
        paths.SetSubfolders(folder.ToUpperInvariant(), false);
        paths.UseRegistry = false;
        var reopened = new SearchPaths(file);
        Check(reopened.Folders.SequenceEqual([new(folder, false), new(root)]) && !reopened.UseRegistry,
            "Folders and the registry choice must survive a restart, even if a folder does not exist.");
        paths.Remove(root);
        Check(paths.Folders.SequenceEqual([new(folder, false)]) && !paths.UseRegistry, "Removing a folder must not affect the other settings.");

        using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Check(paths.Folders.Length == 0, "A locked file must not stop the search.");
            Throws<IOException>(() => paths.Add(root));
        }
        Check(paths.Folders.SequenceEqual([new(folder, false)]), "A failed change must keep the stored folders.");
        File.WriteAllText(file, """{"folders":[{"path":"relative"},null,{},{"path":"C:\\Sounds"}]}""");
        Check(paths.Folders.SequenceEqual([new("C:\\Sounds")]) && paths.UseRegistry, "Invalid entries must be skipped. Missing choices mean that subfolders and the registry are searched.");
        File.WriteAllText(file, "broken");
        Check(paths.Folders.Length == 0 && paths.Add(folder), "A damaged file must be replaced with the next change.");
    }

    private static void CheckEastWest(string root)
    {
        AddFile(root, "Configured/EW Ra/Ra Opus Instruments/Oud.oib");
        AddFile(root, "Parent/EastWest/EW Silk/Silk Opus Instruments/Bawu.oib");
        AddFile(root, "Parent/EastWest/EW Silk/Silk Opus Instruments/Erhu.oib");
        AddFile(root, "Parent/EastWest/EW Silk/Silk Samples/Bawu.ews");
        AddFile(root, "Parent/Native Instruments/Other/Patch.nki");
        AddFile(root, "Single/EW Stormdrum 3/SD3 Instruments/Drum.ewi");
        Check(LibrarySearch.Scan(Path.Combine(root, "Parent", "EastWest", "EW Silk"), subfolders: false).EastWestLibraries.Count == 1
            && LibrarySearch.Scan(Path.Combine(root, "Parent"), subfolders: false).EastWestLibraries.Count == 0, "The choice applies to EastWest libraries as well.");
        var configuration = Path.Combine(root, "LibraryFolders.json");
        File.WriteAllText(configuration, JsonSerializer.Serialize(new { libraryFolders = new[] { new { path = Path.Combine(root, "Configured") } } }));
        var parent = Path.Combine(root, "Parent");
        var single = Path.Combine(root, "Single", "EW Stormdrum 3");
        FoundLibraries[] added = [LibrarySearch.Scan(parent), LibrarySearch.Scan(single), LibrarySearch.Scan(Path.Combine(root, "Unplugged"))];
        Check(Names(OpusCatalog.Open(libraryConfiguration: configuration, added: added)).SetEquals(["Ra", "Silk", "Stormdrum 3"]),
            "Added folders may contain libraries or be a library, and supplement the EastWest configuration.");
        var missing = Path.Combine(root, "missing.json");
        Check(Names(OpusCatalog.Open(libraryConfiguration: missing, added: added)).SetEquals(["Silk", "Stormdrum 3"]),
            "Added folders must work without an EastWest configuration.");
        Throws<FileNotFoundException>(() => OpusCatalog.Open(libraryConfiguration: missing, added: []));

        using var store = new OpusCatalogStore(Path.Combine(root, "catalog.sqlite3"));
        store.Refresh(OpusCatalog.Open(libraryConfiguration: configuration, added: added));
        var silk = store.Search("bawu").Single().Reference;
        store.SetFavorite(silk, true);
        store.Forget(Path.Combine(root, "Par"));
        Check(store.Search("silk").Length == 2, "A folder whose name only starts the same must not be affected.");
        store.Forget(root, library => OpusCatalog.IsSearched(library, [new(parent), new(Path.Combine(root, "Single"), false)], configuration));
        Check(store.InstrumentRoots().Keys.Select(library => library.LibraryId).ToHashSet().SetEquals(["ra", "silk"]),
            "Libraries from the EastWest configuration or another added folder must stay without a new search.");
        store.Refresh(OpusCatalog.Open(libraryConfiguration: configuration, added: added));
        store.Forget(parent);
        store.Forget(single);
        Check(store.Search("").Select(patch => patch.Name).ToHashSet().SetEquals(["Oud", "Bawu"])
            && store.Search("silk").Single() is { Available: false, Favorite: true, LibraryName: "Silk" }
            && store.InstrumentRoots().Keys.Single().LibraryId == "ra",
            "Removing a folder must remove its patches. Favorites stay as missing and keep the library name.");
        store.Refresh(OpusCatalog.Open(libraryConfiguration: configuration, added: added));
        Check(store.Search("silk").All(patch => patch.Available == true) && store.InstrumentRoots().Count == 3, "Adding the folder again must restore its patches.");
    }

    private static void CheckCancellation(string root)
    {
        AddFile(root, "EW Ra/Ra Opus Instruments/Oud.oib");
        AddFile(root, "Kontakt/Instruments/A.nki");
        AddFile(root, "Presets/B.nksf");
        AddFile(root, "Presets/C.vstpreset");
        using var source = new CancellationTokenSource();
        var kontakt = new KontaktFolder("Kontakt", Path.Combine(root, "Kontakt", "Instruments"));
        var spitfire = new Dictionary<LibraryReference, string> { [SpitfireCatalog.Plugins[0].Library] = Path.Combine(root, "Presets") };
        Check(KontaktCatalog.Open([kontakt], source.Token).Patches.Count == 1 && OpusCatalog.Open(Path.Combine(root, "EW Ra"), cancellation: source.Token).Count == 1,
            "A search that is not canceled must find everything.");
        var found = LibrarySearch.Scan(root, cancellation: source.Token);
        source.Cancel();
        Throws<OperationCanceledException>(() => LibrarySearch.Scan(root, cancellation: source.Token));
        Throws<OperationCanceledException>(() => KontaktCatalog.Open([kontakt], source.Token));
        Throws<OperationCanceledException>(() => SpitfireCatalog.Read(spitfire, source.Token));
        Throws<OperationCanceledException>(() => RetrologueCatalog.FindOwnPresets(found, source.Token));
        Throws<OperationCanceledException>(() => OpusCatalog.Open(Path.Combine(root, "EW Ra"), cancellation: source.Token));
        Console.WriteLine("PASS: canceling the search for libraries of every vendor.");
    }

    private static void CheckOthers(string root)
    {
        AddFile(root, "Sounds/Known/Instruments/A.nki");
        AddFile(root, "Sounds/Loose.nki");
        AddFile(root, "Sounds/Vendor/Damage 2/Instruments/Hits/B.nki");
        AddFile(root, "Sounds/Vendor/Damage 2/Samples/B.wav");
        AddFile(root, "Sounds/Flutes/Sub/C.nki");
        var sounds = Path.Combine(root, "Sounds");
        var known = new KontaktFolder("Registered name", Path.Combine(sounds, "Known", "Instruments"));
        var kontakt = KontaktCatalog.Open(KontaktCatalog.WithAdded([known], [LibrarySearch.Scan(sounds), LibrarySearch.Scan(Path.Combine(sounds, "Vendor"))]));
        Check(kontakt.Patches.Select(patch => $"{patch.LibraryName}/{patch.Name}").Order(StringComparer.Ordinal)
                .SequenceEqual(["Damage 2/B", "Flutes/C", "Registered name/A", "Sounds/Loose"]),
            "One folder can contain several Kontakt libraries. Registered ones keep their name, and no patch is listed twice.");
        Check(kontakt.Patches.Single(patch => patch.Name == "B").Reference == new PatchReference(new("kontakt", "damage-2"), "Hits/B.nki"),
            "A library must get the same reference as if it was registered.");
        Check(KontaktCatalog.Open(KontaktCatalog.WithAdded([], [LibrarySearch.Scan(Path.Combine(sounds, "Vendor", "Damage 2"))])).Libraries.Single().Name == "Damage 2",
            "A single library can be added directly.");

        var flat = LibrarySearch.Scan(sounds, subfolders: false);
        Check(flat.KontaktLibraries.Single() is { Name: "Sounds", Patches: [var loose] } && Path.GetFileName(loose) == "Loose.nki",
            "Without subfolders, only the patches in the folder itself are found.");
        Check(LibrarySearch.Scan(Path.Combine(sounds, "Vendor", "Damage 2"), subfolders: false).KontaktLibraries.Single().Name == "Damage 2"
            && LibrarySearch.Scan(Path.Combine(sounds, "Vendor"), subfolders: false).KontaktLibraries.Count == 0,
            "Without subfolders, a library is still found if it was added itself.");

        var bbc = SpitfireCatalog.Plugins.Single(plugin => plugin.Name == "BBC Symphony Orchestra");
        var choir = SpitfireCatalog.Plugins.Single(plugin => plugin.Name == "Originals - Epic Choir");
        AddFile(root, "Spitfire/BBC/NKS/Broken.nksf");
        File.WriteAllBytes(Path.Combine(root, "Spitfire", "BBC", "NKS", "Horns.nksf"), NksPreset("Sant"));
        AddFile(root, "Choir/readme.txt");
        File.WriteAllBytes(Path.Combine(root, "Choir", "Ahh.nksf"), NksPreset("Epch"));
        var registered = new Dictionary<LibraryReference, string> { [choir.Library] = "registered" };
        var choirFolder = Path.Combine(root, "Choir");
        FoundLibraries[] added = [LibrarySearch.Scan(Path.Combine(root, "Spitfire")), LibrarySearch.Scan(choirFolder)];
        var roots = SpitfireCatalog.WithAdded(registered, added);
        Check(roots.Count == 2 && roots[bbc.Library] == Path.Combine(root, "Spitfire", "BBC", "NKS") && roots[choir.Library] == "registered",
            "The presets must identify their library. A registered folder takes precedence.");
        Check(SpitfireCatalog.WithAdded(new Dictionary<LibraryReference, string>(), added)[choir.Library] == choirFolder, "A folder with presets can be added directly.");

        Check(LibrarySearch.Scan(Path.Combine(root, "Spitfire", "BBC"), subfolders: false).NksFolders.Count == 1
            && LibrarySearch.Scan(Path.Combine(root, "Spitfire"), subfolders: false).NksFolders.Count == 0, "The NKS folder is part of a Spitfire library.");
        AddFile(root, "Presets/Leads/Own.vstpreset", "VST3\u0001\0\0\0" + RetrologueCatalog.ClassId + "state");
        AddFile(root, "Presets/Foreign.vstpreset", "VST3\u0001\0\0\0" + OpusCatalog.OpusClassId + "state");
        AddFile(root, "Presets/Short.vstpreset", "VST3");
        Check(RetrologueCatalog.FindOwnPresets(LibrarySearch.Scan(Path.Combine(root, "Presets"))).SequenceEqual(["Leads/Own.vstpreset"]), "Presets of other plug-ins must not be listed.");
    }

    private static byte[] NksPreset(string magic)
    {
        var state = "VC2!\u0001\0\0\0<SPITFIRE><META family=\"A\" name=\"B\" version=\"1\"/></SPITFIRE>\0"u8.ToArray();
        return SpitfireCatalogTests.Preset(magic, state);
    }

    private static HashSet<string> Names(OpusCatalog catalog) => catalog.Libraries.Select(library => library.Name).ToHashSet();

    private static void AddFile(string root, string path, string content = "")
    {
        var file = Path.GetFullPath(Path.Combine(root, path));
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content, new UTF8Encoding(false));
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
