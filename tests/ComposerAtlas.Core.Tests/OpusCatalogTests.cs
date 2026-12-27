// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Text.Json;
using ComposerAtlas.Core;

namespace ComposerAtlas.Core.Tests;

internal static class OpusCatalogTests
{
    public static void Run()
    {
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

            var importedPath = found.Reference.RelativePath;
            const string customPath = "Celli/My Patch.oib";
            using (var store = new OpusCatalogStore(database))
            {
                store.Refresh(standalone);
                store.AddCustom("Mein Übergang", customPath);
                store.SetFavorite(customPath, true);
                store.SetFavorite(importedPath, true);
            }

            using (var store = new OpusCatalogStore(database))
            {
                Check(store.Count == 3 && store.LibraryRoot == root, "The initial scan must survive reopening.");
                Check(store.Search("mein übergang", favoritesOnly: true).Single() is
                    { Favorite: true, Custom: true, Available: null }, "Saved custom favorites must be searchable by display name.");
                Check(store.Search("RRx14", favoritesOnly: true).Single() is
                    { Favorite: true, Custom: false, Available: true }, "Imported favorites must survive reopening.");
                File.Delete(patch);
                store.Refresh(OpusCatalog.Open(root));
                Check(store.Search("RRx14", favoritesOnly: true).Single().Available == false,
                    "Refresh must retain a favorite whose file went missing.");
                store.AddCustom("Überarbeiteter Übergang", customPath);
                store.SetFavorite(importedPath, false);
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

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
