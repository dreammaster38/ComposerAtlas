// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Xml.Linq;

namespace ComposerAtlas.Core.Export;

/// <summary>Cubase nests the tracks of a folder inside it and lists their IDs again behind the folder.</summary>
internal static class CubaseFolderTracks
{
    private const string FolderClass = "MFolderTrack";

    /// <summary>The first entries of the list must belong to the settings in the same order.</summary>
    internal static void Write(XElement tracks, IReadOnlyList<InstrumentTrack> settings, CubaseTrackPalette palette, ref long objectId)
    {
        var members = tracks.Elements("obj").Zip(settings, (Entry, Track) => (Entry, Track.Folder, Track.Color))
            .Where(member => !string.IsNullOrWhiteSpace(member.Folder)).ToArray();
        foreach (var group in members.GroupBy(member => member.Folder!, StringComparer.Ordinal))
        {
            var children = group.Select(member => member.Entry).ToArray();
            var content = new XElement("list", new XAttribute("name", "Tracks"), new XAttribute("type", "obj"));
            var folder = new XElement("obj", new XAttribute("class", FolderClass), new XAttribute("ID", ++objectId),
                Value("int", "Flags", "1"), Value("float", "Start", "0"), Value("float", "Length", "600"),
                new XElement("obj", new XAttribute("class", "MTrackList"), new XAttribute("name", "Node"), new XAttribute("ID", ++objectId),
                    new XElement("string", new XAttribute("name", "Name"), new XAttribute("value", group.Key), new XAttribute("wide", "true")),
                    new XElement("member", new XAttribute("name", "Domain"), Value("int", "Type", "1"), Value("float", "Period", "1")),
                    content),
                new XElement("member", new XAttribute("name", "Additional Attributes"), Value("int", "TLID", "0")),
                new XElement("obj", new XAttribute("class", "MTrack"), new XAttribute("name", "Track Device"), new XAttribute("ID", ++objectId),
                    Value("int", "Connection Type", "2")),
                Value("int", "Expanded", "1"), Value("int", "Solo", "0"));
            if (Color(group.Select(member => member.Color)) is { } color)
                palette.WriteFolder(folder, color);
            children[0].AddBeforeSelf(folder);
            foreach (var child in children)
                child.Remove();
            content.Add(children);
            folder.AddAfterSelf(children.Select(child => new XElement("item", new XAttribute("value", child.Attribute("ID")!.Value))));
        }
    }

    /// <summary>A folder takes the most common color of its tracks.</summary>
    internal static string? Color(IEnumerable<Setting<string>> colors) => colors.Where(color => color.Mode != SettingMode.Inherited)
        .GroupBy(color => color.Value, StringComparer.OrdinalIgnoreCase).MaxBy(uses => uses.Count())?.Key;

    /// <summary>Returns all tracks with the name of the folder that directly contains them.</summary>
    internal static IEnumerable<(XElement Entry, string? Folder)> Read(XElement trackList, string? folder = null)
    {
        foreach (var entry in trackList.Elements("obj"))
        {
            if ((string?)entry.Attribute("class") != FolderClass)
            {
                yield return (entry, folder);
                continue;
            }
            var node = entry.Elements("obj").FirstOrDefault(element => (string?)element.Attribute("name") == "Node");
            var name = (string?)node?.Elements("string").FirstOrDefault(element => (string?)element.Attribute("name") == "Name")?.Attribute("value");
            if (node?.Elements("list").FirstOrDefault(element => (string?)element.Attribute("name") == "Tracks") is not { } children)
                continue;
            foreach (var child in Read(children, string.IsNullOrWhiteSpace(name) ? folder : name))
                yield return child;
        }
    }

    private static XElement Value(string type, string name, string value) =>
        new(type, new XAttribute("name", name), new XAttribute("value", value));
}
