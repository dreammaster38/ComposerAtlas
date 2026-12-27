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

    private static IEnumerable<string> PresetPaths() => Roots().Where(Directory.Exists).SelectMany(root =>
        Directory.EnumerateFiles(root, "*.vstpreset", new EnumerationOptions
        {
            RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint
        }).Select(file => Path.GetRelativePath(root, file).Replace('\\', '/')))
        .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase);

    private static IEnumerable<string> Roots()
    {
        yield return PresetFolder(Environment.SpecialFolder.MyDocuments);
        yield return PresetFolder(Environment.SpecialFolder.CommonApplicationData);
    }
}
