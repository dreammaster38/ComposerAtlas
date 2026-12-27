// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Text.Json;

namespace ComposerAtlas.Core;

public sealed record CatalogPatch(string Name, PatchReference Reference);

public sealed record OpusInstallation(string ModulePath, string Source, string? Version = null);

public sealed class OpusCatalog
{
    public const string LibraryFolder = "EW Hollywood Strings Diamond";
    public const string InstrumentFolder = "Hollywood Strings Opus Instruments";
    public const string OpusClassId = "ABCDEF019182FAEB2D45572D45774F70";
    public static LibraryReference Library { get; } = new("eastwest", "hollywood-strings");

    private readonly CatalogPatch[] patches;

    private OpusCatalog(string libraryRoot, CatalogPatch[] patches)
    {
        LibraryRoot = libraryRoot;
        this.patches = patches;
    }

    public string LibraryRoot { get; }
    public int Count => patches.Length;

    public static OpusCatalog Open(string? libraryRoot = null, string? libraryConfiguration = null)
    {
        var root = Path.GetFullPath(libraryRoot ?? FindLibrary(libraryConfiguration));
        var instrumentRoot = Path.Combine(root, InstrumentFolder);
        if (!Directory.Exists(instrumentRoot))
            throw new DirectoryNotFoundException($"Opus instrument folder not found: {instrumentRoot}");

        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = false,
            AttributesToSkip = FileAttributes.ReparsePoint
        };
        var entries = Directory.EnumerateFiles(instrumentRoot, "*", options)
            .Where(file => Path.GetExtension(file).Equals(".oib", StringComparison.OrdinalIgnoreCase))
            .Select(file => new CatalogPatch(
                Path.GetFileNameWithoutExtension(file),
                new PatchReference(Library, Path.GetRelativePath(instrumentRoot, file).Replace('\\', '/'))))
            .OrderBy(patch => patch.Reference.RelativePath, StringComparer.OrdinalIgnoreCase)
            .ThenBy(patch => patch.Reference.RelativePath, StringComparer.Ordinal)
            .ToArray();

        return new OpusCatalog(root, entries);
    }

    public IEnumerable<CatalogPatch> Search(string query)
    {
        var terms = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return patches.Where(patch => terms.All(term =>
            patch.Reference.RelativePath.Contains(term, StringComparison.OrdinalIgnoreCase)));
    }

    public static OpusInstallation? FindInstallation(string? pluginAtlasReport = null)
    {
        if (pluginAtlasReport is not null)
        {
            using var stream = File.OpenRead(pluginAtlasReport);
            var report = JsonSerializer.Deserialize<PluginAtlasReport>(stream, JsonSerializerOptions.Web);
            if (report is not { ProtocolVersion: 1 })
                throw new InvalidDataException("Expected a Plugin Atlas scanner report with protocolVersion 1.");
            if (!string.IsNullOrEmpty(report.Error))
                throw new InvalidDataException($"Plugin Atlas scanner error: {report.Error}");

            var opus = report.Classes?.FirstOrDefault(candidate =>
                string.Equals(candidate?.ClassId, OpusClassId, StringComparison.OrdinalIgnoreCase));
            if (opus is not null && report.ModulePath is { } path && Path.IsPathFullyQualified(path)
                && Path.GetExtension(path).Equals(".vst3", StringComparison.OrdinalIgnoreCase)
                && Path.Exists(path))
            {
                return new OpusInstallation(path, "Plugin Atlas", opus.Version);
            }

            throw new InvalidDataException("The Plugin Atlas report does not identify an installed Opus VST3 module.");
        }

        var commonFiles = Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles);
        var bundle = Path.Combine(commonFiles, "VST3", "Opus.vst3");
        return Path.Exists(bundle) ? new OpusInstallation(bundle, "VST3 directory") : null;
    }

    private static string FindLibrary(string? configuration)
    {
        configuration ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "East West", "LibraryFolders.json");
        if (!File.Exists(configuration))
            throw new FileNotFoundException($"EastWest library configuration not found. Use --library-root.", configuration);

        using var stream = File.OpenRead(configuration);
        var settings = JsonSerializer.Deserialize<EastWestConfiguration>(stream, JsonSerializerOptions.Web);
        var candidates = (settings?.LibraryFolders ?? [])
            .Where(folder => !string.IsNullOrWhiteSpace(folder?.Path))
            .Select(folder => Path.GetFullPath(Path.Combine(folder!.Path!, LibraryFolder)))
            .Where(root => Directory.Exists(Path.Combine(root, InstrumentFolder)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(2)
            .ToArray();

        return candidates.Length switch
        {
            1 => candidates[0],
            0 => throw new DirectoryNotFoundException($"No {LibraryFolder} Opus installation is listed in {configuration}. Use --library-root."),
            _ => throw new InvalidDataException($"Multiple {LibraryFolder} installations found. Select one with --library-root.")
        };
    }

    private sealed record EastWestConfiguration(LibraryFolderEntry?[]? LibraryFolders);
    private sealed record LibraryFolderEntry(string? Path);
    private sealed record PluginAtlasReport(int ProtocolVersion, string? ModulePath, PluginClass?[]? Classes, string? Error);
    private sealed record PluginClass(string? ClassId, string? Version);
}
