// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace ComposerAtlas.Core.Export;

/// <summary>Reads and writes the insert slots of Cubase channels. The state of an effect is its whole slot as XML.</summary>
internal static class CubaseInserts
{
    /// <summary>The inserts of a stored Cubase track, or null if it has none or they cannot be read.</summary>
    internal static Setting<InsertChain>? Read(NativeInstrumentSource source)
    {
        try { return Read(XElement.Parse(source.ArchiveEntry), out _); }
        catch (XmlException) { return null; }
    }

    /// <param name="complete">False if the track has an insert that cannot be read. The result is null in that case.</param>
    internal static Setting<InsertChain>? Read(XElement track, out bool complete)
    {
        var device = track.Elements("obj").FirstOrDefault(element => Is(element, "Track Device"));
        var slots = device?.Elements("member").FirstOrDefault(element => Is(element, "DeviceAttributes")) is { } channel ? Slots(channel) : [];
        var effects = slots.Where(IsOccupied).Select(Capture).ToArray();
        complete = effects.All(effect => effect is not null);
        return complete && effects.Length != 0 ? new(new(effects!), SettingMode.Individual) : null;
    }

    /// <summary>Replaces the effects from the given slot on. Effects without a state are left out.</summary>
    /// <param name="track">The track whose runtime IDs the new slots must not repeat.</param>
    /// <param name="channels">Descriptions of the same channel. Cubase stores a slot with the same IDs in each of them.</param>
    internal static void Write(XElement track, IEnumerable<XElement> channels, InsertChain chain, int firstSlot = 0)
    {
        var nextId = track.Descendants("int").Where(element => Is(element, "RuntimeID")).Max(element => (long)element.Attribute("value")!);
        var effects = chain.Effects.Where(effect => effect.State is not null).Select(effect =>
        {
            var item = Parse(effect);
            foreach (var id in item.Descendants("int").Where(element => Is(element, "RuntimeID")))
                id.SetAttributeValue("value", (++nextId).ToString(CultureInfo.InvariantCulture));
            return item;
        }).ToArray();
        foreach (var channel in channels)
        {
            var slots = Slots(channel).Skip(firstSlot).ToArray();
            if (effects.Length > slots.Length)
                throw new InvalidDataException($"A channel takes at most {slots.Length} insert effects.");
            for (var index = 0; index < slots.Length; index++)
                if (index < effects.Length)
                    slots[index].ReplaceWith(new XElement(effects[index]));
                else if (IsOccupied(slots[index]))
                    slots[index].ReplaceWith(new XElement("item",
                        Integer("RuntimeID", (++nextId).ToString(CultureInfo.InvariantCulture)), Integer("State", "0"), Integer("SlotType", "-1")));
        }
    }

    /// <summary>Returns null if the slot holds something other than a VST3 effect with its state.</summary>
    internal static InsertEffect? Capture(XElement slot)
    {
        var item = new XElement(slot);
        var plugin = Plugin(item)!;
        var name = (string?)plugin.Elements("string").FirstOrDefault(element => Is(element, "Plugin Name"))?.Attribute("value");
        if (string.IsNullOrWhiteSpace(name) || ClassId(plugin) is not { } classId
            || !plugin.Elements("bin").Any(element => Is(element, "audioComponent")))
            return null;
        // Sidechains, quick controls and objects refer to other parts of the source project.
        plugin.Elements().Where(element => (string?)element.Attribute("name") is { } label
            && (label is "Quick Control" or "MediaBay Config V2" || label.StartsWith("Sidechain Bus Id", StringComparison.Ordinal))).Remove();
        item.Descendants("obj").Remove();
        foreach (var id in item.Descendants("int").Where(element => Is(element, "RuntimeID")))
            id.SetAttributeValue("value", 0);
        return new(name, classId, item.ToString(SaveOptions.DisableFormatting));
    }

    /// <summary>The stored plug-in with its state, and whether the slot is switched on.</summary>
    internal static (XElement Plugin, bool Enabled) Plugin(InsertEffect effect)
    {
        var item = Parse(effect);
        return (Plugin(item)!, item.Elements("int").FirstOrDefault(element => Is(element, "State"))?.Attribute("value")?.Value != "0");
    }

    private static XElement Parse(InsertEffect effect)
    {
        XElement? item = null;
        try { item = XElement.Parse(effect.State!); }
        catch (XmlException) { }
        if (item is null || item.Name != "item" || Plugin(item) is not { } plugin || item.Descendants("obj").Any()
            || !string.Equals(ClassId(plugin), effect.ClassId, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"The stored state of the insert effect {effect.PluginName} is invalid.");
        return item;
    }

    private static IEnumerable<XElement> Slots(XElement channel) => channel.Elements("member").Where(element => Is(element, "InsertFolder"))
        .Elements("list").Where(element => Is(element, "Slot")).Elements("item");

    private static bool IsOccupied(XElement slot) => Plugin(slot) is not null;

    private static XElement? Plugin(XElement slot) => slot.Elements("member").FirstOrDefault(element => Is(element, "Plugin"));

    private static string? ClassId(XElement plugin) => (string?)plugin.Elements("member").FirstOrDefault(element => Is(element, "Plugin UID"))
        ?.Elements("string").FirstOrDefault(element => Is(element, "GUID"))?.Attribute("value") is { } value
        && Guid.TryParseExact(value, "N", out _) ? value.ToUpperInvariant() : null;

    private static XElement Integer(string name, string value) =>
        new("int", new XAttribute("name", name), new XAttribute("value", value));

    private static bool Is(XElement element, string name) => (string?)element.Attribute("name") == name;
}
