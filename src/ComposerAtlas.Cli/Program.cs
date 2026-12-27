// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Text.Json;
using ComposerAtlas.Core;
using Microsoft.Data.Sqlite;

if (args.Length == 0 || args is ["--help"] or ["-h"] or ["catalog", "--help"])
{
    Console.WriteLine("""
        catalog [--search <text>] [--favorites] [--json]
                [--database <sqlite-file>] [--library-root <path>] [--refresh]
                [--plugin-atlas-report <json>] [--library <name>]
                [--add <name> <relative-patch-path> | --favorite <path> | --unfavorite <path>]
        """);
    return 0;
}

try
{
    if (args[0] != "catalog")
        throw new ArgumentException($"Unknown command: {args[0]}. Use --help.");

    string search = "";
    string? root = null;
    string? report = null;
    string? libraryName = null;
    string database = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ComposerAtlas", "catalog.sqlite3");
    string? mutation = null;
    string? patchPath = null;
    string? customName = null;
    bool refresh = false;
    bool favorites = false;
    bool json = false;
    for (var index = 1; index < args.Length; index++)
    {
        switch (args[index])
        {
            case "--search": search = ReadValue(args, ref index); break;
            case "--library-root": root = ReadValue(args, ref index); break;
            case "--library": libraryName = ReadValue(args, ref index); break;
            case "--plugin-atlas-report": report = ReadValue(args, ref index); break;
            case "--database": database = ReadValue(args, ref index); break;
            case "--refresh": refresh = true; break;
            case "--favorites": favorites = true; break;
            case "--add":
            case "--favorite":
            case "--unfavorite":
                if (mutation is not null)
                    throw new ArgumentException("Specify only one catalog change per command.");
                mutation = args[index];
                if (mutation == "--add")
                    customName = ReadValue(args, ref index);
                patchPath = ReadValue(args, ref index);
                break;
            case "--json": json = true; break;
            default: throw new ArgumentException($"Unknown option: {args[index]}");
        }
    }

    OpusInstallation? opus;
    try
    {
        opus = OpusCatalog.FindInstallation(report);
    }
    catch (Exception error) when (report is not null
        && error is (IOException or UnauthorizedAccessException or JsonException or InvalidDataException))
    {
        Console.Error.WriteLine($"Plugin Atlas: {error.Message} Using local VST3 detection.");
        opus = OpusCatalog.FindInstallation();
    }

    using var catalog = new OpusCatalogStore(database);
    if (refresh || root is not null || catalog.Libraries().Length == 0)
    {
        try
        {
            catalog.Refresh(OpusCatalog.Open(root));
        }
        catch (Exception error) when (!refresh && root is null
            && error is (IOException or UnauthorizedAccessException or JsonException or InvalidDataException))
        {
            Console.Error.WriteLine($"EastWest library: {error.Message} Using the saved catalog.");
        }
    }

    var libraries = catalog.Libraries();
    var library = libraryName is null ? null
        : libraries.FirstOrDefault(item => item.Name.Equals(libraryName, StringComparison.OrdinalIgnoreCase)
            || item.Reference.LibraryId.Equals(libraryName, StringComparison.OrdinalIgnoreCase))
        ?? throw new ArgumentException($"Unknown library: {libraryName}. Known libraries: {string.Join(", ", libraries.Select(item => item.Name))}");
    switch (mutation)
    {
        case "--add": catalog.AddCustom(customName!, new(library?.Reference ?? OpusCatalog.Library, patchPath!)); break;
        case "--favorite": catalog.SetFavorite(FindPatch(), true); break;
        case "--unfavorite": catalog.SetFavorite(FindPatch(), false); break;
    }

    var matches = catalog.Search(search, favorites).Where(InLibrary).ToArray();
    if (json)
    {
        var output = new { opus, libraries, database = Path.GetFullPath(database), total = catalog.Count, patches = matches };
        Console.WriteLine(JsonSerializer.Serialize(output, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
    }
    else
    {
        var plugin = opus is null ? "Opus VST3 not detected" : $"Opus {opus.Version}".TrimEnd() + $" ({opus.Source})";
        Console.WriteLine($"{plugin} | {libraries.Length} EastWest libraries | {matches.Length}/{catalog.Count} patches");
        foreach (var patch in matches)
        {
            var favorite = patch.Favorite ? "* " : "  ";
            var entry = patch.Custom ? $"{patch.Name} [custom] | {patch.Reference.RelativePath}" : patch.Reference.RelativePath;
            var availability = patch.Available == false ? " [missing]" : "";
            Console.WriteLine($"{favorite}{patch.LibraryName} | {entry}{availability}");
        }
    }
    return 0;

    bool InLibrary(StoredPatch patch) => library is null || patch.Reference.Library == library.Reference;

    // Different libraries can use the same path.
    PatchReference FindPatch()
    {
        var path = patchPath!.Replace('\\', '/');
        var found = catalog.Search("").Where(patch => InLibrary(patch)
            && patch.Reference.RelativePath.Equals(path, StringComparison.OrdinalIgnoreCase)).ToArray();
        return found.Length switch
        {
            1 => found[0].Reference,
            0 => throw new KeyNotFoundException($"Patch not found: {patchPath}"),
            _ => throw new ArgumentException($"Several libraries contain this patch. Choose one with --library: {string.Join(", ", found.Select(patch => patch.LibraryName))}")
        };
    }
}
catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or JsonException
    or InvalidDataException or SqliteException or KeyNotFoundException or InvalidOperationException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}

static string ReadValue(string[] arguments, ref int index)
{
    if (index + 1 == arguments.Length || arguments[index + 1].StartsWith("--", StringComparison.Ordinal))
        throw new ArgumentException($"Missing value for {arguments[index]}.");
    return arguments[++index];
}
