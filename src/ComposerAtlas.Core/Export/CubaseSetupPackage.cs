// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Globalization;
using System.IO.Compression;

namespace ComposerAtlas.Core.Export;

public static class CubaseSetupPackage
{
    public static bool IsNeeded(Template template) =>
        ProductionProfiles.ForExport(template) is var exported && exported.Tracks.Any(track => NeedsSetup(exported, track));

    public static void Export(Template template, IReadOnlyDictionary<LibraryReference, string>? opusLibraries, string destination, CubaseTrackPalette palette, bool german,
        IReadOnlyDictionary<LibraryReference, string>? kontaktLibraries = null)
    {
        var exported = ProductionProfiles.ForExport(template);
        var path = Path.GetFullPath(destination);
        var pending = Path.Combine(Path.GetDirectoryName(path)!, $".cubase-setup-{Guid.NewGuid():N}.tmp");
        var staging = Directory.CreateTempSubdirectory("composer-atlas-setup-");
        var archivePath = Path.Combine(staging.FullName, "Tracks.xml");
        try
        {
            var archiveTracks = exported.Tracks.Where(track => !MissingInstruments.IsMissing(track)).ToArray();
            if (archiveTracks.Length > 0)
                CubaseArchiveExporter.Export(exported with { Tracks = archiveTracks }, opusLibraries, archivePath, palette);
            using (var stream = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                if (archiveTracks.Length > 0)
                    zip.CreateEntryFromFile(archivePath, "Tracks.xml");
                var scripts = KontaktSetup.Write(zip, exported, kontaktLibraries
                    ?? (exported.Tracks.Any(KontaktCatalog.NeedsKontaktSetup) ? KontaktCatalog.InstrumentRoots() : null));
                var presets = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var track in exported.Tracks.Where(ManualRetrologue))
                {
                    if (exported.Instances.SingleOrDefault(instance => instance.Id == track.InstanceId)?.PluginId != RetrologueCatalog.PluginId)
                        throw new InvalidDataException($"Invalid Retrologue instance on {track.Name}.");
                    if (!presets.ContainsKey(track.Patch.RelativePath) && RetrologueCatalog.ResolvePreset(track.Patch.RelativePath) is { } file)
                    {
                        var name = $"Presets/Retrologue-{presets.Count + 1:D2}.vstpreset";
                        zip.CreateEntryFromFile(file, name);
                        presets.Add(track.Patch.RelativePath, name);
                    }
                }
                var maps = new Dictionary<ExpressionMap, string>();
                foreach (var map in exported.Tracks.Where(MissingInstruments.IsMissing).Select(track => track.Articulations?.Map).OfType<ExpressionMap>().Distinct())
                {
                    _ = map.ReadXml();
                    var name = $"Maps/Map-{maps.Count + 1:D2}.expressionmap";
                    using var entry = zip.CreateEntry(name).Open();
                    entry.Write(Convert.FromBase64String(map.Data));
                    maps.Add(map, name);
                }
                using var writer = new StreamWriter(zip.CreateEntry("Cubase-Setup.txt").Open());
                WriteInstructions(writer, exported, maps, presets, scripts, archiveTracks.Length != 0, german);
            }
            File.Move(pending, path, overwrite: true);
        }
        finally
        {
            File.Delete(pending);
            File.Delete(archivePath);
            staging.Delete();
        }
    }

    private static bool ManualRetrologue(InstrumentTrack track) =>
        track.NativeSource is null && track.Patch.Library == RetrologueCatalog.Library;

    private static bool NeedsSetup(Template template, InstrumentTrack track) =>
        MissingInstruments.IsMissing(track) || HasOtherTarget(template, track);

    private static bool HasOtherTarget(Template template, InstrumentTrack track) =>
        track.Send is { Level.Value: > 0 } && TrackRouting.Hall(template, track) is null;

    private static void WriteInstructions(TextWriter writer, Template template,
        Dictionary<ExpressionMap, string> maps, Dictionary<string, string> presets,
        Dictionary<string, string> scripts, bool hasArchive, bool german)
    {
        string Local(string de, string en) => german ? de : en;
        var tracks = template.Tracks;
        writer.WriteLine("Composer Atlas · Cubase");
        if (hasArchive)
            writer.WriteLine(Local(
                "Tracks.xml über File → Import → Track Archive… importieren. Alle Spuren und Channel and Inspector Settings auswählen.",
                "Import Tracks.xml via File → Import → Track Archive… Select all tracks and Channel and Inspector Settings."));
        if (scripts.Count != 0)
            writer.WriteLine(Local(
                "Pro Lua-Datei eine leere Kontakt-8-Instanz anlegen. In Kontakt Developer Options aktivieren und F11 → Run Lua script wählen. Die Datei lädt die unten genannten Patches auf den angegebenen Kanälen. Pro Patch eine MIDI-Spur mit diesem Kanal auf die zugehörige Kontakt-Instanz routen.",
                "Add an empty Kontakt 8 instance per Lua file. Enable Developer Options in Kontakt and choose F11 → Run Lua script. The file loads the patches below on their listed channels. Route one MIDI track per patch to its Kontakt instance and channel."));
        // Tracks.xml already sets up routing and maps for the tracks that it contains.
        var byHand = tracks.Where(MissingInstruments.IsMissing).ToArray();
        foreach (var group in byHand.Select(TrackRouting.GroupName).OfType<string>().Distinct(StringComparer.Ordinal))
        {
            writer.WriteLine(Local(
                $"Falls die Stereo-Gruppe {group} fehlt, lege sie an. Ihr Ausgang ist Stereo Out.",
                $"Create the stereo group {group} if absent. Its output is Stereo Out."));
            WriteInserts("", TrackRouting.GroupInserts(template, group));
        }
        foreach (var hall in byHand.Select(track => TrackRouting.ActiveHall(template, track)).OfType<HallChannel>().Distinct())
        {
            writer.WriteLine(Local(
                $"Falls der Effektkanal {hall.Name} fehlt, lege ihn mit REVerence, dem Programm {hall.Program} und 100 % Mix an. Aktiviere die Sends mit den folgenden Pegeln.",
                $"If the FX channel {hall.Name} is absent, create it with REVerence, the program {hall.Program} and 100% mix. Activate the sends at the following levels."));
            WriteInserts("", hall.Inserts);
        }
        if (maps.Count > 0)
            writer.WriteLine(Local(
                "Die Map-Dateien im Expression Map Setup importieren und im Inspector der jeweils genannten Spur zuordnen.",
                "Import the map files in Expression Map Setup and assign each map to its listed track in the Inspector."));

        writer.WriteLine();
        for (var index = 0; index < tracks.Count; index++)
        {
            var track = tracks[index];
            if (!NeedsSetup(template, track))
                continue;
            writer.WriteLine($"{index + 1}. {track.Name.ReplaceLineEndings(" ")}");
            if (scripts.TryGetValue(track.Id, out var script))
                writer.WriteLine($"   {script} · {Local("MIDI-Kanal", "MIDI channel")} {track.MidiChannel}");
            if (PluginAtlasInventory.NeedsSetup(track))
                writer.WriteLine(Local(
                    $"   Instrumentenspur mit {track.Patch.RelativePath.ReplaceLineEndings(" ")} anlegen und MIDI-Kanal {track.MidiChannel} einstellen.",
                    $"   Add an instrument track with {track.Patch.RelativePath.ReplaceLineEndings(" ")} and set MIDI channel {track.MidiChannel}."));
            if (SpitfireCatalog.NeedsSetup(track))
            {
                var plugin = SpitfireCatalog.FindPlugin(track.Patch)!.Name;
                // The track can have another name than its preset.
                var preset = Path.GetFileNameWithoutExtension(track.Patch.RelativePath).ReplaceLineEndings(" ");
                writer.WriteLine(Local(
                    $"   Instrumentenspur mit {plugin} anlegen, MIDI-Kanal {track.MidiChannel} einstellen und das Preset {preset} laden.",
                    $"   Add an instrument track with {plugin}, set MIDI channel {track.MidiChannel} and load the preset {preset}."));
            }
            if (OpusCatalog.IsPlayPatch(track.Patch) && track.NativeSource is null)
                writer.WriteLine(Local(
                    $"   Instrumentenspur mit Opus anlegen, MIDI-Kanal {track.MidiChannel} einstellen und den Patch {track.Patch.RelativePath.ReplaceLineEndings(" ")} laden.",
                    $"   Add an Opus instrument track, set MIDI channel {track.MidiChannel} and load the patch {track.Patch.RelativePath.ReplaceLineEndings(" ")}."));
            if (ManualRetrologue(track))
            {
                writer.WriteLine(Local(
                    $"   Instrumentenspur mit Retrologue anlegen und MIDI-Kanal {track.MidiChannel} einstellen.",
                    $"   Add a Retrologue instrument track and set MIDI channel {track.MidiChannel}."));
                if (presets.TryGetValue(track.Patch.RelativePath, out var preset))
                    writer.WriteLine($"   VST Preset → {preset}");
                else
                    writer.WriteLine(Local("   Standardzustand der neuen Retrologue-Instanz verwenden.",
                        "   Use the default state of the new Retrologue instance."));
            }
            // Tracks that are added by hand do not get their color from Tracks.xml.
            var manual = MissingInstruments.IsMissing(track);
            if (manual && track.Color.Mode != SettingMode.Inherited)
                writer.WriteLine($"   {Local("Spurfarbe", "Track color")} → {track.Color.Value}");
            if (manual && TrackRouting.GroupName(track) is { } group)
                writer.WriteLine($"   {Local("Ausgang", "Output")} → {group}");
            if (manual)
                WriteInserts("   ", track.Inserts?.Value);
            if (manual && TrackRouting.ActiveHall(template, track) is { } hall)
            {
                var db = TrackRouting.ToDecibels(track.Send!.Level.Value).ToString("0.00", CultureInfo.InvariantCulture);
                writer.WriteLine($"   {Local("Send nach Fader", "Post-fader send")} → {hall.Name} ({db} dB)");
            }
            if (HasOtherTarget(template, track) && track.Send is { } send)
                writer.WriteLine($"   {Local("Separat zuordnen", "Assign separately")} → {send.TargetId} ({send.Level.Value:P0})");
            if (manual && track.Articulations?.Map is { } map)
                writer.WriteLine($"   Expression Map → {maps[map]} ({map.Name.ReplaceLineEndings(" ")})");
            if (manual && track.Articulations?.Missing() is { Count: > 0 } missing)
                writer.WriteLine($"   {Local("Fehlende Artikulationen", "Missing articulations")} → {string.Join(", ", missing)}");
        }

        void WriteInserts(string indent, InsertChain? inserts)
        {
            if (inserts is { Effects.Count: > 0 })
                writer.WriteLine($"{indent}{Local("Insert-Effekte", "Insert effects")} → {inserts}");
        }
    }
}
