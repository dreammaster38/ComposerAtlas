// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

namespace ComposerAtlas.Core;

/// <summary>Where the entry comes from and therefore how its track is built. The palette treats all sources alike.</summary>
public enum PickerKind { Plugin, Opus, Retrologue, SavedPreset, Kontakt, Spitfire }

public enum PickerType { Plugin, Patch, Preset }

public enum PickerGrouping { Library, Vendor, Type }

/// <summary>One selectable instrument. Plug-ins are their own library.</summary>
public sealed record PickerEntry(StoredPatch Patch, PickerKind Kind, string Vendor, string Library, string Folder)
{
    public bool Selectable => Patch.Available != false;

    public PickerType Type => Kind switch
    {
        PickerKind.Plugin => PickerType.Plugin,
        PickerKind.Opus or PickerKind.Kontakt => PickerType.Patch,
        _ => PickerType.Preset
    };

    public static PickerEntry FromPatch(StoredPatch patch, PickerKind kind, string vendor, string library) =>
        new(patch, kind, vendor, library, FolderOf(patch, kind));

    public static PickerEntry FromPatch(StoredPatch patch, IReadOnlyDictionary<string, string> pluginVendors)
    {
        var source = patch.Reference.Library;
        var (kind, library) = OpusCatalog.IsPatch(patch.Reference) ? (PickerKind.Opus, patch.LibraryName ?? source.LibraryId)
            : KontaktCatalog.IsPatch(patch.Reference) ? (PickerKind.Kontakt, patch.LibraryName ?? source.LibraryId)
            : SpitfireCatalog.IsPatch(patch.Reference) ? (PickerKind.Spitfire, patch.LibraryName ?? source.LibraryId)
            : source == RetrologueCatalog.Library ? (PickerKind.Retrologue, "Retrologue")
            : PluginAtlasInventory.IsDiscovered(patch.Reference) ? (PickerKind.Plugin, patch.Name)
            : (PickerKind.SavedPreset, patch.NativePluginName ?? "");
        return FromPatch(patch, kind, InstrumentPicker.VendorOf(patch, pluginVendors), library);
    }

    private static string FolderOf(StoredPatch patch, PickerKind kind)
    {
        if (kind is PickerKind.Plugin or PickerKind.SavedPreset)
            return "";
        var path = patch.Reference.RelativePath.Replace('\\', '/');
        var end = path.LastIndexOf('/');
        return end < 0 ? "" : path[..end];
    }
}

/// <summary>Type is set instead of a name when the title has to be localized.</summary>
public sealed record PickerGroup(string Name, PickerType? Type, IReadOnlyList<PickerEntry> Entries);

/// <summary>A vendor, a library or a folder. The key names the whole path.</summary>
public sealed record PickerNode(string Name, string Key, IReadOnlyList<PickerEntry> Entries, IReadOnlyList<PickerNode> Children)
{
    public int Count { get; } = Entries.Count + Children.Sum(child => child.Count);

    /// <summary>The entries of this node and of everything below it.</summary>
    public IEnumerable<PickerEntry> AllEntries() => Entries.Concat(Children.SelectMany(child => child.AllEntries()));
}

public static class InstrumentPicker
{
    /// <summary>Vendors with their libraries and folders. Plug-ins belong directly to the vendor. Saved presets get their own
    /// group before the libraries, or none if its name is empty.</summary>
    public static PickerNode[] Tree(IEnumerable<PickerEntry> entries, string savedPresets) => Nodes(entries, "",
        [entry => entry.Vendor, entry => entry.Kind switch
        {
            PickerKind.Plugin => "",
            PickerKind.SavedPreset => savedPresets,
            _ => entry.Library
        }, entry => entry.Folder]);

    private static PickerNode[] Nodes(IEnumerable<PickerEntry> entries, string parent, ReadOnlySpan<Func<PickerEntry, string>> levels)
    {
        var nodes = new List<PickerNode>();
        foreach (var group in entries.GroupBy(levels[0], StringComparer.OrdinalIgnoreCase)
            .OrderBy(group => parent.Length == 0 || group.First().Kind != PickerKind.SavedPreset)
            .ThenBy(group => group.Key, StringComparer.OrdinalIgnoreCase))
        {
            var key = $"{parent}/{group.Key}";
            // An entry without a value on the next level belongs to this node.
            var next = levels.Length > 1 ? levels[1] : _ => "";
            nodes.Add(new(group.Key, key, Sort(group.Where(entry => next(entry).Length == 0)),
                levels.Length > 1 ? Nodes(group.Where(entry => next(entry).Length != 0), key, levels[1..]) : []));
        }
        return [.. nodes];
    }

    public static PickerEntry[] Filter(IEnumerable<PickerEntry> entries, string query, string? vendor = null)
    {
        var terms = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return entries.Where(entry => (vendor is null || entry.Vendor.Equals(vendor, StringComparison.OrdinalIgnoreCase))
            && terms.All(term => entry.Patch.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || entry.Vendor.Contains(term, StringComparison.OrdinalIgnoreCase)
                || entry.Library.Contains(term, StringComparison.OrdinalIgnoreCase)
                || entry.Folder.Contains(term, StringComparison.OrdinalIgnoreCase))).ToArray();
    }

    /// <summary>Plug-in vendors by class ID. Opus uses one vendor name for its plug-in and its patches.</summary>
    public static Dictionary<string, string> PluginVendors(IEnumerable<PluginAtlasInstrument> plugins) => plugins.ToDictionary(
        plugin => plugin.ClassId, plugin => plugin.ClassId.Equals(OpusCatalog.OpusClassId, StringComparison.OrdinalIgnoreCase)
            ? "EastWest" : plugin.Vendor, StringComparer.OrdinalIgnoreCase);

    public static string VendorOf(StoredPatch patch, IReadOnlyDictionary<string, string> pluginVendors)
    {
        var library = patch.Reference.Library;
        return OpusCatalog.IsPatch(patch.Reference) ? "EastWest"
            : library == KontaktCatalog.Nucleus ? "Audio Imperia"
            // Kontakt does not name the vendors of its libraries.
            : KontaktCatalog.IsPatch(patch.Reference) ? "Kontakt"
            : SpitfireCatalog.IsPatch(patch.Reference) ? SpitfireCatalog.Vendor
            : library == RetrologueCatalog.Library ? "Steinberg Media Technologies"
            : pluginVendors.GetValueOrDefault(library.LibraryId, patch.NativePluginName ?? "");
    }

    /// <summary>Each term must occur in the name, vendor or description.</summary>
    public static bool Matches(StoredPatch patch, IReadOnlyList<string> terms, IReadOnlyDictionary<string, string> pluginVendors)
    {
        var vendor = VendorOf(patch, pluginVendors);
        return terms.All(term => patch.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
            || patch.Description.Contains(term, StringComparison.OrdinalIgnoreCase)
            || vendor.Contains(term, StringComparison.OrdinalIgnoreCase));
    }

    public static string[] Vendors(IEnumerable<PickerEntry> entries) => entries.Select(entry => entry.Vendor)
        .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToArray();

    /// <summary>Library groups start with the vendor, so that the folders of a library follow its plug-ins.</summary>
    public static PickerGroup[] Group(IEnumerable<PickerEntry> entries, PickerGrouping grouping) => grouping == PickerGrouping.Type
        ? entries.GroupBy(entry => entry.Type).OrderBy(group => group.Key)
            .Select(group => new PickerGroup("", group.Key, Sort(group))).ToArray()
        : entries.GroupBy(entry => grouping == PickerGrouping.Vendor ? entry.Vendor
                : entry.Folder.Length != 0 ? $"{entry.Vendor} · {entry.Library} · {entry.Folder}"
                // Patches outside of a folder still belong to their library.
                : entry.Kind is PickerKind.Opus or PickerKind.Kontakt or PickerKind.Spitfire ? $"{entry.Vendor} · {entry.Library}" : entry.Vendor, StringComparer.OrdinalIgnoreCase)
            .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .Select(group => new PickerGroup(group.Key, null, Sort(group))).ToArray();

    private static PickerEntry[] Sort(IEnumerable<PickerEntry> entries) =>
        entries.OrderBy(entry => entry.Patch.Name, StringComparer.OrdinalIgnoreCase).ToArray();
}

/// <summary>Selected entries. Ticking a whole group also assigns its tracks to a folder of that name.</summary>
public sealed class PickerSelectionSet
{
    private readonly Dictionary<PatchReference, string?> items = [];

    public int Count => items.Count;
    public bool Contains(PickerEntry entry) => items.ContainsKey(entry.Patch.Reference);
    public string? Folder(PickerEntry entry) => items.GetValueOrDefault(entry.Patch.Reference);
    public void Clear() => items.Clear();

    public void Toggle(PickerEntry entry)
    {
        if (entry.Selectable && !items.Remove(entry.Patch.Reference))
            items.Add(entry.Patch.Reference, null);
    }

    public void ToggleGroup(string title, IReadOnlyList<PickerEntry> entries)
    {
        var available = entries.Where(entry => entry.Selectable).ToArray();
        if (available.All(Contains))
            foreach (var entry in available)
                items.Remove(entry.Patch.Reference);
        else
            AddGroup(title, available);
    }

    /// <summary>Ticks a vendor or a library. Each library folder inside keeps its own track folder.</summary>
    public void ToggleLibraries(IReadOnlyList<PickerEntry> entries)
    {
        if (entries.Where(entry => entry.Selectable).All(Contains))
            foreach (var entry in entries)
                items.Remove(entry.Patch.Reference);
        else
            foreach (var group in InstrumentPicker.Group(entries, PickerGrouping.Library))
                AddGroup(group.Name, group.Entries);
    }

    public void AddGroup(string title, IReadOnlyList<PickerEntry> entries)
    {
        var available = entries.Where(entry => entry.Selectable).ToArray();
        if (available.Length == 0)
            return;
        // Cubase cuts long track names, so patches of one library folder go without the library name.
        var folder = available[0].Folder;
        var name = folder.Length != 0 && available.All(entry => entry.Folder == folder) ? folder : title;
        foreach (var entry in available)
            items[entry.Patch.Reference] = available.Length > 1 ? name : null;
    }
}
