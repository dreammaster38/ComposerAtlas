// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using Microsoft.UI.Xaml;

namespace ComposerAtlas.App;

public sealed partial class MainWindow
{
    private readonly AppUpdate update = new();
    private string? updateVersion;

    private async Task OfferUpdateAsync()
    {
        updateVersion = await update.DownloadAsync();
        if (updateVersion is null)
            return;
        SetUpdateLabels();
        UpdateBar.Visibility = Visibility.Visible;
    }

    private void SetUpdateLabels()
    {
        UpdateBar.Message = Format("UpdateReady", updateVersion);
        UpdateButton.Content = Text("UpdateRestart");
    }

    private async void UpdateClicked(object sender, RoutedEventArgs args) => await WithFileOperation(async () =>
    {
        if (viewModel.IsDirty && !await ConfirmDiscardAsync())
            return;
        update.InstallAfterExit();
        allowClose = true;
        Close();
    });
}
