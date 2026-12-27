// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Xml.Linq;

namespace ComposerAtlas.Core.Export;

internal static class CubaseExpressionMap
{
    /// <summary>Turns an .expressionmap file into the object that Cubase stores in an instrument track.</summary>
    internal static XElement Build(ExpressionMap source)
    {
        // The ID only has to be free within the map. The exporter assigns the final IDs.
        var file = source.ReadXml();
        var id = file.Descendants("obj").Select(element => (long?)element.Attribute("ID") ?? 0).DefaultIfEmpty().Max() + 1;
        var map = new XElement("obj", new XAttribute("class", "PInstrumentMap"), new XAttribute("name", "InstrumentMap"),
            new XAttribute("ID", id), file.Elements());
        var name = map.Elements("string").FirstOrDefault(element => (string?)element.Attribute("name") == "name");
        if (name is null)
            map.AddFirst(Text("name", source.Name));
        else
            name.SetAttributeValue("value", source.Name);
        return map;
    }

    internal static void Assign(XElement track, XElement map, string name)
    {
        var device = track.Elements("obj").Single(element => (string?)element.Attribute("name") == "Track Device");
        device.Elements().Where(element => (string?)element.Attribute("name") is "IMapState" or "IMapName" or "InstrumentMap").Remove();
        device.Add(new XElement("int", new XAttribute("name", "IMapState"), new XAttribute("value", 1)), Text("IMapName", name), map);
    }

    private static XElement Text(string name, string value) => new("string", new XAttribute("name", name),
        new XAttribute("value", value), new XAttribute("wide", "true"));
}
