// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace ComposerAtlas.Core;

public sealed partial record ExpressionMap(string Name, string Data)
{
    public static ExpressionMap Read(string path)
    {
        using var file = File.OpenRead(path);
        if (file.Length is <= 0 or > 4_000_000)
            throw new InvalidDataException("An expression map must be between 1 byte and 4 MB.");
        using var bytes = new MemoryStream((int)file.Length);
        file.CopyTo(bytes);
        var data = bytes.ToArray();
        var map = Parse(data);
        var name = NamedValue(map, "name") ?? Path.GetFileNameWithoutExtension(path);
        return new ExpressionMap(name, Convert.ToBase64String(data));
    }

    public IReadOnlyList<string> ArticulationNames()
    {
        var map = Parse(Convert.FromBase64String(Data));
        var definitions = map.Descendants("obj").Where(element => (string?)element.Attribute("class") == "USlotVisuals"
            && element.Attribute("ID") is not null).ToLookup(element => (string)element.Attribute("ID")!);
        var slots = map.Elements("member").Single(element => (string?)element.Attribute("name") == "slots");
        return slots.Descendants("member").Where(element => (string?)element.Attribute("name") == "sv")
            .SelectMany(element => element.Descendants().Where(node => node.Name == "obj" || node.Name == "item"))
            .SelectMany(element => (string?)element.Attribute("class") == "USlotVisuals"
                ? new[] { element } : definitions[(string?)element.Attribute(element.Name == "item" ? "value" : "ID") ?? ""])
            .SelectMany(element => new[] { NamedValue(element, "text"), NamedValue(element, "description") })
            .Where(name => !string.IsNullOrWhiteSpace(name)).Select(name => name!)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    internal XElement ReadXml() => Parse(Convert.FromBase64String(Data));

    private static XElement Parse(byte[] data)
    {
        using var bytes = new MemoryStream(ReplaceNamedEntities(data));
        using var reader = XmlReader.Create(bytes, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            MaxCharactersInDocument = 4_000_000
        });
        var root = XDocument.Load(reader).Root;
        if (root?.Name != "InstrumentMap" || root.Elements("member").Count(element => (string?)element.Attribute("name") == "slots") != 1)
            throw new InvalidDataException("The file is not a supported Cubase .expressionmap file.");
        return root;
    }

    // Cubase writes HTML names such as &Atilde; that XML does not declare. They are ASCII, so the file encoding stays untouched.
    private static byte[] ReplaceNamedEntities(byte[] data) => Encoding.Latin1.GetBytes(
        NamedEntity().Replace(Encoding.Latin1.GetString(data), match =>
        {
            var text = WebUtility.HtmlDecode(match.Value);
            return text == match.Value ? text : string.Concat(text.EnumerateRunes().Select(rune => $"&#{rune.Value};"));
        }));

    [GeneratedRegex("&(?!(?:amp|lt|gt|quot|apos);)[A-Za-z][A-Za-z0-9]*;")]
    private static partial Regex NamedEntity();

    private static string? NamedValue(XElement node, string name) =>
        (string?)node.Elements("string").FirstOrDefault(element => (string?)element.Attribute("name") == name)?.Attribute("value");
}

public sealed record TrackArticulations(ExpressionMap? Map, string Requirements)
{
    public IReadOnlyList<string> Missing() => MissingFrom(Map?.ArticulationNames() ?? []);

    public IReadOnlyList<string> MissingFrom(IEnumerable<string> names)
    {
        var available = names.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Requirements.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase).Where(name => !available.Contains(name)).ToArray();
    }
}
