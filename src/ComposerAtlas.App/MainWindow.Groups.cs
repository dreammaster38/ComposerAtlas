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

/// <summary>Heading row of the patch library. Its patches follow in the same list while it is expanded.</summary>
public sealed partial class PatchGroup(string title, string key, bool expanded, IReadOnlyList<StoredPatch> patches) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public string Title { get; } = title;
    public string Key { get; } = key;
    public IReadOnlyList<StoredPatch> Patches { get; } = patches;
    public int Count => Patches.Count;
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

    private void RenderGroups(StoredPatch[] patches)
    {
        if (!HasVendors)
            pluginVendors = viewModel.PluginVendors();
        var rows = new List<object>();
        foreach (var group in InstrumentPicker.Group(patches.Select(patch => PickerEntry.FromPatch(patch, pluginVendors)), PickerGrouping.Library))
        {
            // The narrow list leaves out the vendor. The library name is only needed next to other libraries.
            var (library, folder) = (group.Entries[0].Library, group.Entries[0].Folder);
            var key = $"{CatalogSource.SelectedIndex}/{group.Name}";
            var expanded = groupExpansion.TryGetValue(key, out var chosen) ? chosen
                : patches.Length <= ExpandLimit || group.Entries.Any(entry => entry.Kind == PickerKind.Plugin);
            var heading = new PatchGroup(folder.Length == 0 ? group.Name : HasVendors || HasLibraries && vendor is null ? $"{library} · {folder}" : folder, key, expanded,
                group.Entries.Select(entry => entry.Patch).ToArray());
            rows.Add(heading);
            if (expanded)
                rows.AddRange(heading.Patches);
        }
        Patches.ItemsSource = patchRows = new(rows);
    }

    private void ToggleGroup(PatchGroup group)
    {
        var index = patchRows.IndexOf(group);
        if (index < 0)
            return;
        groupExpansion[group.Key] = group.Expanded = !group.Expanded;
        // Changing the rows in place keeps the scroll position and focus.
        for (var item = 0; item < group.Count; item++)
            if (group.Expanded)
                patchRows.Insert(index + 1 + item, group.Patches[item]);
            else
                patchRows.RemoveAt(index + 1);
    }

    private void ExpandGroupOf(PatchReference reference)
    {
        if (patchRows.OfType<PatchGroup>().FirstOrDefault(group => !group.Expanded
            && group.Patches.Any(patch => patch.Reference == reference)) is { } group)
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
