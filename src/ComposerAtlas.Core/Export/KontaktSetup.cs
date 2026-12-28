// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace ComposerAtlas.Core.Export;

internal static class KontaktSetup
{
    internal static Dictionary<string, string> Write(ZipArchive zip, Template exported,
        IReadOnlyDictionary<LibraryReference, string>? kontaktLibraries)
    {
        var groups = new List<List<(InstrumentTrack Track, string File)>>();
        foreach (var track in exported.Tracks.Where(KontaktCatalog.NeedsKontaktSetup))
        {
            if (track.MidiChannel is < 1 or > 16 || exported.Instances.Count(instance =>
                instance.Id == track.InstanceId && instance.PluginId == KontaktCatalog.PluginId) != 1)
                throw new InvalidDataException($"Invalid Kontakt setup for {track.Name}.");
            var file = KontaktCatalog.ResolvePatch(kontaktLibraries, track.Patch);
            var group = groups.FirstOrDefault(group => group.All(item => item.Track.MidiChannel != track.MidiChannel));
            if (group is null)
            {
                group = [];
                groups.Add(group);
            }
            group.Add((track, file.Replace('\\', '/')));
        }

        var scripts = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var index = 0; index < groups.Count; index++)
        {
            var name = $"Kontakt/Kontakt-{index + 1:D2}.lua";
            using var writer = new StreamWriter(zip.CreateEntry(name).Open());
            writer.WriteLine("assert(Kontakt.get_num_instruments() == 0, 'Open this script in an empty Kontakt instance.')");
            writer.WriteLine("local loaded = {}");
            writer.WriteLine("local ok, failure = pcall(function()");
            foreach (var (track, file) in groups[index])
            {
                writer.WriteLine($"    local slot = Kontakt.load_instrument({LuaString(file)})");
                writer.WriteLine("    assert(type(slot) == 'number' and slot >= 0, 'Could not load Kontakt instrument.')");
                writer.WriteLine("    table.insert(loaded, slot)");
                writer.WriteLine($"    Kontakt.set_instrument_midi_channel(slot, {track.MidiChannel.ToString(CultureInfo.InvariantCulture)})");
                scripts.Add(track.Id, name);
            }
            writer.WriteLine("end)");
            writer.WriteLine("if not ok then");
            writer.WriteLine("    for index = #loaded, 1, -1 do Kontakt.remove_instrument(loaded[index]) end");
            writer.WriteLine("    error(failure)");
            writer.WriteLine("end");
        }
        return scripts;
    }

    private static string LuaString(string value)
    {
        var encoded = new StringBuilder("\"");
        foreach (var item in Encoding.UTF8.GetBytes(value))
            if (item is >= 32 and <= 126 && item is not (34 or 92))
                encoded.Append((char)item);
            else
                encoded.Append('\\').Append(item.ToString("D3", CultureInfo.InvariantCulture));
        return encoded.Append('"').ToString();
    }
}
