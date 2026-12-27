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
    string? NativePluginName = null, bool HasBoundState = false, string? CatalogDetail = null)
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
            using var command = CreateCommand("""
                CREATE TABLE IF NOT EXISTS opus_patches (
                    relative_path TEXT NOT NULL PRIMARY KEY COLLATE NOCASE,
                    name TEXT NOT NULL,
                    favorite INTEGER NOT NULL DEFAULT 0,
                    custom INTEGER NOT NULL DEFAULT 0,
                    available INTEGER
                );
                CREATE TABLE IF NOT EXISTS opus_scan (
                    id INTEGER PRIMARY KEY CHECK (id = 1),
                    library_root TEXT NOT NULL
                );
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

    public string? LibraryRoot
    {
        get
        {
            using var command = CreateCommand("SELECT library_root FROM opus_scan WHERE id = 1;");
            return command.ExecuteScalar() as string;
        }
    }

    public void Refresh(OpusCatalog catalog)
    {
        using var transaction = connection.BeginTransaction();
        using var markMissing = CreateCommand("UPDATE opus_patches SET available = 0 WHERE custom = 0;", transaction);
        markMissing.ExecuteNonQuery();
        using var insert = CreateCommand("""
            INSERT INTO opus_patches(relative_path, name, available) VALUES ($path, $name, 1)
            ON CONFLICT(relative_path) DO UPDATE SET
                relative_path = excluded.relative_path,
                name = excluded.name,
                available = 1
            WHERE opus_patches.custom = 0;
            """, transaction);
        var path = insert.Parameters.Add("$path", SqliteType.Text);
        var name = insert.Parameters.Add("$name", SqliteType.Text);
        foreach (var patch in catalog.Search(""))
        {
            path.Value = patch.Reference.RelativePath;
            name.Value = patch.Name;
            insert.ExecuteNonQuery();
        }
        using var saveRoot = CreateCommand("""
            INSERT INTO opus_scan(id, library_root) VALUES (1, $root)
            ON CONFLICT(id) DO UPDATE SET library_root = excluded.library_root;
            """, transaction);
        saveRoot.Parameters.AddWithValue("$root", catalog.LibraryRoot);
        saveRoot.ExecuteNonQuery();
        transaction.Commit();
    }

    public void AddCustom(string name, string relativePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        using var command = CreateCommand("""
            INSERT INTO opus_patches(relative_path, name, custom) VALUES ($path, $name, 1)
            ON CONFLICT(relative_path) DO UPDATE SET name = excluded.name
            WHERE opus_patches.custom = 1;
            """);
        command.Parameters.AddWithValue("$path", NormalizePath(relativePath));
        command.Parameters.AddWithValue("$name", name.Trim());
        if (command.ExecuteNonQuery() == 0)
            throw new InvalidOperationException("The selected path is already indexed as an installed patch.");
    }

    public void SetFavorite(string relativePath, bool favorite)
    {
        using var command = CreateCommand("UPDATE opus_patches SET favorite = $favorite WHERE relative_path = $path;");
        command.Parameters.AddWithValue("$path", NormalizePath(relativePath));
        command.Parameters.AddWithValue("$favorite", favorite);
        if (command.ExecuteNonQuery() == 0)
            throw new KeyNotFoundException($"Patch not found: {relativePath}");
    }

    public StoredPatch[] Search(string query, bool favoritesOnly = false)
    {
        var terms = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        using var command = CreateCommand("""
            SELECT relative_path, name, favorite, custom, available
            FROM opus_patches
            WHERE $favoritesOnly = 0 OR favorite = 1
            ORDER BY relative_path COLLATE NOCASE, relative_path;
            """);
        command.Parameters.AddWithValue("$favoritesOnly", favoritesOnly);
        using var reader = command.ExecuteReader();
        var results = new List<StoredPatch>();
        while (reader.Read())
        {
            var path = reader.GetString(0);
            var name = reader.GetString(1);
            if (terms.All(term => name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || path.Contains(term, StringComparison.OrdinalIgnoreCase)))
            {
                results.Add(new StoredPatch(name, new PatchReference(OpusCatalog.Library, path),
                    reader.GetBoolean(2), reader.GetBoolean(3), reader.IsDBNull(4) ? null : reader.GetBoolean(4)));
            }
        }
        return results.ToArray();
    }

    public int Count
    {
        get
        {
            using var command = CreateCommand("SELECT count(*) FROM opus_patches;");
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
        if (!normalized.EndsWith(".oib", StringComparison.OrdinalIgnoreCase)
            || normalized.Split('/').Any(part => part is "" or "." or ".." || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0))
        {
            throw new ArgumentException("Expected a relative .oib path within the Opus instrument folder.", nameof(path));
        }
        return normalized;
    }
}
