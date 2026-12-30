// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

namespace ComposerAtlas.Core;

/// <summary>What one added folder contains. The catalogs of the vendors read these places.</summary>
public sealed record FoundLibraries(string Folder, IReadOnlyList<string> EastWestLibraries, IReadOnlyList<KontaktFolder> KontaktLibraries,
    IReadOnlyList<string> NksFolders, IReadOnlyList<string> Vst3Presets);

/// <summary>
/// Searches the added folders once for all vendors. Sample folders can hold hundreds of thousands of files on slow drives,
/// so the search leaves them out and only enters the instrument folder of a library.
/// </summary>
public static class LibrarySearch
{
    private const string Instruments = "Instruments";
    private static readonly Lock Access = new();
    private static readonly Dictionary<SearchFolder, FoundLibraries> Known = [];

    /// <summary>The contents of the added folders. Each folder is searched only once until Forget is called.</summary>
    public static FoundLibraries[] Current()
    {
        lock (Access)
        {
            var folders = SearchPaths.Current.Folders;
            foreach (var removed in Known.Keys.Except(folders).ToArray())
                Known.Remove(removed);
            foreach (var folder in folders.Where(folder => !Known.ContainsKey(folder)))
                Known.Add(folder, Scan(folder.Path, folder.Subfolders));
            return folders.Select(folder => Known[folder]).ToArray();
        }
    }

    /// <summary>The next search reads all folders again.</summary>
    public static void Forget()
    {
        lock (Access)
            Known.Clear();
    }

    public static FoundLibraries Scan(string folder, bool subfolders = true)
    {
        var eastWest = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var kontakt = new List<KontaktFolder>();
        var nks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var presets = new List<string>();
        var patches = new List<string>();
        var pending = new Stack<string>([folder]);
        while (pending.TryPop(out var current))
        {
            FileSystemInfo[] entries;
            try { entries = new DirectoryInfo(current).GetFileSystemInfos(); }
            // A folder that cannot be read must not hide the others.
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { continue; }
            foreach (var file in entries.OfType<FileInfo>())
            {
                if (KontaktCatalog.IsPatchFile(file.Name))
                    patches.Add(file.FullName);
                else if (HasExtension(file, ".vstpreset"))
                    presets.Add(file.FullName);
                else if (HasExtension(file, ".nksf"))
                    nks.Add(Above(file.FullName, IsNksFolder) ?? current);
                else if (OpusCatalog.IsPatchFile(file.Name) && Above(file.FullName, IsEastWestFolder) is { } instruments)
                    eastWest.Add(Path.GetDirectoryName(instruments)!);
            }

            var children = entries.OfType<DirectoryInfo>().Where(child => !child.Attributes.HasFlag(FileAttributes.ReparsePoint)).ToArray();
            var hasSamples = children.Any(child => IsSampleFolder(child.Name));
            // The patch folder of an EastWest library is named after it, like "SD3 Instruments".
            if (hasSamples && children.Any(child => IsEastWestFolder(child.Name)))
            {
                eastWest.Add(current);
                continue;
            }
            if (children.FirstOrDefault(child => child.Name.Equals(Instruments, StringComparison.OrdinalIgnoreCase)) is { } root
                && (hasSamples || entries.Any(entry => HasExtension(entry, ".nicnt"))) && Path.GetFileName(current).Length != 0)
            {
                kontakt.Add(new(Path.GetFileName(current), root.FullName));
                continue;
            }
            // The presets of a Spitfire library are part of it, like the instrument folders above.
            foreach (var child in children.Where(child => subfolders ? !IsSampleFolder(child.Name) : current == folder && IsNksFolder(child.Name)))
                pending.Push(child.FullName);
        }

        // Without a recognized library, "Instruments" still separates the libraries, then the first subfolder.
        kontakt.AddRange(patches.GroupBy(LibraryRoot, StringComparer.OrdinalIgnoreCase)
            .Select(group => new KontaktFolder(LibraryName(group.Key), group.Key, [.. group.Order(StringComparer.OrdinalIgnoreCase)])));
        return new(folder, [.. eastWest.Where(library => Path.GetFileName(library).Length != 0).Order(StringComparer.OrdinalIgnoreCase)],
            [.. kontakt.OrderBy(library => library.InstrumentRoot, StringComparer.OrdinalIgnoreCase)],
            [.. nks.Order(StringComparer.OrdinalIgnoreCase)], [.. presets.Order(StringComparer.OrdinalIgnoreCase)]);

        string LibraryRoot(string patch)
        {
            if (Above(patch, name => name.Equals(Instruments, StringComparison.OrdinalIgnoreCase)) is { } instruments
                && Path.GetFileName(Path.GetDirectoryName(instruments)) is { Length: > 0 })
                return instruments;
            var parts = Path.GetRelativePath(folder, patch).Split(Path.DirectorySeparatorChar);
            return parts.Length > 1 ? Path.Combine(folder, parts[0]) : folder;
        }

        // The outermost folder with a matching name, from the added folder down to the file.
        string? Above(string file, Func<string, bool> matches)
        {
            string? found = null;
            for (var parent = Path.GetDirectoryName(file); parent is not null && parent.Length >= folder.Length; parent = Path.GetDirectoryName(parent))
                if (matches(Path.GetFileName(parent)))
                    found = parent;
            return found;
        }
    }

    private static string LibraryName(string root)
    {
        var name = Path.GetFileName(root);
        if (name.Equals(Instruments, StringComparison.OrdinalIgnoreCase) && Path.GetFileName(Path.GetDirectoryName(root)) is { Length: > 0 } parent)
            return parent;
        return name.Length == 0 ? root : name;
    }

    private static bool IsSampleFolder(string name) => name.EndsWith("Samples", StringComparison.OrdinalIgnoreCase);
    private static bool IsNksFolder(string name) => name.Equals("NKS", StringComparison.OrdinalIgnoreCase);
    private static bool IsEastWestFolder(string name) => name.EndsWith(" " + Instruments, StringComparison.OrdinalIgnoreCase);
    private static bool HasExtension(FileSystemInfo file, string extension) => file.Extension.Equals(extension, StringComparison.OrdinalIgnoreCase);
}
