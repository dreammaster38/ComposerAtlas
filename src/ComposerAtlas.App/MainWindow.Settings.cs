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
    private static readonly ElementTheme[] Themes = [ElementTheme.Default, ElementTheme.Light, ElementTheme.Dark];

    private async void SettingsClicked(object sender, RoutedEventArgs args) => await WithFileOperation(async () =>
    {
        var language = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
        var theme = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
        var linkPadding = new Thickness(0, 5, 0, 6);
        var license = new HyperlinkButton { Content = "Mozilla Public License 2.0", Padding = linkPadding };
        var thirdParty = new HyperlinkButton { Padding = linkPadding };
        var sourceCode = new HyperlinkButton { NavigateUri = new Uri("https://github.com/dreammaster38/ComposerAtlas"), Padding = linkPadding };
        var licenseHeader = new TextBlock { Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"] };
        var licenses = new StackPanel
        {
            Children = { licenseHeader, new TextBlock { Text = "© 2026 Thomas Guenther" }, license, thirdParty, sourceCode }
        };
        var dialog = ProductionDialog("", new ScrollViewer
        {
            Content = new StackPanel { Spacing = 16, MinWidth = 320, Children = { language, theme, licenses } }
        }, "");
        var labeling = false;
        void SetDialogLabels()
        {
            labeling = true;
            dialog.Title = Text("Settings");
            dialog.CloseButtonText = Text("ExportReviewClose");
            language.Header = Text("SettingsLanguage");
            // Languages keep their own names, so that everyone can find theirs.
            language.ItemsSource = new[] { Text("ThemeSystem"), "Deutsch", "English" };
            language.SelectedIndex = (int)AppLanguage.Choice;
            theme.Header = Text("SettingsTheme");
            theme.ItemsSource = new[] { Text("ThemeSystem"), Text("Light"), Text("Dark") };
            theme.SelectedIndex = Array.IndexOf(Themes, Shell.RequestedTheme);
            licenseHeader.Text = Text("License");
            thirdParty.Content = Text("ThirdPartyLicenses");
            sourceCode.Content = Text("SourceCode");
            labeling = false;
        }
        SetDialogLabels();
        language.SelectionChanged += (_, _) =>
        {
            if (labeling || language.SelectedIndex < 0 || language.SelectedIndex == (int)AppLanguage.Choice)
                return;
            ChooseLanguage((LanguageChoice)language.SelectedIndex);
            // The list cannot be replaced while it reports its selection.
            DispatcherQueue.TryEnqueue(SetDialogLabels);
        };
        theme.SelectionChanged += (_, _) =>
        {
            if (labeling || theme.SelectedIndex < 0)
                return;
            // Default follows the Windows setting, including changes while the app is running.
            Shell.RequestedTheme = dialog.RequestedTheme = Themes[theme.SelectedIndex];
            ThemePreference.Save(Shell.RequestedTheme);
        };
        // Only one dialog can be open at a time, so the settings make room for the license and come back afterwards.
        (string Title, string FileName)? document = null;
        license.Click += (_, _) => { document = ((string)license.Content, "LICENSE.txt"); dialog.Hide(); };
        thirdParty.Click += (_, _) => { document = ((string)thirdParty.Content, "THIRD-PARTY-NOTICES.txt"); dialog.Hide(); };
        while (true)
        {
            document = null;
            await dialog.ShowAsync();
            if (document is not { } selected)
                break;
            await ShowLicenseAsync(selected.Title, selected.FileName);
        }
    });

    private async Task ShowLicenseAsync(string title, string fileName)
    {
        using var reader = new StreamReader(typeof(MainWindow).Assembly.GetManifestResourceStream(fileName)!);
        var dialog = ProductionDialog(title, new ScrollViewer
        {
            Content = new TextBlock { Text = await reader.ReadToEndAsync(), TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true }
        }, "");
        dialog.CloseButtonText = Text("ExportReviewClose");
        dialog.Resources["ContentDialogMaxWidth"] = 720d;
        await dialog.ShowAsync();
    }

    /// <summary>Shows all texts in the new language. The selection and unapplied track properties stay.</summary>
    private void ChooseLanguage(LanguageChoice choice)
    {
        var untitled = Text("Untitled");
        AppLanguage.Choose(choice);
        ready = false;
        SetLabels();
        ready = true;

        var editor = viewModel.Editor;
        if (viewModel.FilePath is null && !viewModel.IsDirty && !editor.CanUndo && !editor.CanRedo && editor.Current.Name == untitled)
            viewModel.New(Text("Untitled"));
        var current = viewModel.Editor.Current;
        var resources = ResourcePlanning.Assess(current, ReadAvailableMemory());
        RenderProductionHeader(current, resources.ActiveInstruments);
        RenderResourceSummary(resources);
        RenderEdition();
        if (SelectedTrack is { } track)
            RenderTrackSummary(track);
        Browse();
        _ = ScanCatalogSourceAsync(refresh: false);
    }

    /// <summary>Replaces the texts of a list and keeps the selected position.</summary>
    private static void SetItems(ComboBox box, string[] items)
    {
        var selected = box.SelectedIndex;
        box.ItemsSource = items;
        box.SelectedIndex = selected;
    }
}
