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
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;

namespace ComposerAtlas.App;

public sealed partial class MainWindow
{
    private static readonly ElementTheme[] Themes = [ElementTheme.Default, ElementTheme.Light, ElementTheme.Dark];

    private int searchPathChanges;
    private bool selectingPreferences;

    private void SetSettingsLabels()
    {
        ShowLibrarySearchText();
        LibrarySearchCancel.Content = Text("Cancel");
        AutomationProperties.SetName(LibrarySearchCancel, Text("SearchPathCancel"));
        SettingsMenuItem.Content = SettingsHeading.Text = Text("Settings");
        LanguageBox.Header = Text("SettingsLanguage");
        ThemeBox.Header = Text("SettingsTheme");
        selectingPreferences = true;
        // Languages keep their own names, so that everyone can find theirs.
        SetItems(LanguageBox, [Text("ThemeSystem"), "Deutsch", "English"]);
        SetItems(ThemeBox, [Text("ThemeSystem"), Text("Light"), Text("Dark")]);
        selectingPreferences = false;
        SearchPathsHeading.Text = Text("SearchPaths");
        SearchPathsDescription.Text = Text("SearchPathsDescription");
        AddFolderButton.Content = Text("SearchPathAdd");
        RegistryBox.Content = Text("SearchPathRegistry");
        RegistryDescription.Text = Text("SearchPathRegistryDescription");
        AutomationProperties.SetHelpText(RegistryBox, RegistryDescription.Text);
        // An earlier result is in the previous language.
        SearchPathStatus.Visibility = Visibility.Collapsed;
        RenderSearchPaths();
    }

    private void SelectPreferences()
    {
        selectingPreferences = true;
        LanguageBox.SelectedIndex = (int)AppLanguage.Choice;
        ThemeBox.SelectedIndex = Array.IndexOf(Themes, Shell.RequestedTheme);
        selectingPreferences = false;
    }

    private void LanguageChanged(object sender, SelectionChangedEventArgs args)
    {
        if (selectingPreferences || LanguageBox.SelectedIndex < 0)
            return;
        // The list cannot be replaced while it reports its selection.
        DispatcherQueue.TryEnqueue(() =>
        {
            if (LanguageBox.SelectedIndex != (int)AppLanguage.Choice)
                ChooseLanguage((LanguageChoice)LanguageBox.SelectedIndex);
        });
    }

    private void ThemeChanged(object sender, SelectionChangedEventArgs args)
    {
        if (selectingPreferences || ThemeBox.SelectedIndex < 0)
            return;
        // Default follows the Windows setting, including changes while the app is running.
        Shell.RequestedTheme = Themes[ThemeBox.SelectedIndex];
        ThemePreference.Save(Shell.RequestedTheme);
    }

    private void RenderSearchPaths()
    {
        SearchFolders.Children.Clear();
        foreach (var folder in SearchPaths.Current.Folders)
            SearchFolders.Children.Add(SearchPathRow(folder));
        NoSearchFolders.Text = Text("SearchPathNone");
        NoSearchFolders.Visibility = SearchFolders.Children.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        RegistryBox.IsChecked = SearchPaths.Current.UseRegistry;
    }

    private Grid SearchPathRow(SearchFolder item)
    {
        var folder = item.Path;
        var row = new Grid { ColumnSpacing = 12, ColumnDefinitions = { new(), new() { Width = GridLength.Auto } } };
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = folder, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true });
        var subfolders = new CheckBox { Content = Text("SearchPathSubfolders"), IsChecked = item.Subfolders };
        AutomationProperties.SetName(subfolders, Format("SearchPathSubfoldersNamed", folder));
        subfolders.Click += async (_, _) => await SetSubfoldersAsync(folder, subfolders.IsChecked == true);
        text.Children.Add(subfolders);
        row.Children.Add(text);
        _ = MarkMissingAsync();
        var remove = new Button { Content = Text("SearchPathRemove") };
        AutomationProperties.SetName(remove, Format("SearchPathRemoveNamed", folder));
        remove.Click += async (_, _) => await RemoveSearchPathAsync(folder);
        Grid.SetColumn(remove, 1);
        row.Children.Add(remove);
        return row;

        // A disconnected network drive can take a while to answer.
        async Task MarkMissingAsync()
        {
            if (!await Task.Run(() => Directory.Exists(folder)))
                text.Children.Add(new TextBlock { Text = Text("SearchPathMissing"), Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"] });
        }
    }

    private async void AddFolderClicked(object sender, RoutedEventArgs args)
    {
        string? folder = null;
        await WithFileOperation(async () =>
        {
            var picker = new FolderPicker();
            picker.FileTypeFilter.Add("*");
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
            folder = (await picker.PickSingleFolderAsync())?.Path;
        });
        // Virtual folders such as "This PC" have no path.
        if (!string.IsNullOrEmpty(folder))
            await AddSearchPathAsync(folder);
    }

    private Task AddSearchPathAsync(string folder) => ChangeSearchPathsAsync(() => SearchPaths.Current.Add(folder), foldersChanged: true);

    private async Task RemoveSearchPathAsync(string folder)
    {
        var change = ChangeSearchPathsAsync(() => { SearchPaths.Current.Remove(folder); return true; }, foldersChanged: true, folder);
        // The clicked button is gone now.
        AddFolderButton.Focus(FocusState.Programmatic);
        await change;
    }

    // Without subfolders, the libraries in them have to leave the catalog.
    private Task SetSubfoldersAsync(string folder, bool subfolders) => ChangeSearchPathsAsync(
        () => { SearchPaths.Current.SetSubfolders(folder, subfolders); return true; }, foldersChanged: true, subfolders ? null : folder);

    // Click is not raised when the page itself sets the box.
    private async void RegistryClicked(object sender, RoutedEventArgs args)
    {
        var use = RegistryBox.IsChecked == true;
        await ChangeSearchPathsAsync(() => { SearchPaths.Current.UseRegistry = use; return true; }, foldersChanged: false);
    }

    private async Task ChangeSearchPathsAsync(Func<bool> change, bool foldersChanged, string? removedFolder = null)
    {
        // Only the last change reports its result.
        var number = ++searchPathChanges;
        try
        {
            if (!change())
            {
                ShowSearchPathStatus(Text("SearchPathKnown"));
                return;
            }
            // A changed checkbox keeps its row and the keyboard focus.
            if (SearchPaths.Current.Folders.Length != SearchFolders.Children.Count)
                RenderSearchPaths();
            ShowSearchPathStatus(Text("SearchPathScanning"));
            var libraries = await viewModel.ApplySearchPathsAsync(foldersChanged, removedFolder);
            if (number == searchPathChanges)
                ShowSearchPathStatus(Format("SearchPathScanned", libraries.ToString("N0", CultureInfo.CurrentCulture)));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException
            or System.Text.Json.JsonException or InvalidDataException or Microsoft.Data.Sqlite.SqliteException)
        {
            // The settings may not have been saved.
            RenderSearchPaths();
            if (number == searchPathChanges)
                ShowSearchPathStatus(ErrorText.Describe(error));
        }
        catch (OperationCanceledException)
        {
            if (number == searchPathChanges)
                ShowSearchPathStatus(Text("SearchPathCanceled"));
        }
        if (source != NativePresetSourceIndex)
            Browse();
        // The user may have left the settings in the meantime.
        if (number == searchPathChanges && SettingsPage.Visibility == Visibility.Collapsed)
            Status.Text = SearchPathStatus.Text;
    }

    private async void LibrarySearchChanged()
    {
        if (!viewModel.IsSearching)
        {
            var focused = LibrarySearchCancel.FocusState != FocusState.Unfocused;
            LibrarySearchBar.Visibility = Visibility.Collapsed;
            if (focused)
                (MainMenu.SelectedItem as Control)?.Focus(FocusState.Programmatic);
            return;
        }
        ShowLibrarySearchText();
        if (LibrarySearchBar.Visibility == Visibility.Visible)
            return;
        // Most searches end before the bar would be readable.
        await Task.Delay(500);
        if (viewModel.IsSearching)
            LibrarySearchBar.Visibility = Visibility.Visible;
    }

    private void ShowLibrarySearchText() => LibrarySearchText.Text = Text(viewModel.IsCancelingSearch ? "SearchPathCanceling" : "SearchPathScanning");

    private void LibrarySearchCancelClicked(object sender, RoutedEventArgs args) => viewModel.CancelSearch();

    private void ShowSearchPathStatus(string text)
    {
        SearchPathStatus.Text = text;
        SearchPathStatus.Visibility = Visibility.Visible;
        FrameworkElementAutomationPeer.FromElement(SearchPathStatus)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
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
    }

    /// <summary>Replaces the texts of a list and keeps the selected position.</summary>
    private static void SetItems(ComboBox box, string[] items)
    {
        var selected = box.SelectedIndex;
        box.ItemsSource = items;
        box.SelectedIndex = selected;
    }
}
