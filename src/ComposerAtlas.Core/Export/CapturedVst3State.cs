// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Globalization;
using System.Numerics;
using System.Text;
using System.Xml.Linq;

namespace ComposerAtlas.Core.Export;

public sealed record Vst3EventBus(string Name, int Channels);

/// <summary>Default state and bus layout reported by an installed VST3 instrument.</summary>
public sealed record CapturedVst3State(IReadOnlyList<ulong> AudioInputs, IReadOnlyList<ulong> AudioOutputs,
    IReadOnlyList<Vst3EventBus> EventInputs, IReadOnlyList<Vst3EventBus> EventOutputs, byte[] Component, byte[] Controller)
{
    public static CapturedVst3State Parse(IEnumerable<string> report, byte[] component, byte[] controller)
    {
        List<ulong> audioInputs = [], audioOutputs = [];
        List<Vst3EventBus> eventInputs = [], eventOutputs = [];
        foreach (var line in report)
        {
            // Plug-ins may write their own messages to the same stream.
            var parts = line.Split(' ', 3);
            if (parts.Length < 2 || !ulong.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var value))
                continue;
            var name = parts.Length == 3 ? parts[2] : "";
            switch (parts[0])
            {
                case "audio-in": audioInputs.Add(value); break;
                case "audio-out": audioOutputs.Add(value); break;
                case "event-in": eventInputs.Add(new(name, checked((int)value))); break;
                case "event-out": eventOutputs.Add(new(name, checked((int)value))); break;
            }
        }
        if (audioOutputs.Count == 0 || eventInputs.Count == 0)
            throw new InvalidDataException("The VST3 instrument has no usable audio or event bus.");
        return new(audioInputs, audioOutputs, eventInputs, eventOutputs, component, controller);
    }

    /// <summary>Builds a Cubase instrument track that loads the plug-in with this state.</summary>
    public NativeInstrumentSource CreateInstrument(string pluginName, string classId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginName);
        if (!Guid.TryParseExact(classId, "N", out _))
            throw new InvalidDataException("Invalid VST3 class identifier.");
        classId = classId.ToUpperInvariant();
        var entry = CubaseArchiveExporter.ReferenceTrack();
        var slot = entry.Descendants("member").Single(element => Is(element, "Synth Slot"));
        var plugin = slot.Elements("member").Single(element => Is(element, "Plugin"));

        plugin.Elements("member").Single(element => Is(element, "Plugin UID"))
            .Elements("string").Single(element => Is(element, "GUID")).SetAttributeValue("value", classId);
        var name = plugin.Elements("string").Single(element => Is(element, "Plugin Name"));
        name.SetAttributeValue("value", pluginName);
        var component = plugin.Elements("bin").Single(element => Is(element, "audioComponent"));
        name.ElementsAfterSelf().TakeWhile(element => element != component).Remove();
        name.AddAfterSelf(
            AudioBuses("Audio Input", AudioInputs), AudioBuses("Audio Output", AudioOutputs),
            EventBuses("Event Input", EventInputs), EventBuses("Event Output", EventOutputs));
        component.Value = Hex(Component);
        plugin.Elements("bin").Single(element => Is(element, "editController")).Value = Hex(Controller);
        plugin.Elements("string").Single(element => Is(element, "IDString")).SetAttributeValue("value", $"{classId}-0");
        // Without a stored size Cubase opens the editor in the size the plug-in asks for.
        plugin.Elements("int").Single(element => Is(element, "Editor Size Count")).SetAttributeValue("value", 0);
        plugin.Elements().Where(element => Is(element, "Editor Name") || Is(element, "Editor Width") || Is(element, "Editor Height")).Remove();
        // These belong to the Opus instance in the reference archive. Cubase creates its own for the new plug-in.
        plugin.Elements().Where(element => Is(element, "MediaBay Config V2") || Is(element, "BypassTag")).Remove();
        // Cubase rejects an empty destination list. It writes unassigned quick controls as entries without a target.
        foreach (var control in entry.Descendants("obj").Where(element => (string?)element.Attribute("class") == "QCDestinationValue"))
        {
            control.Elements("int").Single(element => Is(element, "ParameterTag")).SetAttributeValue("value", -1);
            control.Elements("int").Single(element => Is(element, "IsRelativePath")).SetAttributeValue("value", 0);
            foreach (var text in control.Elements("string"))
                text.SetAttributeValue("value", "");
        }
        foreach (var bus in entry.Descendants("string").Where(element => (string?)element.Attribute("value") == "Opus 1 & 2"))
            bus.SetAttributeValue("value", $"{pluginName} 1 & 2");

        // The first item describes the active stereo output, each further bus is an empty item.
        var outputs = slot.Elements("list").Single(element => Is(element, "Output Channels"));
        outputs.Elements("item").Skip(1).Remove();
        outputs.Add(Enumerable.Range(1, AudioOutputs.Count - 1).Select(_ => new XElement("item", "")));
        return NativeCubaseInstrument.Capture(entry);
    }

    private static bool Is(XElement element, string name) => (string?)element.Attribute("name") == name;

    private static object[] AudioBuses(string label, IReadOnlyList<ulong> buses) =>
    [
        Integer($"{label} Count", buses.Count),
        .. buses.Count == 0 ? Array.Empty<XElement>() : [new XElement("list", new XAttribute("name", $"{label} Arrangement"),
            new XAttribute("type", "list"), buses.Select(bus => new XElement("item",
                new XElement("list", new XAttribute("name", "Type"), new XAttribute("type", "int"),
                    Speakers(bus).Select(speaker => new XElement("item", new XAttribute("value", speaker)))))))]
    ];

    private static object[] EventBuses(string label, IReadOnlyList<Vst3EventBus> buses) =>
    [
        Integer($"{label} Count", buses.Count),
        .. buses.Count == 0 ? Array.Empty<XElement>() :
        [
            new XElement("list", new XAttribute("name", $"{label} Name"), new XAttribute("type", "string"),
                buses.Select(bus => new XElement("item", new XAttribute("value", bus.Name)))),
            new XElement("list", new XAttribute("name", $"{label} Channel Count"), new XAttribute("type", "int"),
                buses.Select(bus => new XElement("item", new XAttribute("value", bus.Channels))))
        ]
    ];

    private static XElement Integer(string name, int value) =>
        new("int", new XAttribute("name", name), new XAttribute("value", value));

    private static IEnumerable<ulong> Speakers(ulong arrangement)
    {
        for (; arrangement != 0; arrangement &= arrangement - 1)
            yield return 1UL << BitOperations.TrailingZeroCount(arrangement);
    }

    private static string Hex(byte[] data)
    {
        if (data.Length == 0)
            return "";
        var hex = Convert.ToHexString(data);
        var lines = new StringBuilder(hex.Length + hex.Length / 64 + 2).Append('\n');
        for (var index = 0; index < hex.Length; index += 64)
            lines.Append(hex.AsSpan(index, Math.Min(64, hex.Length - index))).Append('\n');
        return lines.ToString();
    }
}
