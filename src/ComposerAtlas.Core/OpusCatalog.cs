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

/// <summary>An installed EastWest library. The root is the folder that patch references are relative to.</summary>
public sealed record OpusLibrary(LibraryReference Reference, string Name, string InstrumentRoot);

/// <summary>The EastWest libraries on this computer and their patches.</summary>
public sealed class OpusCatalog
{
    public const string LibraryFolder = "EW Hollywood Strings Diamond";
    public const string InstrumentFolder = "Hollywood Strings Opus Instruments";
    public const string OpusClassId = "ABCDEF019182FAEB2D45572D45774F70";
    private const string Manufacturer = "eastwest";
    private const string OpusExtension = ".oib";
    private const string PlayExtension = ".ewi";
    public static LibraryReference Library { get; } = new(Manufacturer, "hollywood-strings");

    private readonly CatalogPatch[] patches;

    private OpusCatalog(OpusLibrary[] libraries, CatalogPatch[] patches)
    {
        Libraries = libraries;
        this.patches = patches;
    }

    public IReadOnlyList<OpusLibrary> Libraries { get; }
    public int Count => patches.Length;

    public static bool IsPatch(PatchReference patch) => patch.Library.ManufacturerId == Manufacturer;

    /// <summary>Opus converts the older PLAY patches while loading. Their file cannot be written into a track directly.</summary>
    public static bool IsPlayPatch(PatchReference patch) => IsPatch(patch) && HasExtension(patch.RelativePath, PlayExtension);

    internal static bool IsPatchFile(string path) => HasExtension(path, OpusExtension) || HasExtension(path, PlayExtension);

    /// <summary>
    /// Reads one library folder or, without a folder, all libraries in the EastWest configuration and in the added folders.
    /// A given configuration is read without the folders added on this computer.
    /// </summary>
    public static OpusCatalog Open(string? libraryRoot = null, string? libraryConfiguration = null,
        IReadOnlyList<FoundLibraries>? added = null, CancellationToken cancellation = default)
    {
        added ??= libraryRoot is null && libraryConfiguration is null ? LibrarySearch.Current(cancellation) : [];
        var libraries = new List<OpusLibrary>();
        var patches = new List<CatalogPatch>();
        foreach (var folder in libraryRoot is null ? LibraryFolders(libraryConfiguration, added) : [Path.GetFullPath(libraryRoot)])
        {
            var reference = Identify(folder);
            if (libraries.Any(library => library.Reference == reference) || FindPatches(folder, cancellation) is not { } found)
                continue;
            libraries.Add(new(reference, DisplayName(folder), found.Root));
            patches.AddRange(found.Files.Select(file => new CatalogPatch(Path.GetFileNameWithoutExtension(file),
                new PatchReference(reference, Path.GetRelativePath(found.Root, file).Replace('\\', '/')))));
        }
        if (libraries.Count == 0)
            throw new DirectoryNotFoundException("No EastWest library with patches was found. Add its folder in the settings or use --library-root.");
        return new(libraries.ToArray(), patches.OrderBy(patch => patch.Reference.Library.LibraryId, StringComparer.Ordinal)
            .ThenBy(patch => patch.Reference.RelativePath, StringComparer.OrdinalIgnoreCase)
            .ThenBy(patch => patch.Reference.RelativePath, StringComparer.Ordinal).ToArray());
    }

    public IEnumerable<CatalogPatch> Search(string query)
    {
        var terms = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return patches.Where(patch => terms.All(term =>
            patch.Reference.RelativePath.Contains(term, StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>Finds the file of a patch in the installed libraries.</summary>
    public static string ResolvePatch(IReadOnlyDictionary<LibraryReference, string>? instrumentRoots, PatchReference patch)
    {
        if (instrumentRoots is null || !instrumentRoots.TryGetValue(patch.Library, out var root))
            throw new InvalidDataException("The Opus library is missing.");
        if (!Directory.Exists(root))
            throw new DirectoryNotFoundException($"Opus instrument folder not found: {root}");
        var relativePath = patch.RelativePath;
        if (Path.IsPathRooted(relativePath) || !IsPatchFile(relativePath)
            || relativePath.Split('/', '\\').Any(segment => segment is "" or "." or ".."))
            throw new InvalidDataException($"Invalid relative Opus patch path: {relativePath}");

        var path = Path.GetFullPath(Path.Combine(root, relativePath));
        var relative = Path.GetRelativePath(root, path);
        if (Path.IsPathRooted(relative) || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidDataException($"Opus patch is outside its instrument folder: {relativePath}");
        if (!File.Exists(path))
            throw new FileNotFoundException($"Opus patch is missing: {relativePath}", path);
        return path;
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

        var bundle = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles), "VST3", "Opus.vst3");
        return Path.Exists(bundle) ? new OpusInstallation(bundle, "VST3 directory") : null;
    }

    private static string[] LibraryFolders(string? configuration, IReadOnlyList<FoundLibraries> added)
    {
        configuration ??= DefaultConfiguration;
        var configured = File.Exists(configuration) || added.Count == 0 ? ConfiguredFolders(configuration) : [];
        // A disconnected drive must not hide the libraries on the others.
        return configured.Where(Directory.Exists).SelectMany(Children)
            .Concat(added.SelectMany(found => found.EastWestLibraries))
            .ToArray();
    }

    /// <summary>Tells whether the EastWest configuration or an added folder still leads to a library, without searching.</summary>
    public static bool IsSearched(string instrumentRoot, IEnumerable<SearchFolder> folders, string? libraryConfiguration = null)
    {
        if (folders.Any(folder => folder.Subfolders && (instrumentRoot + Path.DirectorySeparatorChar).StartsWith(
            Path.TrimEndingDirectorySeparator(folder.Path) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
            return true;
        // A configured folder contains the libraries, and these contain their instrument folder.
        var parent = Path.GetDirectoryName(Path.GetDirectoryName(instrumentRoot));
        try
        {
            return ConfiguredFolders(libraryConfiguration ?? DefaultConfiguration)
                .Any(folder => Path.TrimEndingDirectorySeparator(folder).Equals(parent, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException) { return false; }
    }

    private static string[] Children(string folder)
    {
        try { return Directory.GetDirectories(folder).Order(StringComparer.OrdinalIgnoreCase).ToArray(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return []; }
    }

    private static string DefaultConfiguration => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "East West", "LibraryFolders.json");

    /// <summary>The folders that the EastWest software uses, including those on disconnected drives.</summary>
    private static string[] ConfiguredFolders(string configuration)
    {
        if (!File.Exists(configuration))
            throw new FileNotFoundException("EastWest library configuration not found. Add the library folder in the settings or use --library-root.", configuration);

        using var stream = File.OpenRead(configuration);
        var settings = JsonSerializer.Deserialize<EastWestConfiguration>(stream, JsonSerializerOptions.Web);
        return (settings?.LibraryFolders ?? []).Where(folder => !string.IsNullOrWhiteSpace(folder?.Path))
            .Select(folder => Path.GetFullPath(folder!.Path!)).ToArray();
    }

    /// <summary>Native Opus patches replace the PLAY patches that older libraries still contain.</summary>
    private static (string Root, string[] Files)? FindPatches(string libraryFolder, CancellationToken cancellation)
    {
        try
        {
            (string Root, string[] Files)? play = null;
            foreach (var root in Directory.EnumerateDirectories(libraryFolder, "*Instruments")
                .OrderByDescending(folder => folder.EndsWith("Opus Instruments", StringComparison.OrdinalIgnoreCase))
                .ThenBy(folder => folder, StringComparer.OrdinalIgnoreCase))
            {
                var files = LibrarySearch.FindFiles(root, IsPatchFile, cancellation)
                    .ToLookup(file => HasExtension(file, OpusExtension));
                if (files[true].Any())
                    return (root, files[true].ToArray());
                if (play is null && files[false].Any())
                    play = (root, files[false].ToArray());
            }
            return play;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return null; }
    }

    private static string DisplayName(string folder)
    {
        var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(folder));
        return name.StartsWith("EW ", StringComparison.OrdinalIgnoreCase) ? name[3..] : name;
    }

    // The folder names are set by the EastWest installer, so the reference is the same on every computer.
    private static LibraryReference Identify(string folder)
    {
        var name = DisplayName(folder);
        return name.Equals(LibraryFolder[3..], StringComparison.OrdinalIgnoreCase) ? Library : new(Manufacturer,
            string.Join('-', new string(name.Select(letter => char.IsLetterOrDigit(letter) ? char.ToLowerInvariant(letter) : ' ').ToArray())
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)));
    }

    private static bool HasExtension(string path, string extension) =>
        Path.GetExtension(path).Equals(extension, StringComparison.OrdinalIgnoreCase);

    private sealed record EastWestConfiguration(LibraryFolderEntry?[]? LibraryFolders);
    private sealed record LibraryFolderEntry(string? Path);
    private sealed record PluginAtlasReport(int ProtocolVersion, string? ModulePath, PluginClass?[]? Classes, string? Error);
    private sealed record PluginClass(string? ClassId, string? Version);
}
