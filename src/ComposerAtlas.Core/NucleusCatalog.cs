// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

namespace ComposerAtlas.Core;

public static class NucleusCatalog
{
    public const string PluginId = "native-instruments.kontakt-8";
    public const string KontaktClassId = "5653544E694B386B6F6E74616B742038";
    public static LibraryReference Library { get; } = new("audio-imperia", "nucleus");
    public static bool NeedsKontaktSetup(InstrumentTrack track) => track.NativeSource is null && track.Patch.Library == Library;
    public static string KontaktModule => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles),
        "VST3", "Kontakt 8.vst3");

    public static string? FindLibrary()
    {
        if (!OperatingSystem.IsWindows())
            return null;
        using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Native Instruments\Nucleus");
        var directory = key?.GetValue("ContentDir") as string;
        return directory is not null && Directory.Exists(Path.Combine(directory, "Instruments")) ? directory : null;
    }

    public static CatalogPatch[] Read(string? libraryRoot)
    {
        if (libraryRoot is null)
            return [];
        var root = Path.Combine(libraryRoot, "Instruments");
        if (!Directory.Exists(root))
            return [];
        return Directory.EnumerateFiles(root, "*.nki", new EnumerationOptions
        {
            RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint
        }).Order(StringComparer.OrdinalIgnoreCase).Select(path => new CatalogPatch(Path.GetFileNameWithoutExtension(path),
            new(Library, Path.GetRelativePath(root, path).Replace('\\', '/')))).ToArray();
    }

    public static string ResolvePatch(string? libraryRoot, string relativePath)
    {
        if (Path.IsPathRooted(relativePath) || !Path.GetExtension(relativePath).Equals(".nki", StringComparison.OrdinalIgnoreCase)
            || relativePath.Split('/', '\\').Any(part => part is "" or "." or ".." || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0))
            throw new InvalidDataException("Invalid relative Nucleus patch path.");
        if (libraryRoot is null)
            throw new DirectoryNotFoundException("The Nucleus instrument library was not found.");
        var path = Path.GetFullPath(Path.Combine(libraryRoot, "Instruments", relativePath));
        if (!File.Exists(path))
            throw new FileNotFoundException("The Nucleus patch file was not found.", path);
        return path;
    }
}
