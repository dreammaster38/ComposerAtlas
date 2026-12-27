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

/// <summary>Group and hall channels of one archive with the bus numbers that outputs and sends refer to.</summary>
internal sealed class CubaseArchiveRouting
{
    // The channels of the reference archive use the buses 43 to 46, instrument tracks count up from 1000.
    private const int FirstBus = 100_000;

    private readonly Template template;
    private readonly Dictionary<string, int> groups = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (HallChannel Hall, int Bus)> halls = new(StringComparer.Ordinal);

    internal CubaseArchiveRouting(Template template)
    {
        this.template = template;
        var bus = FirstBus;
        foreach (var name in template.Tracks.Select(TrackRouting.GroupName).OfType<string>().Distinct(StringComparer.Ordinal))
            groups.Add(name, bus += 2);
        foreach (var hall in template.Tracks.Select(track => TrackRouting.ActiveHall(template, track)).OfType<HallChannel>().DistinctBy(hall => hall.Id))
            halls.Add(hall.Id, (hall, bus += 2));
    }

    internal void WriteInstrument(XElement track, InstrumentTrack settings, int recorderBus)
    {
        var channel = Member(track.Elements("obj").Single(element => (string?)element.Attribute("name") == "Track Device"), "DeviceAttributes");
        var outputs = channel.Descendants("member").Where(element => (string?)element.Attribute("name") == "Output Channel").ToArray();
        XElement[] channels = [channel, .. outputs];
        // The first output is the channel of the track itself. Further outputs of a plug-in have their own inserts.
        if (settings.Inserts is { } inserts)
            CubaseInserts.Write(track, [channel, .. outputs.Take(1)], inserts.Value);
        if (settings.NativeSource is not null)
        {
            var device = track.Elements("obj").Single(element => (string?)element.Attribute("name") == "Track Device");
            device.Elements("int").SingleOrDefault(node => (string?)node.Attribute("name") == "Channel ID")
                ?.SetAttributeValue("value", 8);
        }
        foreach (var attributes in channels)
        {
            Member(attributes, "RecorderBus").Elements("int").Single(node => (string?)node.Attribute("name") == "Bus UID")
                .SetAttributeValue("value", recorderBus);
            if (settings.NativeSource is not null)
            {
                Field(Member(attributes, "OutputBusValue"), "Value").SetAttributeValue("value", 8);
                foreach (var send in Member(attributes, "SendFolder").Element("list")!.Elements("item"))
                {
                    Field(Member(send, "Output"), "Value").SetAttributeValue("value", 0);
                    send.Elements("int").Where(node => (string?)node.Attribute("name") is "On" or "OldOn").Remove();
                }
            }
            if (TrackRouting.GroupName(settings) is { } group)
                Field(Member(attributes, "OutputBusValue"), "Value").SetAttributeValue("value", groups[group]);
            if (settings.Send is { Level.Value: > 0 } target && halls.TryGetValue(target.TargetId, out var hall))
            {
                var send = Member(attributes, "SendFolder").Element("list")!.Element("item")!;
                Field(Member(send, "Output"), "Value").SetAttributeValue("value", hall.Bus);
                WriteLevel(Member(send, "Volume"), (double)target.Level.Value);
                send.Elements("int").Where(node => (string?)node.Attribute("name") == "On").Remove();
                Field(send, "RuntimeID").AddAfterSelf(
                    new XElement("int", new XAttribute("name", "On"), new XAttribute("value", 1)));
            }
        }
    }

    private static void WriteLevel(XElement volume, double gain)
    {
        void Write(string name, double value) => volume.Elements("float").Single(node => (string?)node.Attribute("name") == name)
            .SetAttributeValue("value", value.ToString("R", CultureInfo.InvariantCulture));
        Write("Value", CubaseSendLevel.FaderValue(gain));
        Write("AnchorValue", 20 * Math.Log10(gain));
    }

    internal IEnumerable<XElement> ReturnTracks(XElement instrumentReference)
    {
        if (groups.Count == 0 && halls.Count == 0)
            yield break;

        var references = References();
        var timeline = instrumentReference.Descendants("obj").Where(element => element.Attribute("class") is not null
            && (string?)element.Attribute("name") is "Tempo Track" or "Signature Track")
            .ToDictionary(element => (string)element.Attribute("name")!, element => (string)element.Attribute("ID")!);
        foreach (var reference in references.Descendants("obj").Where(element => element.Attribute("class") is null))
            if ((string?)reference.Attribute("name") is { } name && timeline.TryGetValue(name, out var id))
                reference.SetAttributeValue("ID", id);

        foreach (var (name, bus) in groups)
        {
            var entry = Channel(references[0], name, bus);
            WriteInserts(entry, TrackRouting.GroupInserts(template, name), 0);
            yield return entry;
        }
        foreach (var (hall, bus) in halls.Values)
        {
            var entry = Channel(references[1], hall.Name, bus);
            var state = entry.Descendants("member").Single(element => element.Elements("string").Any(node =>
                    (string?)node.Attribute("name") == "Plugin Name" && (string?)node.Attribute("value") == "REVerence"))
                .Elements("bin").Single(element => (string?)element.Attribute("name") == "audioComponent");
            state.Value = Convert.ToHexString(CubaseHallPrograms.CreateState(Convert.FromHexString(state.Value.Trim()), hall.Program));
            // The reverb stays in the first slot.
            WriteInserts(entry, hall.Inserts ?? InsertChain.Empty, 1);
            yield return entry;
        }
    }

    internal static XElement ReverbSlot() => new(References()[1].Descendants("member")
        .Single(element => (string?)element.Attribute("name") == "InsertFolder").Elements("list").Elements("item").Single(element =>
        element.Elements("member").Any(member => (string?)member.Attribute("name") == "Plugin")));

    private static XElement[] References()
    {
        using var stream = typeof(CubaseArchiveRouting).Assembly.GetManifestResourceStream("ComposerAtlas.Cubase.RoutingReference.xml")
            ?? throw new InvalidDataException("Cubase routing references are missing.");
        return XDocument.Load(stream).Root!.Elements("obj").ToArray();
    }

    private static void WriteInserts(XElement entry, InsertChain chain, int firstSlot) =>
        CubaseInserts.Write(entry, [Member(entry.Elements("obj").Single(element => (string?)element.Attribute("name") == "Track Device"),
            "DeviceAttributes")], chain, firstSlot);

    /// <summary>Copies a reference channel. It receives on the given bus and sends its output on the bus before it.</summary>
    private static XElement Channel(XElement reference, string name, int bus)
    {
        var entry = new XElement(reference);
        var oldName = (string)entry.Elements("obj").Single(element => (string?)element.Attribute("name") == "Node")
            .Elements("string").Single(element => (string?)element.Attribute("name") == "Name").Attribute("value")!;
        foreach (var label in entry.Descendants("string").Where(element => (string?)element.Attribute("value") == oldName))
            label.SetAttributeValue("value", name);
        var buses = entry.Descendants("int").Where(element => (string?)element.Attribute("name") == "Bus UID")
            .OrderByDescending(element => (int)element.Attribute("value")!).ToArray();
        if (buses.Length != 2)
            throw new InvalidDataException("Cubase routing references are invalid.");
        buses[0].SetAttributeValue("value", bus);
        buses[1].SetAttributeValue("value", bus - 1);
        return entry;
    }

    private static XElement Member(XElement node, string name) =>
        node.Elements("member").Single(element => (string?)element.Attribute("name") == name);

    private static XElement Field(XElement node, string name) =>
        node.Elements("int").Single(element => (string?)element.Attribute("name") == name);
}
