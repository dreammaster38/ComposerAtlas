// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using ComposerAtlas.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ComposerAtlas.App;

public sealed partial class MainWindow
{
    private async void SaveNativePresetClicked(object sender, RoutedEventArgs args) => await WithFileOperation(async () =>
    {
        if (SelectedTrack is not { NativeSource: { } instrument } track)
            return;
        var name = new TextBox { Header = Text("Name"), Text = track.Name };
        var dialog = ProductionDialog($"{Text("SaveNativePreset")} · {instrument.PluginName}", name, Text("Save"));
        name.TextChanged += (_, _) => dialog.IsPrimaryButtonEnabled = !string.IsNullOrWhiteSpace(name.Text);
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || string.IsNullOrWhiteSpace(name.Text))
            return;

        var reference = viewModel.SaveNativePreset(name.Text, track);
        SearchBox.Text = "";
        SelectSource(NativePresetSourceIndex, null);
        ExpandGroupOf(reference);
        if (Patches.Items.OfType<StoredPatch>().FirstOrDefault(patch => patch.Reference == reference) is { } saved)
        {
            Patches.SelectedItem = saved;
            Patches.ScrollIntoView(saved);
        }
        Status.Text = Format("NativePresetSaved", name.Text.Trim());
    });

    private bool SavedPresetsSelected => Patches.SelectedItems.OfType<StoredPatch>().Any()
        && Patches.SelectedItems.OfType<StoredPatch>().All(patch => PickerEntry.FromPatch(patch, pluginVendors).Kind == PickerKind.SavedPreset);

    private void RemoveNativePresetsClicked(object sender, RoutedEventArgs args) => RemoveNativePresets();

    private async void RemoveNativePresets() => await WithFileOperation(async () =>
    {
        if (!SavedPresetsSelected)
            return;
        var presets = SelectedCatalogPatches();
        var references = presets.Select(preset => preset.Reference).ToArray();
        var names = string.Join(", ", presets.Select(preset => Format("QuotedName", preset.Name)));
        var bindings = viewModel.CountPresetBindings(references);
        var message = Format("NativePresetRemoveConfirm", names) + (bindings == 0 ? "" : $" {Format("NativePresetRemoveBindings", bindings)}");
        var dialog = ProductionDialog(Text("RemoveNativePresetTitle"),
            new ScrollViewer { Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap }, MaxHeight = 300 }, Text("RemovePresetAction"));
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            return;
        viewModel.DeleteNativePresets(references);
        Browse();
        Status.Text = Format("NativePresetRemoved", names);
    });
}
