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
using System.Xml;
using System.Xml.Linq;

namespace ComposerAtlas.Core.Export;

/// <summary>The Cubase edition that imports the exported file. Only Cubase Pro reads track archives. Artist also covers Elements.</summary>
public enum CubaseExportTarget { Pro, Artist }

/// <summary>
/// Writes a DAWproject file in the form that Cubase imports without extra or missing tracks.
/// Expression maps, MIDI channels and hall programs have no counterpart in this format.
/// </summary>
public static class CubaseDawProjectExporter
{
    /// <summary>Cubase Artist and Elements have no REVerence. RoomWorks SE is part of every Cubase edition.</summary>
    public const string ReverbName = "RoomWorks SE";
    public const int MaxElementsTracks = 24;
    public const int MaxElementsGroups = 16;
    public const int MaxElementsHalls = 8;
    public const int MaxElementsInserts = 8;
    private const string ReverbClassId = "56535452655642726F6F6D776F726B73";

    public static void Export(Template template, string? libraryRoot, string destination)
    {
        template = CubaseArchiveExporter.Prepare(template);
        var writer = new Writer(template, libraryRoot);
        var project = writer.Project();
        var path = Path.GetFullPath(destination);
        var pending = Path.Combine(Path.GetDirectoryName(path)!, $".cubase-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                Write(zip, "project.xml", project);
                Write(zip, "metadata.xml", new XElement("MetaData", new XElement("Title", template.Name)));
                foreach (var (name, state) in writer.States)
                {
                    using var entry = zip.CreateEntry(name).Open();
                    entry.Write(state);
                }
            }
            File.Move(pending, path, overwrite: true);
        }
        finally
        {
            File.Delete(pending);
        }
    }

    private static void Write(ZipArchive zip, string name, XElement root)
    {
        using var entry = zip.CreateEntry(name).Open();
        using var writer = XmlWriter.Create(entry, new() { Encoding = new UTF8Encoding(false), Indent = true });
        root.Save(writer);
    }

    private sealed class Writer(Template template, string? libraryRoot)
    {
        private const string MasterId = "master";
        private readonly Dictionary<string, string> groups = new(StringComparer.Ordinal);
        private readonly Dictionary<string, (HallChannel Hall, string Id)> halls = new(StringComparer.Ordinal);
        private int nextId;

        internal List<(string Name, byte[] State)> States { get; } = [];

        internal XElement Project()
        {
            foreach (var name in template.Tracks.Select(TrackRouting.GroupName).OfType<string>().Distinct(StringComparer.Ordinal))
                groups.Add(name, NewId());
            foreach (var hall in template.Tracks.Select(track => TrackRouting.ActiveHall(template, track)).OfType<HallChannel>().DistinctBy(hall => hall.Id))
                halls.Add(hall.Id, (hall, NewId()));

            var tracks = Tracks().ToArray();
            var structure = new XElement("Structure", tracks,
                // Groups and the master stand alone. Inside a track Cubase creates an additional audio track or leaves the group out.
                groups.Select(group => Named(Channel("submix", MasterId, Inserts(TrackRouting.GroupInserts(template, group.Key)), id: group.Value), group.Key)),
                halls.Values.Select(hall => Named(new XElement("Track", Id(), new XAttribute("contentType", "audio"), new XAttribute("loaded", "true"),
                    Channel("effect", MasterId, [Plugin(ReverbName, ReverbClassId, "audioFX", null, true), .. Inserts(hall.Hall.Inserts)], id: hall.Id)), hall.Hall.Name)),
                Named(Channel("master", null, [], id: MasterId), "Stereo Out"));
            return new("Project", new XAttribute("version", "1.0"),
                new XElement("Application", new XAttribute("name", "Composer Atlas"),
                    new XAttribute("version", typeof(CubaseDawProjectExporter).Assembly.GetName().Version?.ToString(3) ?? "0")),
                structure,
                new XElement("Arrangement", Id(), new XElement("Lanes", Id(), new XAttribute("timeUnit", "beats"),
                    tracks.DescendantsAndSelf("Track").Select(track => new XElement("Lanes", Id(), new XAttribute("track", track.Attribute("id")!.Value))))));
        }

        /// <summary>A folder stands where its first track is and holds all of its tracks.</summary>
        private IEnumerable<XElement> Tracks()
        {
            var written = new HashSet<string>(StringComparer.Ordinal);
            foreach (var track in template.Tracks)
            {
                if (string.IsNullOrWhiteSpace(track.Folder))
                    yield return Instrument(track);
                else if (written.Add(track.Folder))
                {
                    var members = template.Tracks.Where(member => member.Folder == track.Folder).ToArray();
                    yield return Named(new XElement("Track", Id(), new XAttribute("contentType", "tracks"), new XAttribute("loaded", "true"),
                        members.Select(Instrument)), track.Folder, CubaseFolderTracks.Color(members.Select(member => member.Color)));
                }
            }
        }

        private XElement Instrument(InstrumentTrack track)
        {
            var instrument = track.NativeSource is { } source
                ? Plugin(source.PluginName, source.ClassId, "instrument", NativeCubaseInstrument.Plugin(source), true)
                : Plugin("Opus", OpusCatalog.OpusClassId, "instrument", CubaseArchiveExporter.CreateOpusPreviewState(
                    libraryRoot ?? throw new InvalidDataException("The Opus library is missing."), track.Patch.RelativePath), []);
            var hall = track.Send is { Level.Value: > 0 } send && halls.TryGetValue(send.TargetId, out var target)
                ? new XElement("Sends", new XElement("Send", Id(), new XAttribute("destination", target.Id), new XAttribute("type", "post"),
                    new XElement("Enable", Id(), new XAttribute("value", "true")), Level("Volume", (double)send.Level.Value))) : null;
            return Named(new XElement("Track", Id(), new XAttribute("contentType", "notes"), new XAttribute("loaded", "true"),
                Channel("regular", TrackRouting.GroupName(track) is { } group ? groups[group] : MasterId,
                    [instrument, .. Inserts(track.Inserts?.Value)], hall)),
                track.Name, track.Color.Mode == SettingMode.Inherited ? null : track.Color.Value);
        }

        // Effects without a state could not be loaded and are left out, as in the track archive.
        private IEnumerable<XElement> Inserts(InsertChain? chain) => (chain ?? InsertChain.Empty).Effects.Where(effect => effect.State is not null)
            .Select(effect =>
            {
                var (plugin, enabled) = CubaseInserts.Plugin(effect);
                return Plugin(effect.PluginName, effect.ClassId, "audioFX", plugin, enabled);
            }).ToArray();

        private XElement Channel(string role, string? destination, IEnumerable<XElement> devices, XElement? sends = null, string? id = null) =>
            new("Channel", new XAttribute("id", id ?? NewId()), new XAttribute("role", role), new XAttribute("audioChannels", "2"),
                destination is null ? null : new XAttribute("destination", destination),
                new XElement("Devices", devices),
                new XElement("Mute", Id(), new XAttribute("value", "false")),
                new XElement("Pan", Id(), new XAttribute("unit", "normalized"), new XAttribute("value", "0.5"),
                    new XAttribute("min", "0"), new XAttribute("max", "1")),
                sends, Level("Volume", 1));

        private XElement Level(string name, double gain) => new(name, Id(), new XAttribute("unit", "linear"),
            new XAttribute("value", gain.ToString("R", CultureInfo.InvariantCulture)), new XAttribute("min", "0"), new XAttribute("max", "2"));

        private XElement Plugin(string name, string classId, string role, XElement? plugin, bool enabled) => plugin is null
            ? Device(name, classId, role, enabled)
            : Plugin(name, classId, role, Bytes(plugin, "audioComponent"), Bytes(plugin, "editController"), enabled);

        private XElement Plugin(string name, string classId, string role, byte[] component, byte[] controller, bool enabled = true)
        {
            var path = $"plugins/{Guid.NewGuid().ToString().ToUpperInvariant()}.vstpreset";
            States.Add((path, Vst3PresetFile.Create(classId, component, controller)));
            var device = Device(name, classId, role, enabled);
            device.Add(new XElement("State", new XAttribute("path", path), new XAttribute("external", "false")));
            return device;
        }

        private XElement Device(string name, string classId, string role, bool enabled) => new("Vst3Plugin", Id(),
            new XAttribute("name", name), new XAttribute("deviceName", name), new XAttribute("deviceID", classId.ToUpperInvariant()),
            new XAttribute("deviceRole", role), new XAttribute("loaded", "true"),
            new XElement("Enabled", Id(), new XAttribute("value", enabled)));

        private static byte[] Bytes(XElement plugin, string name) => Convert.FromHexString(string.Concat(
            (plugin.Elements("bin").FirstOrDefault(element => (string?)element.Attribute("name") == name)?.Value ?? "")
                .Where(character => !char.IsWhiteSpace(character))));

        private static XElement Named(XElement element, string name, string? color = null)
        {
            element.Add(new XAttribute("name", name));
            if (color is not null)
                element.Add(new XAttribute("color", $"{color}ff"));
            return element;
        }

        private XAttribute Id() => new("id", NewId());

        private string NewId() => $"id{nextId++}";
    }
}
