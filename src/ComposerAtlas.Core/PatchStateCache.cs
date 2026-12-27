// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.IO.Compression;
using System.Text;

namespace ComposerAtlas.Core;

public sealed partial class OpusCatalogStore
{
    /// <summary>Returns the instrument with the loaded patch unless the patch file or the plug-in changed since.</summary>
    public NativeInstrumentSource? ReadPatchState(PatchReference patch, string stamp)
    {
        using var command = CreateCommand("""
            SELECT plugin_name, class_id, archive_entry FROM vst3_patch_states WHERE patch = $patch AND stamp = $stamp;
            """);
        command.Parameters.AddWithValue("$patch", BindingKey(patch));
        command.Parameters.AddWithValue("$stamp", stamp);
        using var reader = command.ExecuteReader();
        if (!reader.Read())
            return null;
        using var text = new StreamReader(new GZipStream(new MemoryStream(reader.GetFieldValue<byte[]>(2)), CompressionMode.Decompress), Encoding.UTF8);
        return new(reader.GetString(0), reader.GetString(1), text.ReadToEnd());
    }

    public void SavePatchState(PatchReference patch, string stamp, NativeInstrumentSource source)
    {
        using var packed = new MemoryStream();
        // A loaded patch takes several megabytes as text.
        using (var gzip = new GZipStream(packed, CompressionLevel.Optimal))
            gzip.Write(Encoding.UTF8.GetBytes(source.ArchiveEntry));
        using var command = CreateCommand("""
            INSERT INTO vst3_patch_states (patch, stamp, plugin_name, class_id, archive_entry) VALUES ($patch, $stamp, $name, $id, $entry)
            ON CONFLICT(patch) DO UPDATE SET stamp = excluded.stamp, plugin_name = excluded.plugin_name,
                class_id = excluded.class_id, archive_entry = excluded.archive_entry;
            """);
        command.Parameters.AddWithValue("$patch", BindingKey(patch));
        command.Parameters.AddWithValue("$stamp", stamp);
        command.Parameters.AddWithValue("$name", source.PluginName);
        command.Parameters.AddWithValue("$id", source.ClassId);
        command.Parameters.AddWithValue("$entry", packed.ToArray());
        command.ExecuteNonQuery();
    }
}
