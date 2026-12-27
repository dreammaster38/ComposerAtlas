// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Xml.Linq;

namespace ComposerAtlas.Core.Export;

internal static class NativeCubaseInstrument
{
    internal static NativeInstrumentSource Capture(XElement source)
    {
        var entry = new XElement(source);
        var (name, classId) = Prepare(entry);
        return new(name, classId, entry.ToString(SaveOptions.DisableFormatting));
    }

    /// <summary>The stored plug-in with its state.</summary>
    internal static XElement Plugin(NativeInstrumentSource source)
    {
        var entry = XElement.Parse(source.ArchiveEntry);
        if (Prepare(entry).ClassId != source.ClassId)
            throw new InvalidDataException("The native VST3 identifier does not match the stored instrument.");
        return EntryPlugin(entry);
    }

    private static (string Name, string ClassId) Prepare(XElement entry)
    {
        var plugin = EntryPlugin(entry);
        var classId = (string?)Member(plugin, "Plugin UID").Elements("string")
            .Single(element => (string?)element.Attribute("name") == "GUID").Attribute("value");
        var name = (string?)plugin.Elements("string")
            .Single(element => (string?)element.Attribute("name") == "Plugin Name").Attribute("value");
        if (!Guid.TryParseExact(classId, "N", out var guid) || string.IsNullOrWhiteSpace(name)
            || !plugin.Elements("bin").Any(element => (string?)element.Attribute("name") == "audioComponent"))
            throw new InvalidDataException("The instrument must contain its own VST3 state.");
        if (entry.Descendants("obj").Any(element => ((string?)element.Attribute("class")) is { } type
            && (type.Contains("MidiPart", StringComparison.OrdinalIgnoreCase) || type == "MMidiTrackEvent"
                || type == "MAudioPartEvent")))
            throw new InvalidDataException("Use an instrument track without MIDI or audio parts.");

        RemoveExternalEditorReferences(entry);
        CheckLocalIds(entry);
        return (name, guid.ToString("N").ToUpperInvariant());
    }

    internal static XElement Build(NativeInstrumentSource source, XElement reference, string targetName)
    {
        var entry = XElement.Parse(source.ArchiveEntry);
        var (_, classId) = Prepare(entry);
        if (classId != source.ClassId)
            throw new InvalidDataException("The native VST3 identifier does not match the stored instrument.");
        var node = entry.Elements("obj").Single(element => (string?)element.Attribute("name") == "Node");
        var trackName = node.Elements("string").Single(element => (string?)element.Attribute("name") == "Name");
        var oldName = (string?)trackName.Attribute("value");
        trackName.SetAttributeValue("value", targetName);
        foreach (var label in entry.Descendants("string").Where(element =>
                     (string?)element.Attribute("value") == oldName
                     && (string?)element.Parent?.Attribute("name") is "Name" or "RecorderBus"))
            label.SetAttributeValue("value", targetName);

        foreach (var anchor in reference.Descendants("obj").Where(element => element.Attribute("class") is not null
                     && IsTimeline(element)))
        {
            var matches = entry.Descendants("obj").Where(element =>
                (string?)element.Attribute("name") == (string?)anchor.Attribute("name")).ToArray();
            if (matches.Length == 0)
                throw new InvalidDataException("The Cubase instrument track lacks a timeline reference.");
            // Use an ID outside the donor archive's IDs before remapping the whole track.
            var id = NextLocalId(entry);
            var definition = new XElement(anchor);
            definition.SetAttributeValue("ID", id);
            matches[0].ReplaceWith(definition);
            foreach (var alias in matches.Skip(1))
                alias.ReplaceWith(new XElement("obj", new XAttribute("name", anchor.Attribute("name")!.Value), new XAttribute("ID", id)));
        }
        return entry;
    }

    private static string NextLocalId(XElement entry) => (entry.DescendantsAndSelf("obj").Attributes("ID")
        .Select(attribute => (long)attribute).DefaultIfEmpty().Max() + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static void RemoveExternalEditorReferences(XElement entry)
    {
        var defined = entry.DescendantsAndSelf("obj").Where(element => element.Attribute("class") is not null)
            .Attributes("ID").Select(attribute => attribute.Value).ToHashSet(StringComparer.Ordinal);
        entry.Descendants("obj").Where(element => element.Attribute("class") is null
            && (string?)element.Attribute("ID") is { } id && !defined.Contains(id)
            && (string?)element.Parent?.Attribute("name") is "MediaBay Config V2" or "Quick Control").Remove();
    }

    private static void CheckLocalIds(XElement entry)
    {
        var definitions = entry.DescendantsAndSelf("obj").Where(element => element.Attribute("class") is not null
            && element.Attribute("ID") is not null).Select(element => (long)element.Attribute("ID")!).ToArray();
        var ids = definitions.Where(id => id != 0).ToHashSet();
        if (ids.Count != definitions.Count(id => id != 0)
            || entry.Descendants("obj").Any(element => element.Attribute("class") is null
                && (long?)element.Attribute("ID") is long id && id != 0 && !ids.Contains(id) && !IsTimeline(element)))
            throw new InvalidDataException("The instrument track depends on other objects in its source archive.");
    }

    private static bool IsTimeline(XElement element) => (string?)element.Attribute("name") is "Tempo Track" or "Signature Track";

    private static XElement EntryPlugin(XElement entry)
    {
        if ((string?)entry.Attribute("class") != "MInstrumentTrackEvent")
            throw new InvalidDataException("Expected a VST3 instrument track.");
        var device = entry.Elements("obj").Single(element => (string?)element.Attribute("name") == "Track Device");
        return Member(Member(Member(device, "DeviceAttributes"), "Synth Slot"), "Plugin");
    }

    private static XElement Member(XElement node, string name) =>
        node.Elements("member").Single(element => (string?)element.Attribute("name") == name);
}
