// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Globalization;
using System.Xml.Linq;

namespace ComposerAtlas.Core.Export;

public static class CubaseArchiveExporter
{
    private const string ReferenceResource = "ComposerAtlas.Cubase.OpusReference.xml";

    public static void Export(Template template, string? libraryRoot, string destination, CubaseTrackPalette? palette = null)
    {
        template = Prepare(template);
        var requiresLibrary = template.Tracks.Any(track => track.NativeSource is null);
        var instrumentRoot = requiresLibrary
            ? Path.GetFullPath(Path.Combine(libraryRoot ?? throw new InvalidDataException("The Opus library is missing."),
                OpusCatalog.InstrumentFolder)) : "";
        if (requiresLibrary && !Directory.Exists(instrumentRoot))
            throw new DirectoryNotFoundException($"Opus instrument folder not found: {instrumentRoot}");

        using var referenceStream = typeof(CubaseArchiveExporter).Assembly.GetManifestResourceStream(ReferenceResource)
            ?? throw new InvalidDataException("The Cubase Opus reference archive is missing.");
        var archive = XDocument.Load(referenceStream);
        palette ??= CubaseTrackPalette.Default;
        var tracks = archive.Root!.Elements("list").Single(element => (string?)element.Attribute("name") == "track");
        var referenceTrack = tracks.Elements("obj").Single();
        var state = new OpusInstrumentState(Component(referenceTrack).Value);
        var objectId = archive.Descendants("obj").Select(element => (long?)element.Attribute("ID") ?? 0).Max();
        var runtimeId = archive.Descendants("int").Where(element => (string?)element.Attribute("name") == "RuntimeID")
            .Max(element => (long)element.Attribute("value")!);
        tracks.RemoveNodes();
        var routing = new CubaseArchiveRouting(template);

        foreach (var track in template.Tracks)
        {
            var entry = track.NativeSource is { } native
                ? NativeCubaseInstrument.Build(native, referenceTrack, track.Name)
                : new XElement(referenceTrack);
            if (track.NativeSource is null)
            {
                foreach (var label in entry.Descendants("string").Where(element => (string?)element.Attribute("value") == "Opus 01"))
                    label.SetAttributeValue("value", track.Name);
                Component(entry).Value = state.InsertPatch(ResolvePatch(instrumentRoot, track.Patch.RelativePath));
            }
            palette.Write(entry, track.Color);

            var trackDevice = entry.Elements("obj").Single(element => (string?)element.Attribute("class") == "MInstrumentTrack");
            foreach (var channel in trackDevice.Elements("int").Where(element =>
                (string?)element.Attribute("name") is "MidiChannel" or "Midi Channel"))
                channel.SetAttributeValue("value", track.MidiChannel - 1);

            routing.WriteInstrument(entry, track, 1000 + tracks.Elements().Count());
            if (tracks.HasElements || track.NativeSource is not null || track.Inserts is not null)
                RemapIds(entry, ref objectId, ref runtimeId);
            if (track.Articulations?.Map is { } expressionMap)
            {
                var map = CubaseExpressionMap.Build(expressionMap);
                RemapIds(map, ref objectId, ref runtimeId);
                CubaseExpressionMap.Assign(entry, map, expressionMap.Name);
            }
            tracks.Add(entry);
        }

        foreach (var channel in routing.ReturnTracks(tracks.Elements("obj").First()))
        {
            RemapIds(channel, ref objectId, ref runtimeId);
            tracks.Add(channel);
        }

        CubaseFolderTracks.Write(tracks, template.Tracks, palette, ref objectId);
        SaveArchive(archive, destination);
    }

    /// <summary>Returns the tracks to export after checking that each has its own matching instrument.</summary>
    internal static Template Prepare(Template template)
    {
        if (template.Tracks.Count == 0)
            throw new InvalidDataException("Add at least one instrument track before exporting.");
        template = ProductionProfiles.ForExport(template);
        if (template.Tracks.Count == 0)
            throw new InvalidDataException("No tracks are included by the production profile and load settings.");

        var instances = template.Instances.ToLookup(instance => instance.Id, StringComparer.Ordinal);
        if (template.Tracks.Any(track => instances[track.InstanceId].Count() != 1 || (track.NativeSource is { } source
                ? instances[track.InstanceId].Single().PluginId != source.PluginId
                : instances[track.InstanceId].Single().PluginId != "eastwest.opus" || track.Patch.Library != OpusCatalog.Library)))
            throw new InvalidDataException("Each track must have a matching Opus patch or a native Cubase VST3 reference.");
        if (template.Tracks.Select(track => track.InstanceId).Distinct(StringComparer.Ordinal).Count() != template.Tracks.Count)
            throw new InvalidDataException("The current Cubase export requires a separate plug-in instance per track.");
        if (template.Tracks.FirstOrDefault(track => track.MidiChannel is < 1 or > 16) is { } invalid)
            throw new InvalidDataException($"Invalid MIDI channel on track {invalid.Name}.");
        return template;
    }

    internal static XElement ReferenceTrack()
    {
        using var stream = typeof(CubaseArchiveExporter).Assembly.GetManifestResourceStream(ReferenceResource)
            ?? throw new InvalidDataException("The Cubase Opus reference archive is missing.");
        return new(XDocument.Load(stream).Root!.Elements("list").Single(element => (string?)element.Attribute("name") == "track")
            .Elements("obj").Single());
    }

    public static byte[] CreateOpusPreviewState(string libraryRoot, string relativePath)
    {
        var track = ReferenceTrack();
        var patch = ResolvePatch(Path.Combine(libraryRoot, OpusCatalog.InstrumentFolder), relativePath);
        var state = new OpusInstrumentState(Component(track).Value).InsertPatch(patch);
        return Convert.FromHexString(string.Concat(state.Where(character => !char.IsWhiteSpace(character))));
    }

    internal static string ResolvePatch(string root, string relativePath)
    {
        if (Path.IsPathRooted(relativePath) || !Path.GetExtension(relativePath).Equals(".oib", StringComparison.OrdinalIgnoreCase)
            || relativePath.Split('/', '\\').Any(segment => segment is "" or "." or ".."))
            throw new InvalidDataException($"Invalid relative Opus patch path: {relativePath}");

        var path = Path.GetFullPath(Path.Combine(root, relativePath));
        var relative = Path.GetRelativePath(root, path);
        if (Path.IsPathRooted(relative) || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidDataException($"Opus patch is outside its instrument folder: {relativePath}");
        if (!File.Exists(path))
            throw new FileNotFoundException($"Opus patch is missing: {relativePath}", path);
        return path;
    }

    private static XElement Component(XElement track)
    {
        var slot = track.Descendants("member").Single(element => (string?)element.Attribute("name") == "Synth Slot");
        var plugin = slot.Elements("member").Single(element => (string?)element.Attribute("name") == "Plugin");
        return plugin.Elements("bin").Single(element => (string?)element.Attribute("name") == "audioComponent");
    }

    private static void RemapIds(XElement track, ref long nextObjectId, ref long nextRuntimeId)
    {
        var ids = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var element in track.DescendantsAndSelf("obj").Where(element => element.Attribute("class") is not null))
        {
            if (element.Attribute("ID") is { } id && id.Value != "0")
                ids.Add(id.Value, (++nextObjectId).ToString(CultureInfo.InvariantCulture));
        }
        foreach (var id in track.DescendantsAndSelf("obj").Attributes("ID"))
            if (ids.TryGetValue(id.Value, out var replacement))
                id.Value = replacement;
        // Lists of objects refer to their entries by value, for example the articulations of an expression map slot.
        foreach (var item in track.Descendants("item").Where(item => (string?)item.Parent!.Attribute("type") == "obj"))
            if (item.Attribute("value") is { } value && ids.TryGetValue(value.Value, out var replacement))
                value.Value = replacement;
        var runtimeIds = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var element in track.Descendants("int"))
        {
            var value = element.Attribute("value");
            if (value is null)
                continue;
            if ((string?)element.Attribute("name") == "uniqueID" && ids.TryGetValue(value.Value, out var replacement))
                value.Value = replacement;
            if ((string?)element.Attribute("name") != "RuntimeID" || value.Value == "0")
                continue;
            if (!runtimeIds.TryGetValue(value.Value, out var runtime))
            {
                runtime = (++nextRuntimeId).ToString(CultureInfo.InvariantCulture);
                runtimeIds.Add(value.Value, runtime);
            }
            value.Value = runtime;
        }
    }

    private static void SaveArchive(XDocument archive, string destination)
    {
        // Cubase only accepts the short form <… /> for values and object references, not for empty objects or states.
        foreach (var element in archive.Descendants().Where(element => element.IsEmpty && element.Attribute("value") is null
                     && (element.Name != "obj" || element.Attribute("class") is not null)))
            element.Value = "";
        var path = Path.GetFullPath(destination);
        var pending = Path.Combine(Path.GetDirectoryName(path)!, $".cubase-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                archive.Save(stream);
            File.Move(pending, path, overwrite: true);
        }
        finally
        {
            File.Delete(pending);
        }
    }
}
