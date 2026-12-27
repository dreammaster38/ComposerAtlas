// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace ComposerAtlas.Core;

public static class TemplateFile
{
    private const int CurrentFormatVersion = 2;
    internal static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        Converters =
        {
            new JsonStringEnumConverter<SettingMode>(JsonNamingPolicy.CamelCase, allowIntegerValues: false),
            new JsonStringEnumConverter<ProductionProfile>(JsonNamingPolicy.CamelCase, allowIntegerValues: false),
            new JsonStringEnumConverter<ProductionRole>(JsonNamingPolicy.CamelCase, allowIntegerValues: false)
        }
    };

    public static Task SaveAsync(string path, Template template, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(template);
        return SaveDocumentAsync(path, new Document(CurrentFormatVersion, template), cancellationToken);
    }

    internal static async Task SaveDocumentAsync<T>(string path, T document, CancellationToken cancellationToken)
    {
        var destination = Path.GetFullPath(path);
        var pendingPath = Path.Combine(Path.GetDirectoryName(destination)!, $".ctemplate-{Guid.NewGuid():N}.tmp");

        try
        {
            await using (var stream = new FileStream(pendingPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await JsonSerializer.SerializeAsync(stream, document, Options, cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(pendingPath, destination, overwrite: true);
        }
        finally
        {
            File.Delete(pendingPath);
        }
    }

    public static async Task<Template> LoadAsync(string path, CancellationToken cancellationToken = default)
    {
        await using var stream = File.OpenRead(path);
        var json = await JsonNode.ParseAsync(stream, cancellationToken: cancellationToken);
        if (json is not JsonObject root || root["formatVersion"] is not JsonValue version || !version.TryGetValue<int>(out var formatVersion))
            throw new InvalidDataException("The template must declare an integer formatVersion.");
        if (formatVersion is < 1 or > CurrentFormatVersion)
            throw new NotSupportedException($"Template format version {formatVersion} is not supported.");

        if (formatVersion == 1)
            NameStringsGroups(root);
        var template = root.Deserialize<Document>(Options)!.Template;
        if (template.Halls is { } halls)
            TrackRouting.ValidateHalls(halls);
        foreach (var track in TrackRouting.AllTracks(template))
            if (TrackRouting.GroupName(track) is { } group)
                TrackRouting.ValidateName(group);
        return template;
    }

    /// <summary>Format 1 stored whether a track uses the strings group. Later formats store the name of the group.</summary>
    internal static void NameStringsGroups(JsonNode? node)
    {
        if (node is JsonArray items)
            foreach (var item in items)
                NameStringsGroups(item);
        if (node is not JsonObject values)
            return;
        if (values["stringsGroup"] is JsonObject group)
        {
            values.Remove("stringsGroup");
            group["value"] = group["value"]!.GetValue<bool>() ? InstrumentFamilies.GroupName(InstrumentFamily.Strings) : "";
            values["group"] = group;
        }
        foreach (var value in values.Select(entry => entry.Value).ToArray())
            NameStringsGroups(value);
    }

    private sealed record Document(int FormatVersion, Template Template);
}
