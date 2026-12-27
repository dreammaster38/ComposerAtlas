// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

namespace ComposerAtlas.Core;

public sealed partial class OpusCatalogStore
{
    /// <summary>Returns the captured default state for exactly this plug-in version.</summary>
    public NativeInstrumentSource? ReadDefaultState(string classId, string version)
    {
        using var command = CreateCommand("""
            SELECT plugin_name, class_id, archive_entry FROM vst3_default_states WHERE class_id = $id AND version = $version;
            """);
        command.Parameters.AddWithValue("$id", classId);
        command.Parameters.AddWithValue("$version", version);
        using var reader = command.ExecuteReader();
        return reader.Read() ? new(reader.GetString(0), reader.GetString(1), reader.GetString(2)) : null;
    }

    public void SaveDefaultState(NativeInstrumentSource source, string version)
    {
        using var command = CreateCommand("""
            INSERT INTO vst3_default_states (class_id, version, plugin_name, archive_entry) VALUES ($id, $version, $name, $entry)
            ON CONFLICT(class_id) DO UPDATE SET version = excluded.version, plugin_name = excluded.plugin_name,
                archive_entry = excluded.archive_entry;
            """);
        command.Parameters.AddWithValue("$id", source.ClassId);
        command.Parameters.AddWithValue("$version", version);
        command.Parameters.AddWithValue("$name", source.PluginName);
        command.Parameters.AddWithValue("$entry", source.ArchiveEntry);
        command.ExecuteNonQuery();
    }

    /// <summary>Returns the insert effect with its default state for exactly this plug-in version.</summary>
    public InsertEffect? ReadEffectState(string classId, string version)
    {
        using var command = CreateCommand("""
            SELECT plugin_name, class_id, state FROM vst3_effect_states WHERE class_id = $id AND version = $version;
            """);
        command.Parameters.AddWithValue("$id", classId);
        command.Parameters.AddWithValue("$version", version);
        using var reader = command.ExecuteReader();
        return reader.Read() ? new(reader.GetString(0), reader.GetString(1), reader.GetString(2)) : null;
    }

    public void SaveEffectState(InsertEffect effect, string version)
    {
        using var command = CreateCommand("""
            INSERT INTO vst3_effect_states (class_id, version, plugin_name, state) VALUES ($id, $version, $name, $state)
            ON CONFLICT(class_id) DO UPDATE SET version = excluded.version, plugin_name = excluded.plugin_name, state = excluded.state;
            """);
        command.Parameters.AddWithValue("$id", effect.ClassId);
        command.Parameters.AddWithValue("$version", version);
        command.Parameters.AddWithValue("$name", effect.PluginName);
        command.Parameters.AddWithValue("$state", effect.State ?? throw new ArgumentNullException(nameof(effect)));
        command.ExecuteNonQuery();
    }
}
