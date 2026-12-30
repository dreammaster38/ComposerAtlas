// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Text.Json;

namespace ComposerAtlas.Core;

/// <summary>An added folder. Without its subfolders, only the files in it and a library that it is itself are found.</summary>
public sealed record SearchFolder(string Path, bool Subfolders = true);

/// <summary>
/// The folders that the user added for the search for libraries, and whether the entries of installers in the Windows registry are used.
/// These settings belong to this computer, not to a template. Every call reads the file, so that all catalogs and the command line
/// follow a change at once.
/// </summary>
public sealed class SearchPaths(string file)
{
    public static SearchPaths Current { get; } = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ComposerAtlas", "search-paths.json"));

    /// <summary>The added folders, including those that are not available right now.</summary>
    public SearchFolder[] Folders => ReadOrDefault().Folders!;

    /// <summary>On unless the user turned it off.</summary>
    public bool UseRegistry
    {
        get => ReadOrDefault().Registry;
        set => Write(Read() with { Registry = value });
    }

    /// <summary>Returns false if the folder is already in the list.</summary>
    public bool Add(string folder)
    {
        folder = Normalize(folder);
        // A file that cannot be read right now must not be replaced by a list with only the new folder.
        var settings = Read();
        if (settings.Folders!.Any(item => IsSame(item, folder)))
            return false;
        Write(settings with { Folders = [.. settings.Folders!, new(folder)] });
        return true;
    }

    public void Remove(string folder)
    {
        var settings = Read();
        Write(settings with { Folders = settings.Folders!.Where(item => !IsSame(item, folder)).ToArray() });
    }

    public void SetSubfolders(string folder, bool subfolders)
    {
        var settings = Read();
        Write(settings with { Folders = settings.Folders!.Select(item => IsSame(item, folder) ? item with { Subfolders = subfolders } : item).ToArray() });
    }

    private static bool IsSame(SearchFolder item, string folder) => item.Path.Equals(folder, StringComparison.OrdinalIgnoreCase);

    private static string Normalize(string folder) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));

    private Settings ReadOrDefault()
    {
        try { return Read(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return new([]); }
    }

    private Settings Read()
    {
        try
        {
            var stored = JsonSerializer.Deserialize<Settings>(File.ReadAllText(file), JsonSerializerOptions.Web) ?? new([]);
            return stored with
            {
                Folders = (stored.Folders ?? []).OfType<SearchFolder>().Where(item => Path.IsPathFullyQualified(item.Path ?? ""))
                    .Select(item => item with { Path = Normalize(item.Path) }).DistinctBy(item => item.Path, StringComparer.OrdinalIgnoreCase).ToArray()
            };
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException or JsonException) { return new([]); }
    }

    private void Write(Settings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var pending = file + ".tmp";
        File.WriteAllText(pending, JsonSerializer.Serialize(settings, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
        File.Move(pending, file, overwrite: true);
    }

    private sealed record Settings(SearchFolder[]? Folders, bool Registry = true);
}
