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
}
