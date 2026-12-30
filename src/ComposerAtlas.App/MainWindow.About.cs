// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Reflection;
using ComposerAtlas.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace ComposerAtlas.App;

public sealed partial class MainWindow
{
    private void SetAboutLabels()
    {
        EditorItem.Content = Text("Editor");
        AboutItem.Content = AboutHeading.Text = Text("About");
        AboutVersionText.Text = DescribeVersion();
        AboutDescriptionText.Text = Text("AboutDescription");
        ReleaseNotesLink.Content = Text("AboutReleaseNotes");
        ReportProblemLink.Content = Text("AboutReportProblem");
        SourceCodeLink.Content = Text("SourceCode");
        LicenseHeading.Text = Text("License");
        ThirdPartyLink.Content = Text("ThirdPartyLicenses");
    }

    private static string DescribeVersion()
    {
        // The build adds the commit after a plus sign.
        var parts = typeof(MainWindow).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+');
        if (!parts[0].EndsWith("-dev", StringComparison.Ordinal))
            return Format("AboutVersion", parts[0]);
        // Builds from the source folder have no number of their own, so they name the release they are based on.
        var commit = parts.Length > 1 ? parts[1][..Math.Min(7, parts[1].Length)] : "";
        return Format("AboutDevelopmentVersion", ReleaseNotes.Read(ReadDocument("CHANGELOG.md"))[0].Version, commit).TrimEnd();
    }

    /// <summary>Shows the page of a menu item. Items without a page of their own belong to the editor.</summary>
    private void ShowPage(NavigationViewItem item)
    {
        if (item != SettingsMenuItem && item != AboutItem)
            item = EditorItem;
        EditorPage.Visibility = item == EditorItem ? Visibility.Visible : Visibility.Collapsed;
        SettingsPage.Visibility = item == SettingsMenuItem ? Visibility.Visible : Visibility.Collapsed;
        AboutPage.Visibility = item == AboutItem ? Visibility.Visible : Visibility.Collapsed;
        MainMenu.SelectedItem = item;
    }

    private void PageEscape(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        ShowPage(EditorItem);
        EditorItem.Focus(FocusState.Keyboard);
    }

    private async void LicenseClicked(object sender, RoutedEventArgs args) => await ShowLicenseAsync((string)LicenseLink.Content, "LICENSE.txt");
    private async void ThirdPartyClicked(object sender, RoutedEventArgs args) => await ShowLicenseAsync((string)ThirdPartyLink.Content, "THIRD-PARTY-NOTICES.txt");

    private Task ShowLicenseAsync(string title, string fileName) => WithFileOperation(async () =>
    {
        var dialog = ProductionDialog(title, new ScrollViewer
        {
            Content = new TextBlock { Text = ReadDocument(fileName), TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true }
        }, "");
        dialog.CloseButtonText = Text("ExportReviewClose");
        dialog.Resources["ContentDialogMaxWidth"] = 720d;
        await dialog.ShowAsync();
    });

    /// <summary>Reads a text file that is embedded in the app.</summary>
    private static string ReadDocument(string name)
    {
        using var reader = new StreamReader(typeof(MainWindow).Assembly.GetManifestResourceStream(name)!);
        return reader.ReadToEnd();
    }
}
