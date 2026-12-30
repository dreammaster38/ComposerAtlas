// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using Microsoft.Data.Sqlite;

namespace ComposerAtlas.Core;

/// <summary>A folder with Kontakt patches and the name that Kontakt shows for it. The patches are listed if they are already known.</summary>
public sealed record KontaktFolder(string Name, string InstrumentRoot, string[]? Patches = null);

/// <summary>An installed Kontakt library. The root is the folder that patch references are relative to.</summary>
public sealed record KontaktLibrary(LibraryReference Reference, string Name, string InstrumentRoot);

/// <summary>The Kontakt libraries on this computer and their patches.</summary>
public sealed class KontaktCatalog
{
    public const string PluginId = "native-instruments.kontakt-8";
    public const string KontaktClassId = "5653544E694B386B6F6E74616B742038";
    private const string Manufacturer = "kontakt";
    private const string Extension = ".nki";

    /// <summary>Nucleus was the first supported library. Existing templates and stored states use this reference.</summary>
    public static LibraryReference Nucleus { get; } = new("audio-imperia", "nucleus");

    private KontaktCatalog(KontaktLibrary[] libraries, StoredPatch[] patches)
    {
        Libraries = libraries;
        Patches = patches;
    }

    /// <summary>Libraries with at least one patch.</summary>
    public IReadOnlyList<KontaktLibrary> Libraries { get; }
    public IReadOnlyList<StoredPatch> Patches { get; }

    public static bool IsPatch(PatchReference patch) => patch.Library == Nucleus || patch.Library.ManufacturerId == Manufacturer;
    // macOS archives contain a "._" file without an instrument for each patch.
    internal static bool IsPatchFile(string name) => Path.GetExtension(name).Equals(Extension, StringComparison.OrdinalIgnoreCase)
        && !name.StartsWith("._", StringComparison.Ordinal);

    public static bool NeedsKontaktSetup(InstrumentTrack track) => track.NativeSource is null && IsPatch(track.Patch);
    public static string KontaktModule => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles),
        "VST3", "Kontakt 8.vst3");

    /// <summary>The settings file in which Kontakt 8 keeps the folders added by the user.</summary>
    public static string UserConfiguration => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Native Instruments", "Kontakt 8", "user_config.db3");

    /// <summary>Finds the patches of the given folders or, without folders, of all libraries that Kontakt knows.</summary>
    public static KontaktCatalog Open(IEnumerable<KontaktFolder>? folders = null)
    {
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint
        };
        var libraries = new List<KontaktLibrary>();
        var patches = new List<StoredPatch>();
        // A folder added by the user can contain other libraries. Their patches stay with the more specific library.
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (library, found) in Identify(folders ?? InstalledFolders()))
        {
            string[] files;
            try
            {
                files = found ?? Directory.EnumerateFiles(library.InstrumentRoot, "*" + Extension, options)
                    .Where(file => IsPatchFile(Path.GetFileName(file)))
                    .Order(StringComparer.OrdinalIgnoreCase).ToArray();
            }
            // A disconnected drive must not hide the other libraries.
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { continue; }
            var own = files.Where(known.Add).ToArray();
            if (own.Length == 0)
                continue;
            libraries.Add(library);
            patches.AddRange(own.Select(file => new StoredPatch(Path.GetFileNameWithoutExtension(file),
                new(library.Reference, Path.GetRelativePath(library.InstrumentRoot, file).Replace('\\', '/')),
                false, false, null, LibraryName: library.Name)));
        }
        return new([.. libraries], [.. patches]);
    }

    /// <summary>The folders of all known libraries. This does not search for patches.</summary>
    public static Dictionary<LibraryReference, string> InstrumentRoots(IEnumerable<KontaktFolder>? folders = null) =>
        Identify(folders ?? InstalledFolders()).ToDictionary(item => item.Library.Reference, item => item.Library.InstrumentRoot);

    /// <summary>Reads the folders that the user added in Kontakt. The list is empty if Kontakt has no readable settings.</summary>
    public static KontaktFolder[] ReadUserFolders(string configuration)
    {
        if (!File.Exists(configuration))
            return [];
        try
        {
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                // Kontakt can have the file open, so a lock must not delay the search for long.
                DataSource = configuration, Mode = SqliteOpenMode.ReadOnly, Pooling = false, DefaultTimeout = 2
            }.ToString());
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT path, alias FROM k_content_path;";
            using var reader = command.ExecuteReader();
            var folders = new List<KontaktFolder>();
            while (reader.Read())
            {
                if (reader.IsDBNull(0) || reader.GetString(0) is not { } path || !Path.IsPathFullyQualified(path))
                    continue;
                path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
                var alias = reader.IsDBNull(1) ? "" : reader.GetString(1);
                folders.Add(new(string.IsNullOrWhiteSpace(alias) ? Path.GetFileName(path) : alias, path));
            }
            return [.. folders.OrderByDescending(folder => folder.InstrumentRoot.Length)
                .ThenBy(folder => folder.InstrumentRoot, StringComparer.OrdinalIgnoreCase)];
        }
        catch (SqliteException) { return []; }
    }

    /// <summary>Finds the file of a patch in the installed libraries.</summary>
    public static string ResolvePatch(IReadOnlyDictionary<LibraryReference, string>? instrumentRoots, PatchReference patch)
    {
        var relativePath = patch.RelativePath;
        if (Path.IsPathRooted(relativePath) || !Path.GetExtension(relativePath).Equals(Extension, StringComparison.OrdinalIgnoreCase)
            || relativePath.Split('/', '\\').Any(part => part is "" or "." or ".." || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0))
            throw new InvalidDataException("Invalid relative Kontakt patch path.");
        if (instrumentRoots is null || !instrumentRoots.TryGetValue(patch.Library, out var root))
            throw new DirectoryNotFoundException($"The Kontakt library was not found: {patch.Library.LibraryId}");
        var path = Path.GetFullPath(Path.Combine(root, relativePath));
        if (!File.Exists(path))
            throw new FileNotFoundException("The Kontakt patch file was not found.", path);
        return path;
    }

    private static KontaktFolder[] InstalledFolders()
    {
        return WithAdded([.. SearchPaths.Current.UseRegistry ? RegisteredFolders() : [], .. ReadUserFolders(UserConfiguration)], LibrarySearch.Current());
    }

    /// <summary>
    /// Appends the libraries in the folders added in Composer Atlas. The detected ones come first, so that their references stay the same.
    /// </summary>
    public static KontaktFolder[] WithAdded(IReadOnlyList<KontaktFolder> detected, IEnumerable<FoundLibraries> added) =>
    [
        .. detected,
        .. added.SelectMany(found => found.KontaktLibraries).DistinctBy(folder => folder.InstrumentRoot, StringComparer.OrdinalIgnoreCase)
            .ExceptBy(detected.Select(folder => folder.InstrumentRoot), folder => folder.InstrumentRoot, StringComparer.OrdinalIgnoreCase)
            // Patches belong to the innermost folder.
            .OrderByDescending(folder => folder.InstrumentRoot.Length).ThenBy(folder => folder.InstrumentRoot, StringComparer.OrdinalIgnoreCase)
    ];

    /// <summary>Installers register their library here. Entries of effects and other plug-ins have no instrument folder.</summary>
    private static KontaktFolder[] RegisteredFolders()
    {
        if (!OperatingSystem.IsWindows())
            return [];
        using var products = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Native Instruments");
        var folders = new List<KontaktFolder>();
        foreach (var name in products?.GetSubKeyNames().Order(StringComparer.OrdinalIgnoreCase) ?? Enumerable.Empty<string>())
        {
            try
            {
                using var product = products!.OpenSubKey(name);
                if (product?.GetValue("ContentDir") is string directory && Path.IsPathFullyQualified(directory)
                    && Path.GetFullPath(Path.Combine(directory, "Instruments")) is var root && Directory.Exists(root))
                    folders.Add(new(name, root));
            }
            catch (Exception error) when (error is System.Security.SecurityException or UnauthorizedAccessException or IOException) { }
        }
        return [.. folders];
    }

    // Kontakt's names are the same on every computer, unlike the installation folders.
    private static IEnumerable<(KontaktLibrary Library, string[]? Patches)> Identify(IEnumerable<KontaktFolder> folders)
    {
        var used = new HashSet<LibraryReference>();
        foreach (var folder in folders)
        {
            var id = string.Join('-', new string(folder.Name.Select(letter =>
                    char.IsLetterOrDigit(letter) ? char.ToLowerInvariant(letter) : ' ').ToArray())
                .Split(' ', StringSplitOptions.RemoveEmptyEntries));
            var reference = id == Nucleus.LibraryId ? Nucleus : new LibraryReference(Manufacturer, id);
            for (var number = 2; !used.Add(reference); number++)
                reference = new(Manufacturer, $"{id}-{number}");
            yield return (new(reference, folder.Name, folder.InstrumentRoot), folder.Patches);
        }
    }
}
