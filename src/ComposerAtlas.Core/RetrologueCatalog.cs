// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

namespace ComposerAtlas.Core;

public static class RetrologueCatalog
{
    public const string PluginId = "steinberg.retrologue";
    public const string ClassId = "CC3695D88FE74881B46E6CCFFB291CFF";
    public const string DefaultPreset = "Retrologue";
    public static LibraryReference Library { get; } = new("steinberg", "retrologue");
    public static string ModulePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles),
        "VST3", "Steinberg", "Retrologue.vst3");

    // Added folders can be large, so they are not searched again with each query.
    private static volatile string[] addedPresets = [];

    public static string PresetFolder(Environment.SpecialFolder folder) =>
        Path.Combine(Environment.GetFolderPath(folder), "VST3 Presets", "Steinberg Media Technologies", "Retrologue");

    public static StoredPatch[] Search(string query)
    {
        var terms = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var installed = Path.Exists(ModulePath);
        return PresetPaths().Prepend(DefaultPreset)
            .Where(path => terms.All(term => $"Steinberg Retrologue {path}".Contains(term, StringComparison.OrdinalIgnoreCase)))
            .Select(path => new StoredPatch(Path.GetFileNameWithoutExtension(path), new(Library, path), false, false, installed))
            .ToArray();
    }

    public static string? ResolvePreset(string relativePath)
    {
        if (relativePath == DefaultPreset)
            return null;
        if (Path.IsPathRooted(relativePath) || relativePath.Split('/', '\\').Any(part => part is "" or "." or "..")
            || !Path.GetExtension(relativePath).Equals(".vstpreset", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Invalid Retrologue preset path.");
        foreach (var root in Roots())
        {
            var file = Path.Combine(root, relativePath);
            if (File.Exists(file))
                return file;
        }
        throw new FileNotFoundException($"Retrologue preset not found: {relativePath}");
    }

    private static IEnumerable<string> PresetPaths() => StandardFolders().SelectMany(FindPresets).Concat(addedPresets)
        .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase);

    /// <summary>Searches the added folders. Until then, only the presets in the standard folders are listed.</summary>
    public static void ScanAddedFolders(CancellationToken cancellation = default) =>
        addedPresets = LibrarySearch.Current(cancellation).SelectMany(found => FindOwnPresets(found, cancellation)).ToArray();

    /// <summary>The relative paths of the presets in an added folder. It can also contain presets of other plug-ins.</summary>
    public static string[] FindOwnPresets(FoundLibraries found, CancellationToken cancellation = default) =>
        found.Vst3Presets.Where(file =>
        {
            cancellation.ThrowIfCancellationRequested();
            return IsOwnPreset(file);
        }).Select(file => Path.GetRelativePath(found.Folder, file).Replace('\\', '/')).ToArray();

    private static string[] FindPresets(string root)
    {
        if (!Directory.Exists(root))
            return [];
        try
        {
            return Directory.EnumerateFiles(root, "*.vstpreset", new EnumerationOptions
            {
                RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint
            }).Select(file => Path.GetRelativePath(root, file).Replace('\\', '/')).ToArray();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return []; }
    }

    // A preset starts with "VST3", a version number and the class ID of its plug-in.
    private static bool IsOwnPreset(string file)
    {
        try
        {
            using var stream = File.OpenRead(file);
            var header = new byte[40];
            return stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) == header.Length && header.AsSpan(0, 4).SequenceEqual("VST3"u8)
                && System.Text.Encoding.ASCII.GetString(header, 8, 32).Equals(ClassId, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return false; }
    }

    private static IEnumerable<string> Roots() => StandardFolders().Concat(SearchPaths.Current.Folders.Select(folder => folder.Path));

    private static string[] StandardFolders() =>
        [PresetFolder(Environment.SpecialFolder.MyDocuments), PresetFolder(Environment.SpecialFolder.CommonApplicationData)];
}
