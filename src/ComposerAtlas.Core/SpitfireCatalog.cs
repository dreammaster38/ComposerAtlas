// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Buffers.Binary;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace ComposerAtlas.Core;

/// <summary>A Spitfire Audio plug-in with its own sounds. The name is also the name of its library.</summary>
public sealed record SpitfirePlugin(LibraryReference Library, string Name, string ClassId, string ModulePath);

/// <summary>The NKS presets of the Spitfire Audio plug-ins. Each file contains the complete state of its plug-in.</summary>
public static partial class SpitfireCatalog
{
    public const string Vendor = "Spitfire Audio";
    private const string Manufacturer = "spitfire-audio";
    private const string Extension = ".nksf";
    private const int MaximumFileSize = 16 * 1024 * 1024;

    public static IReadOnlyList<SpitfirePlugin> Plugins { get; } =
    [
        Plugin("appassionata-strings", "Appassionata Strings", "56535441707374617070617373696F6E", "Appassionata Strings.vst3"),
        Plugin("bbc-symphony-orchestra", "BBC Symphony Orchestra", "56535453616E746262632073796D7068", "BBC Symphony Orchestra (64 Bit).vst3"),
        Plugin("cinematic-pads", "Originals - Cinematic Pads", "565354517A716F6F726967696E616C73", "Originals - Cinematic Pads (64 Bit).vst3"),
        Plugin("epic-choir", "Originals - Epic Choir", "565354457063686F726967696E616C73", "Originals - Epic Choir (64 Bit).vst3"),
        Plugin("symphonic-motions", "Symphonic Motions", "5653545475767673796D70686F6E6963", "Symphonic Motions (64 Bit).vst3")
    ];

    public static bool IsPatch(PatchReference patch) => patch.Library.ManufacturerId == Manufacturer;
    public static bool NeedsSetup(InstrumentTrack track) => track.NativeSource is null && FindPlugin(track.Patch) is not null;
    public static SpitfirePlugin? FindPlugin(PatchReference patch) => Plugins.FirstOrDefault(plugin => plugin.Library == patch.Library);

    /// <summary>Reads the presets of all installed libraries. Unreadable files are left out.</summary>
    public static StoredPatch[] Read(IReadOnlyDictionary<LibraryReference, string>? presetRoots = null,
        CancellationToken cancellation = default)
    {
        presetRoots ??= PresetRoots(cancellation);
        return Plugins.Where(plugin => presetRoots.ContainsKey(plugin.Library)).SelectMany(plugin =>
        {
            var root = presetRoots[plugin.Library];
            string[] files;
            try { files = LibrarySearch.FindFiles(root, HasPresetExtension, cancellation).Order(StringComparer.OrdinalIgnoreCase).ToArray(); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return []; }
            var presets = files.Select(file =>
            {
                cancellation.ThrowIfCancellationRequested();
                return (File: file, Title: ReadTitle(file, plugin));
            }).Where(preset => preset.Title is not null).ToArray();
            var repeated = presets.GroupBy(preset => preset.Title!.Value.Name, StringComparer.OrdinalIgnoreCase)
                .Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            // The choir has the same names for women and men, so only those need their section.
            return presets.Select(preset => new StoredPatch(
                repeated.Contains(preset.Title!.Value.Name) ? $"{preset.Title.Value.Family}: {preset.Title.Value.Name}" : preset.Title.Value.Name,
                new(plugin.Library, Path.GetRelativePath(root, preset.File).Replace('\\', '/')), false, false, null, LibraryName: plugin.Name));
        }).ToArray();
    }

    /// <summary>The registered preset folders. The added folders supply the libraries that are not registered.</summary>
    public static Dictionary<LibraryReference, string> PresetRoots(CancellationToken cancellation = default) =>
        WithAdded(SearchPaths.Current.UseRegistry ? RegisteredRoots() : [], LibrarySearch.Current(cancellation));

    /// <summary>Adds the libraries in the added folders. The presets name their plug-in.</summary>
    public static Dictionary<LibraryReference, string> WithAdded(IReadOnlyDictionary<LibraryReference, string> registered, IEnumerable<FoundLibraries> added)
    {
        var roots = new Dictionary<LibraryReference, string>(registered);
        foreach (var root in added.SelectMany(found => found.NksFolders))
        {
            try
            {
                // Other vendors use the same format. A few files are enough to tell them apart.
                if (Directory.EnumerateFiles(root, "*" + Extension).Order(StringComparer.OrdinalIgnoreCase).Take(3)
                    .Select(FindPlugin).FirstOrDefault(plugin => plugin is not null) is { } library)
                    roots.TryAdd(library.Library, root);
            }
            // A folder that cannot be read must not hide the others.
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
        return roots;
    }

    private static bool HasPresetExtension(string name) => Path.GetExtension(name).Equals(Extension, StringComparison.OrdinalIgnoreCase);
    private static SpitfirePlugin? FindPlugin(string preset) => Plugins.FirstOrDefault(plugin => ReadTitle(preset, plugin) is not null);

    /// <summary>The preset folders that the Spitfire installer registered.</summary>
    private static Dictionary<LibraryReference, string> RegisteredRoots()
    {
        var roots = new Dictionary<LibraryReference, string>();
        if (!OperatingSystem.IsWindows())
            return roots;
        foreach (var plugin in Plugins)
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey($@"SOFTWARE\Native Instruments\{Vendor} - {plugin.Name}");
            if (key?.GetValue("ContentDir") is string folder && Path.IsPathFullyQualified(folder) && Directory.Exists(folder))
                roots.Add(plugin.Library, Path.GetFullPath(folder));
        }
        return roots;
    }

    public static string ResolvePatch(IReadOnlyDictionary<LibraryReference, string> presetRoots, PatchReference patch)
    {
        var relativePath = patch.RelativePath;
        if (Path.IsPathRooted(relativePath) || !Path.GetExtension(relativePath).Equals(Extension, StringComparison.OrdinalIgnoreCase)
            || relativePath.Split('/', '\\').Any(part => part is "" or "." or ".." || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0))
            throw new InvalidDataException("Invalid relative Spitfire preset path.");
        if (!presetRoots.TryGetValue(patch.Library, out var root))
            throw new DirectoryNotFoundException($"The Spitfire library was not found: {patch.Library.LibraryId}");
        var path = Path.GetFullPath(Path.Combine(root, relativePath));
        if (!File.Exists(path))
            throw new FileNotFoundException("The Spitfire preset file was not found.", path);
        return path;
    }

    /// <summary>Returns the plug-in state of an NKS preset.</summary>
    public static byte[] ReadState(string path, SpitfirePlugin plugin)
    {
        if (new FileInfo(path).Length > MaximumFileSize)
            throw new InvalidDataException("The NKS preset is invalid.");
        ReadOnlySpan<byte> data = File.ReadAllBytes(path);
        // RIFF container: PLID names the plug-in, PCHK holds a version number and then the state.
        if (data.Length < 12 || !data[..4].SequenceEqual("RIFF"u8) || !data[8..12].SequenceEqual("NIKS"u8))
            throw new InvalidDataException("The NKS preset is invalid.");
        byte[]? state = null;
        var matches = false;
        for (var position = 12; position + 8 <= data.Length;)
        {
            var size = BinaryPrimitives.ReadUInt32LittleEndian(data[(position + 4)..]);
            if (size > data.Length - position - 8)
                throw new InvalidDataException("The NKS preset is invalid.");
            var chunk = data.Slice(position + 8, (int)size);
            if (data.Slice(position, 4).SequenceEqual("PLID"u8))
                matches = chunk.EndsWith(Convert.FromHexString(plugin.ClassId).AsSpan(3, 4));
            else if (data.Slice(position, 4).SequenceEqual("PCHK"u8) && size > 4)
                state = chunk[4..].ToArray();
            position += 8 + (int)size + (int)(size & 1);
        }
        return matches && state is not null ? state : throw new InvalidDataException("The NKS preset is invalid.");
    }

    private static (string Family, string Name)? ReadTitle(string path, SpitfirePlugin plugin)
    {
        try
        {
            var match = Title().Match(Encoding.UTF8.GetString(ReadState(path, plugin)));
            if (!match.Success)
                return null;
            var title = XElement.Parse(match.Value);
            return (string?)title.Attribute("name") is { Length: > 0 } name ? ((string?)title.Attribute("family") ?? "", name) : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or XmlException) { return null; }
    }

    private static SpitfirePlugin Plugin(string id, string name, string classId, string module) => new(new(Manufacturer, id), name, classId,
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles), "VST3", module));

    [GeneratedRegex("<META [^>]*/>")]
    private static partial Regex Title();
}
