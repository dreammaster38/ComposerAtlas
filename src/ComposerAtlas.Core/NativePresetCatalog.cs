// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;

namespace ComposerAtlas.Core;

public sealed record SavedVst3Preset(string Name, PatchReference Reference, int MidiChannel, NativeInstrumentSource Instrument);

public sealed partial class OpusCatalogStore
{
    public PatchReference SaveNativePreset(string name, InstrumentTrack track) => SaveNativePreset(name, track, null);

    private PatchReference SaveNativePreset(string name, InstrumentTrack track, SqliteTransaction? transaction)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfLessThan(track.MidiChannel, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(track.MidiChannel, 16);
        var source = track.NativeSource ?? throw new InvalidDataException("This track has no imported VST3 preset.");
        var fingerprint = SHA256.HashData(Encoding.UTF8.GetBytes(source.ArchiveEntry));
        using var command = CreateCommand("""
            INSERT INTO native_vst3_presets (id, name, class_id, plugin_name, midi_channel, archive_entry, fingerprint)
            VALUES ($id, $name, $classId, $plugin, $channel, $entry, $fingerprint)
            ON CONFLICT(name, class_id, midi_channel, fingerprint) DO UPDATE SET name = native_vst3_presets.name
            RETURNING id;
            """, transaction);
        command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("N"));
        command.Parameters.AddWithValue("$name", name.Trim());
        command.Parameters.AddWithValue("$classId", source.ClassId);
        command.Parameters.AddWithValue("$plugin", source.PluginName);
        command.Parameters.AddWithValue("$channel", track.MidiChannel);
        command.Parameters.AddWithValue("$entry", source.ArchiveEntry);
        command.Parameters.Add("$fingerprint", SqliteType.Blob).Value = fingerprint;
        var id = (string)command.ExecuteScalar()!;
        return NativePresetReference(source.ClassId, id);
    }

    public void BindCatalogPresets(IReadOnlyList<(CatalogPatch Patch, InstrumentTrack Source)> assignments)
    {
        if (assignments.Any(item => item.Source.NativeSource is not { } native
            || !string.Equals(native.ClassId, ExpectedClass(item.Patch.Reference), StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("The selected catalog instrument and Cubase track must use the same VST3 class.");
        using var transaction = connection.BeginTransaction();
        foreach (var (patch, track) in assignments)
        {
            var stored = SaveNativePreset(patch.Name, track, transaction);
            using var command = CreateCommand("""
                INSERT INTO catalog_vst3_bindings (catalog_key, preset_id) VALUES ($key, $id)
                ON CONFLICT(catalog_key) DO UPDATE SET preset_id = excluded.preset_id;
                """, transaction);
            command.Parameters.AddWithValue("$key", BindingKey(patch.Reference));
            command.Parameters.AddWithValue("$id", stored.RelativePath);
            command.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    public HashSet<string> CatalogBindings()
    {
        using var command = CreateCommand("SELECT catalog_key FROM catalog_vst3_bindings;");
        using var reader = command.ExecuteReader();
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (reader.Read())
            paths.Add(reader.GetString(0));
        return paths;
    }

    public SavedVst3Preset? ReadCatalogBinding(StoredPatch patch)
    {
        using var command = CreateCommand("""
            SELECT p.plugin_name, p.class_id, p.midi_channel, p.archive_entry
            FROM catalog_vst3_bindings b JOIN native_vst3_presets p ON p.id = b.preset_id
            WHERE b.catalog_key = $key;
            """);
        command.Parameters.AddWithValue("$key", BindingKey(patch.Reference));
        using var reader = command.ExecuteReader();
        return reader.Read() ? new(patch.Name, patch.Reference, reader.GetInt32(2),
            new(reader.GetString(0), reader.GetString(1), reader.GetString(3))) : null;
    }

    public StoredPatch[] SearchNativePresets(string query)
    {
        var terms = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        using var command = CreateCommand("""
            SELECT id, name, class_id, plugin_name FROM native_vst3_presets
            ORDER BY name COLLATE NOCASE, plugin_name COLLATE NOCASE, rowid;
            """);
        using var reader = command.ExecuteReader();
        var results = new List<StoredPatch>();
        while (reader.Read())
        {
            var name = reader.GetString(1);
            var plugin = reader.GetString(3);
            if (terms.All(term => name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || plugin.Contains(term, StringComparison.OrdinalIgnoreCase)))
                results.Add(new(name, NativePresetReference(reader.GetString(2), reader.GetString(0)), false, true, null,
                    NativePluginName: plugin));
        }
        return results.ToArray();
    }

    public SavedVst3Preset ReadNativePreset(PatchReference reference)
    {
        using var command = CreateCommand("""
            SELECT name, plugin_name, midi_channel, archive_entry FROM native_vst3_presets WHERE id = $id AND class_id = $classId;
            """);
        command.Parameters.AddWithValue("$id", reference.RelativePath);
        command.Parameters.AddWithValue("$classId", reference.Library.LibraryId);
        using var reader = command.ExecuteReader();
        if (reference.Library.ManufacturerId != "vst3" || !reader.Read())
            throw new InvalidDataException("The selected saved VST3 preset is missing.");

        return new(reader.GetString(0), reference, reader.GetInt32(2),
            new(reader.GetString(1), reference.Library.LibraryId, reader.GetString(3)));
    }

    /// <summary>How many catalog instruments get their state from this preset.</summary>
    public int CountBindings(PatchReference reference)
    {
        using var command = CreateCommand("SELECT COUNT(*) FROM catalog_vst3_bindings WHERE preset_id = $id;");
        command.Parameters.AddWithValue("$id", reference.RelativePath);
        return Convert.ToInt32(command.ExecuteScalar());
    }

    /// <summary>Deletes the presets and their bindings. Templates keep their own copy of the state.</summary>
    public void DeleteNativePresets(IEnumerable<PatchReference> references)
    {
        using var transaction = connection.BeginTransaction();
        foreach (var reference in references)
        {
            using var command = CreateCommand("""
                DELETE FROM catalog_vst3_bindings WHERE preset_id = $id;
                DELETE FROM native_vst3_presets WHERE id = $id;
                """, transaction);
            command.Parameters.AddWithValue("$id", reference.RelativePath);
            command.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    private static PatchReference NativePresetReference(string classId, string id) => new(new("vst3", classId), id);

    public static string BindingKey(PatchReference reference) => PluginAtlasInventory.IsDiscovered(reference)
        ? $"vst3:{reference.Library.LibraryId}" : reference.Library == KontaktCatalog.Nucleus
        ? $"nucleus:{reference.RelativePath}" : $"{reference.Library.ManufacturerId}:{reference.Library.LibraryId}:{reference.RelativePath}";

    public static string? ExpectedClass(PatchReference reference) => PluginAtlasInventory.IsDiscovered(reference)
        ? reference.Library.LibraryId : KontaktCatalog.IsPatch(reference) ? KontaktCatalog.KontaktClassId
        : SpitfireCatalog.FindPlugin(reference)?.ClassId;
}
