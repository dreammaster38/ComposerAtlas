// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Collections.ObjectModel;
using System.ComponentModel;
using ComposerAtlas.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace ComposerAtlas.App;

/// <summary>Heading row of the patch library: a vendor, library or folder. Its content follows in the same list while it is expanded.</summary>
public sealed partial class PatchGroup(string title, string key, int depth, bool expanded, IReadOnlyList<StoredPatch> patches,
    IReadOnlyList<PatchGroup> groups, int count) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public string Title { get; } = title;
    public string Key { get; } = key;
    public Thickness Indent { get; } = new(depth * 14, 8, 0, 8);
    public int Count { get; } = count;

    /// <summary>The rows below this heading while it is expanded.</summary>
    public IEnumerable<object> Rows() => patches.Concat(groups.SelectMany(group =>
        group.Expanded ? group.Rows().Prepend(group) : [group]));

    public bool Contains(PatchReference reference) =>
        patches.Any(patch => patch.Reference == reference) || groups.Any(group => group.Contains(reference));

    public string Chevron => Expanded ? "\uE70D" : "\uE76C";
    public bool Expanded
    {
        get;
        set { field = value; PropertyChanged?.Invoke(this, new(nameof(Chevron))); }
    } = expanded;

    // Read by screen readers.
    public override string ToString() => $"{Title} ({Count})";
}

public sealed partial class PatchTemplateSelector : DataTemplateSelector
{
    public DataTemplate? Patch { get; set; }
    public DataTemplate? Group { get; set; }
    protected override DataTemplate? SelectTemplateCore(object item) => item is PatchGroup ? Group : Patch;
    protected override DataTemplate? SelectTemplateCore(object item, DependencyObject container) => SelectTemplateCore(item);
}

public sealed partial class MainWindow
{
    private const int ExpandLimit = 200;
    private readonly Dictionary<string, bool> groupExpansion = new(StringComparer.OrdinalIgnoreCase);
    private ObservableCollection<object> patchRows = [];
    private bool normalizingSelection;
    private int browsedCount;

    private void RenderGroups(StoredPatch[] patches)
    {
        browsedCount = patches.Length;
        var tree = InstrumentPicker.Tree(patches.Select(patch => PickerEntry.FromPatch(patch, pluginVendors)),
            source == NativePresetSourceIndex ? "" : Text("NativePresetSource"));
        var rows = Heading(tree, 0).SelectMany(group => group.Expanded ? group.Rows().Prepend(group) : [group]);
        Patches.ItemsSource = patchRows = new(rows);
    }

    // A long list starts with its vendors. A heading without siblings is opened, because it offers no choice.
    private PatchGroup[] Heading(IReadOnlyList<PickerNode> nodes, int depth) => nodes.Select(node =>
    {
        var key = $"{SourceName}{node.Key}";
        var expanded = groupExpansion.TryGetValue(key, out var chosen) ? chosen : browsedCount <= ExpandLimit || nodes.Count == 1;
        return new PatchGroup(node.Name, key, depth, expanded, node.Entries.Select(entry => entry.Patch).ToArray(),
            Heading(node.Children, depth + 1), node.Count);
    }).ToArray();

    private void ToggleGroup(PatchGroup group)
    {
        var index = patchRows.IndexOf(group);
        if (index < 0)
            return;
        groupExpansion[group.Key] = group.Expanded = !group.Expanded;
        // Changing the rows in place keeps the scroll position and focus.
        foreach (var row in group.Rows().ToArray())
            if (group.Expanded)
                patchRows.Insert(++index, row);
            else
                patchRows.RemoveAt(index + 1);
    }

    private void ExpandGroupOf(PatchReference reference)
    {
        while (patchRows.OfType<PatchGroup>().FirstOrDefault(group => !group.Expanded && group.Contains(reference)) is { } group)
            ToggleGroup(group);
    }

    private void PatchTapped(object sender, TappedRoutedEventArgs args)
    {
        if (args.OriginalSource is FrameworkElement { DataContext: PatchGroup group })
            ToggleGroup(group);
    }

    /// <summary>Headings cannot be selected. Moving to one keeps the selected patches.</summary>
    private bool RemoveGroupsFromSelection(SelectionChangedEventArgs args)
    {
        if (normalizingSelection)
            return true;
        var groups = Patches.SelectedItems.OfType<PatchGroup>().ToArray();
        if (groups.Length == 0)
            return false;
        normalizingSelection = true;
        try
        {
            if (args.AddedItems.All(item => item is PatchGroup))
                foreach (var patch in args.RemovedItems.OfType<StoredPatch>().Where(patchRows.Contains))
                    Patches.SelectedItems.Add(patch);
            foreach (var group in groups)
                Patches.SelectedItems.Remove(group);
        }
        finally { normalizingSelection = false; }
        return false;
    }
}
