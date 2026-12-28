// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using ComposerAtlas.Core;
using Microsoft.Data.Sqlite;

namespace ComposerAtlas.Core.Tests;

internal static class KontaktCatalogTests
{
    public static void Run()
    {
        var directory = Directory.CreateTempSubdirectory("composer-atlas-kontakt-");
        try
        {
            var root = directory.FullName;
            AddFile("Damage 2/Instruments/Hits/Damage.nki");
            AddFile("Damage 2/Instruments/Hits/Damage.nksn");
            AddFile("Nucleus/Instruments/Celli.nki");
            AddFile("Added/Duduk.nki");
            AddFile("Added/__MACOSX/._Duduk.nki");
            AddFile("Added/Inner/Flöte.nki");
            AddFile("Other/Duduk.nki");
            AddFile("Empty/readme.txt");

            var configuration = Path.Combine(root, "user_config.db3");
            WriteConfiguration(configuration, (Folder("Added"), "Ergo Kukke - Duduk"), (Folder("Added/Inner") + "\\", null),
                (Folder("Other"), "Ergo Kukke: Duduk"), (Folder("Empty"), "Empty"), (Folder("Unplugged"), "Unplugged"), ("relative", "Relative"));
            var added = KontaktCatalog.ReadUserFolders(configuration);
            Check(added.Length == 5 && added.Any(folder => folder.Name == "Inner"),
                "Folders added in Kontakt must be read. One without a name uses its folder name.");

            KontaktFolder[] folders = [new("Damage 2", Folder("Damage 2/Instruments")), new("Nucleus", Folder("Nucleus/Instruments")), .. added];
            var catalog = KontaktCatalog.Open(folders);
            Check(catalog.Libraries.Select(library => library.Name).Order(StringComparer.Ordinal)
                    .SequenceEqual(["Damage 2", "Ergo Kukke - Duduk", "Ergo Kukke: Duduk", "Inner", "Nucleus"]),
                "Registered and added libraries must be listed with their original names, without empty or missing folders.");
            Check(catalog.Patches.Count == 5, "Snapshots, macOS files and patches of a nested library must not be listed again.");
            Check(catalog.Libraries.Select(library => library.Reference).Distinct().Count() == 5,
                "Libraries with similar names need different references.");
            Check(catalog.Patches.Single(patch => patch.Name == "Celli").Reference == new PatchReference(new("audio-imperia", "nucleus"), "Celli.nki"),
                "Nucleus must keep the reference that existing templates use.");

            var damage = catalog.Patches.Single(patch => patch.Name == "Damage");
            Check(damage.Reference == new PatchReference(new("kontakt", "damage-2"), "Hits/Damage.nki") && damage.LibraryName == "Damage 2"
                && PickerEntry.FromPatch(damage, new Dictionary<string, string>())
                    is { Kind: PickerKind.Kontakt, Vendor: "Kontakt", Library: "Damage 2", Folder: "Hits" },
                "The picker must show the library and folder of a Kontakt patch.");

            var roots = KontaktCatalog.InstrumentRoots(folders);
            Check(catalog.Patches.All(patch => File.Exists(KontaktCatalog.ResolvePatch(roots, patch.Reference))),
                "Every listed patch must resolve to its file.");
            Check(catalog.Patches.Select(patch => OpusCatalogStore.BindingKey(patch.Reference)).Distinct().Count() == 5
                && OpusCatalogStore.BindingKey(new(KontaktCatalog.Nucleus, "Celli.nki")) == "nucleus:Celli.nki"
                && OpusCatalogStore.ExpectedClass(damage.Reference) == KontaktCatalog.KontaktClassId,
                "Stored states must differ by library. Those of Nucleus keep their key.");
            CheckFails<InvalidDataException>(() => KontaktCatalog.ResolvePatch(roots, damage.Reference with { RelativePath = "../Damage.nki" }));
            CheckFails<DirectoryNotFoundException>(() => KontaktCatalog.ResolvePatch(roots, new(new("kontakt", "unknown"), "A.nki")));

            var editor = new TemplateEditor(new Template("Kontakt", [], []));
            editor.AddInstrumentTrack(new(damage.Name, damage.Reference));
            Check(KontaktCatalog.NeedsKontaktSetup(editor.Current.Tracks.Single())
                && editor.Current.Instances.Single().PluginId == KontaktCatalog.PluginId, "A patch of any Kontakt library must use Kontakt.");

            File.WriteAllText(configuration, "not a database");
            Check(KontaktCatalog.ReadUserFolders(configuration).Length == 0
                && KontaktCatalog.ReadUserFolders(Path.Combine(root, "missing.db3")).Length == 0,
                "Unreadable Kontakt settings must not hide the registered libraries.");

            string Folder(string path) => Path.GetFullPath(Path.Combine(root, path));
            void AddFile(string path)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Folder(path))!);
                File.WriteAllText(Folder(path), "");
            }
        }
        finally { directory.Delete(recursive: true); }
        Console.WriteLine("PASS: registered and added Kontakt libraries, nested folders, references and stored state keys.");
    }

    private static void WriteConfiguration(string path, params (string Path, string? Alias)[] folders)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "CREATE TABLE k_content_path (path TEXT, content_type INTEGER, alias TEXT);";
        command.ExecuteNonQuery();
        command.CommandText = "INSERT INTO k_content_path VALUES ($path, 3, $alias);";
        foreach (var folder in folders)
        {
            command.Parameters.Clear();
            command.Parameters.AddWithValue("$path", folder.Path);
            command.Parameters.AddWithValue("$alias", (object?)folder.Alias ?? DBNull.Value);
            command.ExecuteNonQuery();
        }
    }

    private static void CheckFails<T>(Action action) where T : Exception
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
