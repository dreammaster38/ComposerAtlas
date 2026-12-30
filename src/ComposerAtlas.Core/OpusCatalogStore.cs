// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using Microsoft.Data.Sqlite;

namespace ComposerAtlas.Core;

public sealed record StoredPatch(string Name, PatchReference Reference, bool Favorite, bool Custom, bool? Available,
    string? NativePluginName = null, bool HasBoundState = false, string? CatalogDetail = null, string? LibraryName = null)
{
    public string Description => CatalogDetail ?? NativePluginName ?? Reference.RelativePath;

    // Read by screen readers.
    public override string ToString() => $"{Name}, {Description}";
}

public sealed partial class OpusCatalogStore : IDisposable
{
    private readonly SqliteConnection connection;

    public OpusCatalogStore(string databasePath)
    {
        var path = Path.GetFullPath(databasePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Pooling = false
        }.ToString());
        try
        {
            connection.Open();
            CreateLibraryTables();
            using var command = CreateCommand("""
                CREATE TABLE IF NOT EXISTS native_vst3_presets (
                    id TEXT NOT NULL PRIMARY KEY,
                    name TEXT NOT NULL COLLATE NOCASE,
                    class_id TEXT NOT NULL,
                    plugin_name TEXT NOT NULL,
                    midi_channel INTEGER NOT NULL CHECK (midi_channel BETWEEN 1 AND 16),
                    archive_entry TEXT NOT NULL,
                    fingerprint BLOB NOT NULL,
                    UNIQUE (name, class_id, midi_channel, fingerprint)
                );
                CREATE TABLE IF NOT EXISTS catalog_vst3_bindings (
                    catalog_key TEXT NOT NULL PRIMARY KEY COLLATE NOCASE,
                    preset_id TEXT NOT NULL REFERENCES native_vst3_presets(id)
                );
                CREATE TABLE IF NOT EXISTS vst3_patch_states (
                    patch TEXT NOT NULL PRIMARY KEY,
                    stamp TEXT NOT NULL,
                    plugin_name TEXT NOT NULL,
                    class_id TEXT NOT NULL,
                    archive_entry BLOB NOT NULL
                );
                CREATE TABLE IF NOT EXISTS vst3_default_states (
                    class_id TEXT NOT NULL PRIMARY KEY COLLATE NOCASE,
                    version TEXT NOT NULL,
                    plugin_name TEXT NOT NULL,
                    archive_entry TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS vst3_effect_states (
                    class_id TEXT NOT NULL PRIMARY KEY COLLATE NOCASE,
                    version TEXT NOT NULL,
                    plugin_name TEXT NOT NULL,
                    state TEXT NOT NULL
                );
                """);
            command.ExecuteNonQuery();
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    // Earlier versions knew only one library. Its favorites and custom entries are taken over once.
    private void CreateLibraryTables()
    {
        using var transaction = connection.BeginTransaction();
        using var existing = CreateCommand(
            "SELECT name FROM sqlite_master WHERE type = 'table' AND name IN ('eastwest_patches', 'opus_patches');", transaction);
        var tables = new List<string>();
        using (var reader = existing.ExecuteReader())
            while (reader.Read())
                tables.Add(reader.GetString(0));
        if (tables.Contains("eastwest_patches"))
            return;
        using var create = CreateCommand("""
            CREATE TABLE eastwest_libraries (
                library_id TEXT NOT NULL PRIMARY KEY,
                name TEXT NOT NULL,
                instrument_root TEXT NOT NULL
            );
            CREATE TABLE eastwest_patches (
                library_id TEXT NOT NULL,
                relative_path TEXT NOT NULL COLLATE NOCASE,
                name TEXT NOT NULL,
                favorite INTEGER NOT NULL DEFAULT 0,
                custom INTEGER NOT NULL DEFAULT 0,
                available INTEGER,
                PRIMARY KEY (library_id, relative_path)
            );
            """, transaction);
        create.ExecuteNonQuery();
        if (tables.Contains("opus_patches"))
        {
            using var copy = CreateCommand("""
                INSERT INTO eastwest_patches (library_id, relative_path, name, favorite, custom, available)
                SELECT $library, relative_path, name, favorite, custom, available FROM opus_patches;
                """, transaction);
            copy.Parameters.AddWithValue("$library", OpusCatalog.Library.LibraryId);
            copy.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    /// <summary>The libraries found by the last scans. The list is empty before the first scan.</summary>
    public OpusLibrary[] Libraries()
    {
        using var command = CreateCommand("SELECT library_id, name, instrument_root FROM eastwest_libraries ORDER BY name COLLATE NOCASE;");
        using var reader = command.ExecuteReader();
        var libraries = new List<OpusLibrary>();
        while (reader.Read())
            libraries.Add(new(OpusCatalog.Library with { LibraryId = reader.GetString(0) }, reader.GetString(1), reader.GetString(2)));
        return libraries.ToArray();
    }

    /// <summary>The instrument folders by library, for finding patch files.</summary>
    public Dictionary<LibraryReference, string> InstrumentRoots() =>
        Libraries().Where(library => library.InstrumentRoot.Length != 0).ToDictionary(library => library.Reference, library => library.InstrumentRoot);

    /// <summary>
    /// Removes the libraries below a folder that is no longer searched. Favorites and custom entries stay and are marked as missing.
    /// Libraries whose instrument folder is still searched for another reason can be kept.
    /// </summary>
    public void Forget(string folder, Func<string, bool>? keep = null)
    {
        var parent = Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar;
        var forgotten = Libraries().Where(library => (library.InstrumentRoot + Path.DirectorySeparatorChar).StartsWith(parent, StringComparison.OrdinalIgnoreCase)
            && keep?.Invoke(library.InstrumentRoot) != true).ToArray();
        using var transaction = connection.BeginTransaction();
        foreach (var library in forgotten)
        {
            // The name of the library is still needed for the entries that stay.
            using var command = CreateCommand("""
                DELETE FROM eastwest_patches WHERE library_id = $library AND favorite = 0 AND custom = 0;
                UPDATE eastwest_patches SET available = 0 WHERE library_id = $library AND custom = 0;
                UPDATE eastwest_libraries SET instrument_root = '' WHERE library_id = $library;
                DELETE FROM eastwest_libraries WHERE library_id = $library
                    AND NOT EXISTS (SELECT 1 FROM eastwest_patches WHERE library_id = $library);
                """, transaction);
            command.Parameters.AddWithValue("$library", library.Reference.LibraryId);
            command.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    public void Refresh(OpusCatalog catalog)
    {
        var known = Libraries();
        using var transaction = connection.BeginTransaction();
        using var markMissing = CreateCommand("UPDATE eastwest_patches SET available = 0 WHERE custom = 0 AND library_id = $library;", transaction);
        var missing = markMissing.Parameters.Add("$library", SqliteType.Text);
        foreach (var id in catalog.Libraries.Select(library => library.Reference.LibraryId)
            .Union(known.Where(library => !Directory.Exists(library.InstrumentRoot)).Select(library => library.Reference.LibraryId)))
        {
            missing.Value = id;
            markMissing.ExecuteNonQuery();
        }
        using var insert = CreateCommand("""
            INSERT INTO eastwest_patches(library_id, relative_path, name, available) VALUES ($library, $path, $name, 1)
            ON CONFLICT(library_id, relative_path) DO UPDATE SET
                relative_path = excluded.relative_path,
                name = excluded.name,
                available = 1
            WHERE eastwest_patches.custom = 0;
            """, transaction);
        var library = insert.Parameters.Add("$library", SqliteType.Text);
        var path = insert.Parameters.Add("$path", SqliteType.Text);
        var name = insert.Parameters.Add("$name", SqliteType.Text);
        foreach (var patch in catalog.Search(""))
        {
            library.Value = patch.Reference.Library.LibraryId;
            path.Value = patch.Reference.RelativePath;
            name.Value = patch.Name;
            insert.ExecuteNonQuery();
        }
        foreach (var found in catalog.Libraries)
        {
            using var save = CreateCommand("""
                INSERT INTO eastwest_libraries(library_id, name, instrument_root) VALUES ($library, $name, $root)
                ON CONFLICT(library_id) DO UPDATE SET name = excluded.name, instrument_root = excluded.instrument_root;
                """, transaction);
            save.Parameters.AddWithValue("$library", found.Reference.LibraryId);
            save.Parameters.AddWithValue("$name", found.Name);
            save.Parameters.AddWithValue("$root", found.InstrumentRoot);
            save.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    public void AddCustom(string name, PatchReference patch)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        using var command = CreateCommand("""
            INSERT INTO eastwest_patches(library_id, relative_path, name, custom) VALUES ($library, $path, $name, 1)
            ON CONFLICT(library_id, relative_path) DO UPDATE SET name = excluded.name
            WHERE eastwest_patches.custom = 1;
            """);
        command.Parameters.AddWithValue("$library", patch.Library.LibraryId);
        command.Parameters.AddWithValue("$path", NormalizePath(patch.RelativePath));
        command.Parameters.AddWithValue("$name", name.Trim());
        if (command.ExecuteNonQuery() == 0)
            throw new InvalidOperationException("The selected path is already indexed as an installed patch.");
    }

    public void SetFavorite(PatchReference patch, bool favorite)
    {
        using var command = CreateCommand(
            "UPDATE eastwest_patches SET favorite = $favorite WHERE library_id = $library AND relative_path = $path;");
        command.Parameters.AddWithValue("$library", patch.Library.LibraryId);
        command.Parameters.AddWithValue("$path", NormalizePath(patch.RelativePath));
        command.Parameters.AddWithValue("$favorite", favorite);
        if (command.ExecuteNonQuery() == 0)
            throw new KeyNotFoundException($"Patch not found: {patch.RelativePath}");
    }

    public StoredPatch[] Search(string query, bool favoritesOnly = false)
    {
        var terms = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        using var command = CreateCommand("""
            SELECT p.relative_path, p.name, p.favorite, p.custom, p.available, p.library_id, l.name
            FROM eastwest_patches p LEFT JOIN eastwest_libraries l ON l.library_id = p.library_id
            WHERE $favoritesOnly = 0 OR p.favorite = 1
            ORDER BY l.name COLLATE NOCASE, p.library_id, p.relative_path COLLATE NOCASE, p.relative_path;
            """);
        command.Parameters.AddWithValue("$favoritesOnly", favoritesOnly);
        using var reader = command.ExecuteReader();
        var results = new List<StoredPatch>();
        while (reader.Read())
        {
            var path = reader.GetString(0);
            var name = reader.GetString(1);
            var reference = OpusCatalog.Library with { LibraryId = reader.GetString(5) };
            // Before the first scan only the library of earlier versions has entries.
            var library = !reader.IsDBNull(6) ? reader.GetString(6)
                : reference == OpusCatalog.Library ? OpusCatalog.LibraryFolder[3..] : reference.LibraryId;
            if (terms.All(term => name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || path.Contains(term, StringComparison.OrdinalIgnoreCase)
                || library.Contains(term, StringComparison.OrdinalIgnoreCase)))
            {
                results.Add(new StoredPatch(name, new PatchReference(reference, path),
                    reader.GetBoolean(2), reader.GetBoolean(3), reader.IsDBNull(4) ? null : reader.GetBoolean(4), LibraryName: library));
            }
        }
        return results.ToArray();
    }

    public int Count
    {
        get
        {
            using var command = CreateCommand("SELECT count(*) FROM eastwest_patches;");
            return Convert.ToInt32(command.ExecuteScalar());
        }
    }

    public void Dispose() => connection.Dispose();

    private SqliteCommand CreateCommand(string sql, SqliteTransaction? transaction = null)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Transaction = transaction;
        return command;
    }

    private static string NormalizePath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var normalized = path.Replace('\\', '/');
        if (!OpusCatalog.IsPatchFile(normalized)
            || normalized.Split('/').Any(part => part is "" or "." or ".." || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0))
        {
            throw new ArgumentException("Expected a relative .oib or .ewi path within the Opus instrument folder.", nameof(path));
        }
        return normalized;
    }
}
