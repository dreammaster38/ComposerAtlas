// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Globalization;
using ComposerAtlas.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace ComposerAtlas.App;

public sealed partial class MainWindow
{
    private StoredPatch[] browsed = [];
    private Dictionary<string, string> pluginVendors = [];
    private string? vendor;
    private bool syncingVendors;

    // The other sources hold a single vendor.
    private bool HasVendors => CatalogSource.SelectedIndex is NativePresetSourceIndex or AllInstrumentsSourceIndex or PluginAtlasSourceIndex;

    // EastWest is one vendor with many libraries, so the same list offers these instead.
    private bool HasLibraries => CatalogSource.SelectedIndex == OpusSourceIndex;

    private void SetVendorLabels() => AutomationProperties.SetName(VendorFilter, Text(HasLibraries ? "LibraryFilter" : "VendorFilter"));

    /// <summary>Lists the vendors or libraries of the search results. A chosen one stays in the list without results.</summary>
    private void RenderVendors()
    {
        VendorFilter.Visibility = HasVendors || HasLibraries ? Visibility.Visible : Visibility.Collapsed;
        SetVendorLabels();
        if (!HasVendors && !HasLibraries)
            return;
        pluginVendors = viewModel.PluginVendors();
        var counts = browsed.GroupBy(FilterOf, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);
        if (vendor is not null)
            counts.TryAdd(vendor, 0);
        var items = counts.OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
            .Select(item => new VendorItem(item.Key, item.Key, item.Value))
            .Prepend(new VendorItem(null, Text(HasLibraries ? "AllLibraries" : "AllVendors"), browsed.Length)).ToArray();
        syncingVendors = true;
        VendorFilter.ItemsSource = items;
        VendorFilter.SelectedItem = items.First(item => string.Equals(item.Vendor, vendor, StringComparison.OrdinalIgnoreCase));
        syncingVendors = false;
    }

    // Plain data. Opening the list fails when ComboBoxItem elements were replaced by a shorter list.
    private sealed record VendorItem(string? Vendor, string Name, int Count)
    {
        public override string ToString() => $"{Name} ({Count.ToString("N0", CultureInfo.CurrentCulture)})";
    }

    private string VendorOf(StoredPatch patch) => InstrumentPicker.VendorOf(patch, pluginVendors);

    private string FilterOf(StoredPatch patch) => HasLibraries ? patch.LibraryName ?? "" : VendorOf(patch);

    private void VendorFilterChanged(object sender, SelectionChangedEventArgs args)
    {
        if (syncingVendors || VendorFilter.SelectedItem is not VendorItem item)
            return;
        vendor = item.Vendor;
        ShowPatches();
    }

    private void ShowPatches()
    {
        var selection = Patches.SelectedItems.OfType<StoredPatch>().Select(item => item.Reference).ToHashSet();
        var patches = vendor is null || !HasVendors && !HasLibraries ? browsed
            : browsed.Where(patch => FilterOf(patch).Equals(vendor, StringComparison.OrdinalIgnoreCase)).ToArray();
        RenderGroups(patches);
        foreach (var patch in patches.Where(patch => selection.Contains(patch.Reference)))
            Patches.SelectedItems.Add(patch);
        Status.Text = CatalogSource.SelectedIndex == PluginAtlasSourceIndex && !File.Exists(PluginAtlasInventory.DefaultPath)
            ? Text("AtlasScanFirst") : Format("PatchCount", patches.Length);
    }
}
