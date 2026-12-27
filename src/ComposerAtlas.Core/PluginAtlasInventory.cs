// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Text.Json;

namespace ComposerAtlas.Core;

public sealed record PluginAtlasInstrument(string ClassId, string Name, string Vendor, string Version, string ModulePath)
{
    public PatchReference Reference => new(new("plugin-atlas", ClassId.ToUpperInvariant()), Name);
}

public static class PluginAtlasInventory
{
    public static string DefaultPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PluginAtlas", "instrument-inventory.json");

    public static PluginAtlasInstrument[] Read(string? path = null) => Read(path, folder => folder.Instruments);

    /// <summary>The installed effects. The list is empty if an older version of Plugin Atlas wrote the file.</summary>
    public static PluginAtlasInstrument[] ReadEffects(string? path = null) => Read(path, folder => folder.Effects ?? []);

    private static PluginAtlasInstrument[] Read(string? path, Func<Folder, PluginAtlasInstrument[]> select)
    {
        try
        {
            using var stream = new FileStream(path ?? DefaultPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var document = JsonSerializer.Deserialize<Document>(stream, JsonSerializerOptions.Web);
            if (document is not { ProtocolVersion: 1, Folders: { } folders })
                throw new InvalidDataException("Unsupported Plugin Atlas instrument inventory.");
            return folders.SelectMany(select)
                .Where(entry => Guid.TryParseExact(entry.ClassId, "N", out _) && !string.IsNullOrWhiteSpace(entry.Name)
                    && Path.IsPathFullyQualified(entry.ModulePath)
                    && Path.GetExtension(entry.ModulePath).Equals(".vst3", StringComparison.OrdinalIgnoreCase))
                .GroupBy(entry => entry.ClassId, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.FirstOrDefault(entry => Path.Exists(entry.ModulePath)) ?? group.First())
                .OrderBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException) { return []; }
    }

    public static bool IsDiscovered(PatchReference reference) => reference.Library.ManufacturerId == "plugin-atlas";
    public static bool NeedsSetup(InstrumentTrack track) => track.NativeSource is null && IsDiscovered(track.Patch);
    public static string PluginId(PatchReference reference) => $"vst3:{reference.Library.LibraryId}";

    private sealed record Document(int ProtocolVersion, Folder[]? Folders);
    private sealed record Folder(string Root, PluginAtlasInstrument[] Instruments, PluginAtlasInstrument[]? Effects = null);
}
