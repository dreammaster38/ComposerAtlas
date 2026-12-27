// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Text.Json;
using System.Text.Json.Nodes;

namespace ComposerAtlas.Core;

public static class TemplateModuleFile
{
    private const int FormatVersion = 3;

    public static Task SaveAsync(string path, TemplateModule module, CancellationToken cancellationToken = default)
    {
        Validate(module);
        return TemplateFile.SaveDocumentAsync(path, new Document(FormatVersion, module), cancellationToken);
    }

    public static async Task<TemplateModule> LoadAsync(string path, CancellationToken cancellationToken = default)
    {
        await using var stream = File.OpenRead(path);
        var json = await JsonNode.ParseAsync(stream, cancellationToken: cancellationToken);
        var oldFormat = json is JsonObject root && root["formatVersion"] is JsonValue version
            && version.TryGetValue<int>(out var number) && number == 1;
        if (oldFormat)
            TemplateFile.NameStringsGroups(json);
        var document = json.Deserialize<Document>(TemplateFile.Options)
            ?? throw new InvalidDataException("This file is not a Composer Atlas module.");
        if (document.FormatVersion is < 1 or > FormatVersion)
            throw new NotSupportedException($"Module file format {document.FormatVersion} is not supported.");
        Validate(document.Module);
        return document.Module;
    }

    internal static void Validate(TemplateModule module)
    {
        if (string.IsNullOrWhiteSpace(module.Id) || string.IsNullOrWhiteSpace(module.Name)
            || module.Version < 1 || module.Tracks.Count == 0 || module.Tracks.Any(track => track is null)
            || module.Tracks.DistinctBy(track => track.Id).Count() != module.Tracks.Count)
            throw new InvalidDataException("The module must have a name, version and uniquely identified tracks.");

        if (module.Halls is { } halls)
            TrackRouting.ValidateHalls(halls);
        if (module.Groups is { } groups)
            TrackRouting.ValidateGroups(groups);
        foreach (var track in module.Tracks)
        {
            if (TrackRouting.GroupName(track) is { } group)
                TrackRouting.ValidateName(group);
            track.Inserts?.Value.Validate();
            if (string.IsNullOrWhiteSpace(track.Id) || string.IsNullOrWhiteSpace(track.Name)
                || track.MidiChannel is < 1 or > 16 || track.ModuleOrigin is not null
                || track.Patch.Library.ManufacturerId != "eastwest"
                || string.IsNullOrWhiteSpace(track.Patch.RelativePath)
                || track.Color.Value is not ['#', _, _, _, _, _, _]
                || !track.Color.Value[1..].All(Uri.IsHexDigit)
                || track.Send is { Level.Value: < 0 or > 1 })
                throw new InvalidDataException($"Invalid settings for module track {track.Name}.");
        }
    }

    private sealed record Document(int FormatVersion, TemplateModule Module);
}
