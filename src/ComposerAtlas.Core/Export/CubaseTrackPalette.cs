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

public sealed class CubaseTrackPalette
{
    // Cubase 15's default Event Colors in palette order. The first swatch has track color ID 2.
    private static readonly uint[] DefaultColors =
    [
        0xE53636, 0xE57636, 0xE5BA3B, 0xD5E84C, 0x8DE536, 0x51D93C, 0x35DE5F, 0x33D697,
        0x30CCCC, 0x40AAE8, 0x5E81EB, 0x796AED, 0xA056EB, 0xCF44E5, 0xE536B9, 0xE53679
    ];
    private const string ColorField = "IntID:2661534894";
    private const string SwatchField = "Farb";
    private readonly uint[] colors;

    private CubaseTrackPalette(uint[] colors) => this.colors = colors;

    public static CubaseTrackPalette Default { get; } = new(DefaultColors);

    public IReadOnlyList<string> Colors => colors.Select(color => $"#{color:X6}").ToArray();

    public static CubaseTrackPalette FromCubasePreferences(string path)
    {
        using var stream = File.OpenRead(path);
        var document = XDocument.Load(stream);
        var set = document.Descendants("obj").FirstOrDefault(element =>
            (string?)element.Attribute("class") == "UColorSet" && (string?)element.Attribute("name") == "Event Colors");
        var list = set?.Elements("list").FirstOrDefault(element => (string?)element.Attribute("name") == "Set");
        var entries = list?.Elements("item").Select(item => ReadArgb((string?)item.Elements("int")
            .FirstOrDefault(element => (string?)element.Attribute("name") == "Color")?.Attribute("value"))).ToArray();
        if (entries is not { Length: > 0 } || entries.Any(value => value is null))
            throw new InvalidDataException("Cubase Event Colors are missing or invalid.");

        return new CubaseTrackPalette(entries.Select(value => value!.Value & 0xFFFFFFu).ToArray());
    }

    internal void Write(XElement track, Setting<string> color)
    {
        var id = color.Mode == SettingMode.Inherited ? 1 : Swatch(color.Value) + 2;

        var attributes = TrackAttributes(track)
            ?? throw new InvalidDataException("Cubase track attributes are missing.");
        if (id == 1)
            FindField(attributes, SwatchField)?.Remove();
        else
            SetField(attributes, SwatchField, id - 2);
        SetField(attributes, ColorField, id);
    }

    /// <summary>A folder only stores the swatch. Without one Cubase shows its default color.</summary>
    internal void WriteFolder(XElement folder, string color) =>
        SetField(TrackAttributes(folder) ?? throw new InvalidDataException("Cubase folder attributes are missing."), SwatchField, Swatch(color));

    private int Swatch(string color)
    {
        if (color.Length != 7 || color[0] != '#'
            || !uint.TryParse(color.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var rgb))
            throw new InvalidDataException($"Invalid track color: {color}");
        return Enumerable.Range(0, colors.Length).MinBy(index => Distance(rgb, colors[index]));
    }

    internal Setting<string> Read(XElement track)
    {
        var index = (int?)FindField(TrackAttributes(track), SwatchField)?.Attribute("value") ?? -1;
        return index >= 0 && index < colors.Length
            ? new($"#{colors[index]:X6}", SettingMode.Individual)
            : new("#4E79A7", SettingMode.Inherited);
    }

    private static XElement? TrackAttributes(XElement track) =>
        track.Elements("member").FirstOrDefault(element => (string?)element.Attribute("name") == "Additional Attributes");

    private static XElement? FindField(XElement? attributes, string name) =>
        attributes?.Elements("int").FirstOrDefault(element => (string?)element.Attribute("name") == name);

    private static void SetField(XElement attributes, string name, int value)
    {
        if (FindField(attributes, name) is { } field)
            field.SetAttributeValue("value", value);
        else
            attributes.Add(new XElement("int", new XAttribute("name", name), new XAttribute("value", value)));
    }

    private static uint? ReadArgb(string? value) =>
        uint.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var unsigned) ? unsigned
        : int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var signed) ? unchecked((uint)signed)
        : null;

    private static int Distance(uint first, uint second)
    {
        var red = (int)((first >> 16) & 255) - (int)((second >> 16) & 255);
        var green = (int)((first >> 8) & 255) - (int)((second >> 8) & 255);
        var blue = (int)(first & 255) - (int)(second & 255);
        return red * red + green * green + blue * blue;
    }
}
