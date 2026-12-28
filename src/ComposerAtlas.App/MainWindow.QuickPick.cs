// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace ComposerAtlas.App;

public sealed partial class MainWindow
{
    private void SetQuickPickLabels()
    {
        QuickPickItem.Content = Text("QuickPick");
        ToolTipService.SetToolTip(QuickPickItem, $"{Text("QuickPickTitle")} (T)");
    }

    private async void QuickPickClicked(object sender, RoutedEventArgs args) => await ShowQuickPickAsync();

    private async void QuickPickShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        // The letter belongs to a focused text field, including those inside dialogs.
        if (fileOperation || FocusManager.GetFocusedElement(Shell.XamlRoot) is TextBox or PasswordBox or RichEditBox)
            return;
        args.Handled = true;
        ShowPage(about: false);
        await ShowQuickPickAsync();
    }

    private Task ShowQuickPickAsync() => WithFileOperation(async () =>
    {
        var dialog = new QuickPickDialog(viewModel) { XamlRoot = Shell.XamlRoot, RequestedTheme = Shell.RequestedTheme };
        await dialog.ShowAsync();
        ShowEdition();
        if (dialog.AddedTrackId is not { } id)
            return;
        RenderTracks(id);
        Tracks.ScrollIntoView(Tracks.SelectedItem);
        Status.Text = Format("QuickPickAdded", dialog.AddedTracks);
        if (dialog.SkippedTracks.Count != 0)
            Status.Text += " " + Format("QuickPickSkipped", string.Join(", ", dialog.SkippedTracks));
        if (dialog.UnroutedTracks != 0)
            Status.Text += " " + Format("QuickPickUnrouted", dialog.UnroutedTracks);
    });
}
