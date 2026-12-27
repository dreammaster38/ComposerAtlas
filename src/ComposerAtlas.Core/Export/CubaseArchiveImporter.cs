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

public sealed record CubaseImportResult(Template Template, IReadOnlyList<string> SkippedTracks,
    IReadOnlyList<string> UnreadInserts);

public static class CubaseArchiveImporter
{
    public static CubaseImportResult Import(string path, CubaseTrackPalette? palette = null, bool preferNativeStates = false)
    {
        using var source = File.OpenRead(path);
        var archive = XDocument.Load(source);
        palette ??= CubaseTrackPalette.Default;
        if (archive.Root?.Name != "tracklist2"
            || archive.Root.Elements("list").FirstOrDefault(element => (string?)element.Attribute("name") == "track") is not { } trackList)
            throw new InvalidDataException("This file is not a supported Cubase XML track archive.");

        var instances = new List<InstrumentInstance>();
        var tracks = new List<InstrumentTrack>();
        var skipped = new List<string>();
        var unread = new List<string>();
        string? failure = null;
        foreach (var (entry, folder) in CubaseFolderTracks.Read(trackList))
        {
            var name = Value(Child(entry, "obj", "Node"), "string", "Name") ?? (string?)entry.Attribute("class") ?? "?";
            try
            {
                var instanceId = Guid.NewGuid().ToString("N");
                var track = ReadTrack(entry, name, instanceId, palette, preferNativeStates);
                var inserts = CubaseInserts.Read(entry, out var complete);
                if (!complete)
                    unread.Add(name);
                tracks.Add(track with { Folder = folder, Inserts = inserts });
                instances.Add(new(instanceId, track.NativeSource?.PluginId ?? "eastwest.opus"));
            }
            catch (Exception error) when (error is InvalidDataException or FormatException or InvalidOperationException
                or System.Text.Json.JsonException)
            {
                skipped.Add(name);
                failure ??= error.Message;
            }
        }

        if (tracks.Count == 0)
            throw new InvalidDataException($"No reusable VST3 instrument tracks were found. {failure}");

        return new CubaseImportResult(new Template(Path.GetFileNameWithoutExtension(path), instances, tracks), skipped, unread);
    }

    private static InstrumentTrack ReadTrack(XElement entry, string name, string instanceId, CubaseTrackPalette palette, bool preferNativeStates)
    {
        if ((string?)entry.Attribute("class") != "MInstrumentTrackEvent")
            throw new InvalidDataException("Not an instrument track.");

        var device = Child(entry, "obj", "Track Device");
        var attributes = Child(device, "member", "DeviceAttributes");
        var plugin = Child(Child(attributes, "member", "Synth Slot"), "member", "Plugin");
        var classId = Value(Child(plugin, "member", "Plugin UID"), "string", "GUID");
        var component = Child(plugin, "bin", "audioComponent");
        var midi = Value(device, "int", "Midi Channel") ?? Value(device, "int", "MidiChannel");
        if (!int.TryParse(midi, NumberStyles.Integer, CultureInfo.InvariantCulture, out var channel) || channel is < 0 or > 15)
            throw new InvalidDataException("Unsupported track MIDI channel.");

        if (!preferNativeStates && string.Equals(classId, OpusCatalog.OpusClassId, StringComparison.OrdinalIgnoreCase) && component is not null)
        {
            try
            {
                var patch = PatchFromLocator(OpusInstrumentState.ReadPatchLocator(component.Value));
                if (patch.Library == OpusCatalog.Library)
                    return new(Guid.NewGuid().ToString("N"), name, instanceId, channel + 1, patch, palette.Read(entry));
            }
            catch (Exception error) when (error is InvalidDataException or FormatException or System.Text.Json.JsonException)
            {
                // Preserve Opus states that the patch builder cannot regenerate as native instruments.
            }
        }

        var native = NativeCubaseInstrument.Capture(entry);
        var reference = new PatchReference(new("vst3", native.ClassId), native.PluginName);
        return new(Guid.NewGuid().ToString("N"), name, instanceId, channel + 1, reference, palette.Read(entry),
            NativeSource: native);
    }

    private static PatchReference PatchFromLocator(string locator)
    {
        if (!locator.StartsWith("//", StringComparison.Ordinal))
            throw new InvalidDataException("The Opus patch has no library-relative locator.");

        var separator = locator.IndexOf('/', 2);
        if (separator < 0)
            throw new InvalidDataException("The Opus library locator has no patch path.");

        var library = locator[2..separator] switch
        {
            "com.eastwest.8010" => OpusCatalog.Library,
            "com.eastwest.8401" => new LibraryReference("eastwest", "hollywood-strings-2"),
            _ => throw new InvalidDataException("The Opus patch library is outside the supported catalog.")
        };
        var path = locator[(separator + 1)..].Replace('\\', '/');
        if (!path.EndsWith(".oit", StringComparison.OrdinalIgnoreCase)
            || path.Split('/').Any(part => part is "" or "." or ".." || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0))
            throw new InvalidDataException("Invalid Opus patch locator.");
        return new PatchReference(library, path[..^4] + ".oib");
    }

    private static XElement? Child(XElement? parent, string tag, string name) =>
        parent?.Elements(tag).FirstOrDefault(element => (string?)element.Attribute("name") == name);

    private static string? Value(XElement? parent, string tag, string name) =>
        (string?)Child(parent, tag, name)?.Attribute("value");
}
