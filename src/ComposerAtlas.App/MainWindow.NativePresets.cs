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
    private const int OpusSourceIndex = 0;
    private const int RetrologueSourceIndex = 1;
    private const int NativePresetSourceIndex = 2;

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
        vendor = null;
        SearchBox.Text = "";
        if (CatalogSource.SelectedIndex != NativePresetSourceIndex)
            CatalogSource.SelectedIndex = NativePresetSourceIndex;
        else
            Browse();
        ExpandGroupOf(reference);
        if (Patches.Items.OfType<StoredPatch>().FirstOrDefault(patch => patch.Reference == reference) is { } saved)
        {
            Patches.SelectedItem = saved;
            Patches.ScrollIntoView(saved);
        }
        Status.Text = Format("NativePresetSaved", name.Text.Trim());
    });
}
