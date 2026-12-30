// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using ComposerAtlas.Core;
using ComposerAtlas.Core.Export;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
using Windows.UI.Text;

namespace ComposerAtlas.App;

public sealed partial class PickerCategory(string? vendor, string name) : INotifyPropertyChanged
{
    private string count = "";

    public event PropertyChangedEventHandler? PropertyChanged;
    public string? Vendor { get; } = vendor;
    public string Name { get; } = name;
    public string Count
    {
        get => count;
        set { count = value; PropertyChanged?.Invoke(this, new(nameof(Count))); }
    }

    // Read by screen readers.
    public override string ToString() => $"{Name} ({Count})";
}

public sealed partial class PickerRow(string title, string detail, string key, int depth, bool expanded, IReadOnlyList<PickerEntry> entries, bool isHeader,
    string hintKey = "QuickPickFolderHint")
    : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public string Title { get; } = title;
    public string Detail { get; } = detail;
    public string Key { get; } = key;
    public int Depth { get; } = depth;
    public bool Expanded { get; } = expanded;
    public IReadOnlyList<PickerEntry> Entries { get; } = entries;
    public bool IsHeader { get; } = isHeader;
    public bool Enabled { get; } = entries.Any(entry => entry.Selectable);
    public bool? Checked { get; private set; } = false;
    public Thickness Indent => new(Depth * 20, 0, 0, 0);
    public FontWeight Weight => IsHeader ? FontWeights.SemiBold : FontWeights.Normal;
    public string? Hint => IsHeader && Entries.Count(entry => entry.Selectable) > 1 ? MainWindow.Text(hintKey) : null;
    public double TextOpacity => Enabled ? 1 : 0.55;
    public string Chevron => !IsHeader ? "" : Expanded ? "\uE70D" : "\uE76C";
    public Visibility DetailVisibility => Detail.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

    // Read by screen readers.
    public override string ToString() => Detail.Length == 0 ? Title : $"{Title}, {Detail}";

    public void Refresh(PickerSelectionSet selection)
    {
        var available = Entries.Where(entry => entry.Selectable).ToArray();
        var count = available.Count(entry => selection.Contains(entry));
        Checked = count == 0 ? false : count == available.Length ? true : null;
        // Raised even without a change, since a click has already altered the check box itself.
        PropertyChanged?.Invoke(this, new(nameof(Checked)));
    }
}

public sealed partial class QuickPickDialog : ContentDialog
{
    private const int ExpandLimit = 200;
    private readonly EditorViewModel viewModel;
    private readonly PickerSelectionSet selection = new();
    private readonly Dictionary<string, bool> expansion = new(StringComparer.OrdinalIgnoreCase);
    private readonly CancellationTokenSource closing = new();
    private PickerEntry[] entries = [];
    private PickerEntry[] results = [];
    private PickerCategory[] categories = [];
    private PickerRow[] rows = [];
    private bool busy;
    private string? exportedFile;

    internal QuickPickDialog(EditorViewModel viewModel)
    {
        this.viewModel = viewModel;
        InitializeComponent();
        Title = Text("QuickPickTitle");
        CloseButtonText = Text("ExportReviewClose");
        SearchBox.PlaceholderText = Text("QuickPickSearch");
        AutomationProperties.SetName(SearchBox, Text("QuickPickSearch"));
        AllTab.Text = Text("QuickPickAll");
        VendorTab.Text = Text("QuickPickVendor");
        TypeTab.Text = Text("QuickPickType");
        SelectAllButton.Content = Text("QuickPickSelectAll");
        ClearButton.Content = Text("QuickPickClear");
        ShowFileButton.Content = Text("QuickPickShowFile");
        CopyPathButton.Content = Text("QuickPickCopyPath");
        RoutingLabel.Text = Text("RoutingMenu");
        AutomationProperties.SetName(RoutingBox, Text("RoutingMenu"));
        RoutingBox.ItemsSource = Enum.GetNames<AutomaticRouting>().Select(name => Text($"QuickPickRouting{name}")).ToArray();
        RoutingBox.SelectedIndex = (int)viewModel.PickerRouting;
        RoutingBox.SelectionChanged += (_, _) => viewModel.PickerRouting = (AutomaticRouting)RoutingBox.SelectedIndex;
        AutomationProperties.SetName(TargetBox, Text("Edition"));
        TargetBox.ItemsSource = EditorViewModel.EditionNames;
        TargetBox.SelectedIndex = (int)EditorViewModel.ExportTarget;
        TargetBox.SelectionChanged += (_, _) =>
        {
            EditorViewModel.ExportTarget = (CubaseExportTarget)TargetBox.SelectedIndex;
            UpdateSelection();
        };
        AutomationProperties.SetName(Categories, Text("QuickPickCategories"));
        AutomationProperties.SetName(Results, Text("AllInstruments"));
        UpdateSelection();
    }

    /// <summary>Last track added to the open template, if the user chose that action.</summary>
    internal string? AddedTrackId { get; private set; }
    internal IReadOnlyList<string> SkippedTracks { get; private set; } = [];
    internal int AddedTracks { get; private set; }
    internal int UnroutedTracks { get; private set; }

    private static string Text(string key) => MainWindow.Text(key);
    private static string Format(string key, params object?[] values) => MainWindow.Format(key, values);

    private async void DialogOpened(ContentDialog sender, ContentDialogOpenedEventArgs args)
    {
        Body.Width = Math.Clamp(XamlRoot.Size.Width - 120, 420, 860);
        Body.Height = Math.Clamp(XamlRoot.Size.Height - 190, 300, 620);
        SearchBox.Focus(FocusState.Programmatic);
        EmptyResults.Text = Text("QuickPickLoading");
        entries = await viewModel.LoadPickerAsync();
        if (closing.IsCancellationRequested)
            return;
        categories = InstrumentPicker.Vendors(entries).Select(vendor => new PickerCategory(vendor, vendor))
            .Prepend(new PickerCategory(null, Text("AllInstruments"))).ToArray();
        Categories.ItemsSource = categories;
        Categories.SelectedIndex = 0;
        Grouping.SelectedItem = AllTab;
        Search();
    }

    private void DialogClosing(ContentDialog sender, ContentDialogClosingEventArgs args) => closing.Cancel();

    private void SearchChanged(object sender, TextChangedEventArgs args) => Search();
    private void CategoryChanged(object sender, SelectionChangedEventArgs args) => Search();
    private void GroupingChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args) => Render();

    private void Search()
    {
        if (categories.Length == 0)
            return;
        foreach (var category in categories)
            category.Count = InstrumentPicker.Filter(entries, SearchBox.Text, category.Vendor).Length.ToString("N0", CultureInfo.CurrentCulture);
        results = InstrumentPicker.Filter(entries, SearchBox.Text, (Categories.SelectedItem as PickerCategory)?.Vendor);
        Render();
    }

    private PickerGrouping SelectedGrouping => Grouping.SelectedItem == VendorTab ? PickerGrouping.Vendor
        : Grouping.SelectedItem == TypeTab ? PickerGrouping.Type : PickerGrouping.Library;

    private void Render()
    {
        var grouping = SelectedGrouping;
        var visible = new List<PickerRow>();
        if (grouping == PickerGrouping.Library)
            AddNodes(visible, InstrumentPicker.Tree(results, Text("NativePresetSource")), 0);
        else
            foreach (var group in InstrumentPicker.Group(results, grouping))
            {
                var title = GroupTitle(group);
                var key = $"{grouping}/{title}";
                var expanded = IsExpanded(key, group.Entries);
                visible.Add(new(title, "", key, 0, expanded, group.Entries, isHeader: true));
                if (expanded)
                    AddEntries(visible, group.Entries, 1);
            }
        rows = [.. visible];
        foreach (var row in rows)
            row.Refresh(selection);
        Results.ItemsSource = rows;
        EmptyResults.Text = rows.Length != 0 || categories.Length == 0 ? ""
            : Text(entries.Length == 0 ? "AtlasScanFirst" : "QuickPickNoResults");
        UpdateSelection();
    }

    /// <summary>Lists vendors, libraries and folders like the patch library. A heading without siblings is opened, because it offers no choice.</summary>
    private void AddNodes(List<PickerRow> visible, IReadOnlyList<PickerNode> nodes, int depth)
    {
        foreach (var node in nodes)
        {
            var key = $"{PickerGrouping.Library}{node.Key}";
            var expanded = IsExpanded(key, node.Entries, nodes.Count == 1);
            visible.Add(new(node.Name, "", key, depth, expanded, node.AllEntries().ToArray(), isHeader: true,
                node.Children.Count == 0 ? "QuickPickFolderHint" : "QuickPickFoldersHint"));
            if (!expanded)
                continue;
            AddEntries(visible, node.Entries, depth + 1);
            AddNodes(visible, node.Children, depth + 1);
        }
    }

    private static void AddEntries(List<PickerRow> visible, IReadOnlyList<PickerEntry> entries, int depth) => visible.AddRange(
        entries.Select(entry => new PickerRow(entry.Patch.Name, Detail(entry), "", depth, false, new[] { entry }, isHeader: false)));

    private bool IsExpanded(string key, IReadOnlyList<PickerEntry> direct, bool single = false) => expansion.TryGetValue(key, out var chosen) ? chosen
        : single || results.Length <= ExpandLimit || direct.Any(entry => entry.Kind == PickerKind.Plugin);

    private static string Detail(PickerEntry entry)
    {
        var origin = entry.Kind == PickerKind.Plugin ? entry.Vendor : entry.Library;
        return entry.Patch.Available == false ? $"{origin} · {Text("QuickPickMissing")}" : origin;
    }

    private static string GroupTitle(PickerGroup group) => group.Type switch
    {
        null => group.Name,
        PickerType.Plugin => Text("QuickPickPlugins"),
        PickerType.Patch => Text("QuickPickPatches"),
        _ => Text("QuickPickPresets")
    };

    private void RowClicked(object sender, ItemClickEventArgs args)
    {
        if (args.ClickedItem is not PickerRow row)
            return;
        if (row.IsHeader)
        {
            var container = Results.ContainerFromItem(row) as ListViewItem;
            var top = container?.TransformToVisual(Results).TransformPoint(default).Y ?? 0;
            var height = container?.ActualHeight ?? 0;
            expansion[row.Key] = !row.Expanded;
            Render();
            if (rows.FirstOrDefault(item => item.IsHeader && item.Key == row.Key) is { } header)
                ShowGroup(header, top, height);
        }
        else if (!busy)
            Toggle(row);
    }

    /// <summary>Keeps the header where it was clicked, or moves it up as far as its entries need, at most to the top.</summary>
    private void ShowGroup(PickerRow header, double top, double rowHeight)
    {
        if (header.Expanded)
        {
            var below = rows.SkipWhile(row => row != header).Skip(1).TakeWhile(row => row.Depth > header.Depth).Count();
            top = Math.Min(top, Results.ActualHeight - (below + 1) * rowHeight);
        }
        Results.UpdateLayout();
        Results.ScrollIntoView(header, ScrollIntoViewAlignment.Leading);
        Results.UpdateLayout();
        if (Results.ContainerFromItem(header) is not ListViewItem container)
            return;
        // The new rows replaced the focused one.
        container.Focus(FocusState.Programmatic);
        if (FindScrollViewer(Results) is { } scroll)
        {
            var current = container.TransformToVisual(Results).TransformPoint(default).Y;
            scroll.ChangeView(null, scroll.VerticalOffset + current - Math.Max(0, top), null, disableAnimation: true);
        }
    }

    private static ScrollViewer? FindScrollViewer(DependencyObject parent)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if ((child as ScrollViewer ?? FindScrollViewer(child)) is { } found)
                return found;
        }
        return null;
    }

    private void HeaderChecked(object sender, RoutedEventArgs args)
    {
        if (sender is CheckBox { Tag: PickerRow row })
            Toggle(row);
    }

    private void Toggle(PickerRow row)
    {
        if (!busy && row.IsHeader && SelectedGrouping == PickerGrouping.Library)
            selection.ToggleLibraries(row.Entries);
        else if (!busy && row.IsHeader)
            selection.ToggleGroup(row.Title, row.Entries);
        else if (!busy)
            selection.Toggle(row.Entries[0]);
        RefreshRows();
    }

    private void SelectAllClicked(object sender, RoutedEventArgs args)
    {
        foreach (var group in InstrumentPicker.Group(results, SelectedGrouping))
            selection.AddGroup(GroupTitle(group), group.Entries);
        RefreshRows();
    }

    private void ClearClicked(object sender, RoutedEventArgs args)
    {
        selection.Clear();
        RefreshRows();
    }

    private void RefreshRows()
    {
        foreach (var row in rows)
            row.Refresh(selection);
        UpdateSelection();
    }

    private void UpdateSelection()
    {
        var count = selection.Count;
        PrimaryButtonText = Format("QuickPickCreate", count);
        SecondaryButtonText = Format("QuickPickAdd", count);
        IsPrimaryButtonEnabled = IsSecondaryButtonEnabled = count != 0 && !busy;
        ClearButton.IsEnabled = count != 0 && !busy;
        RoutingBox.IsEnabled = !busy;
        SelectAllButton.IsEnabled = !busy && results.Any(entry => entry.Selectable);
    }

    private void SearchKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key is Windows.System.VirtualKey.Down)
        {
            Results.Focus(FocusState.Keyboard);
            args.Handled = true;
        }
    }

    private void SearchShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        SearchBox.Focus(FocusState.Keyboard);
        SearchBox.SelectAll();
        args.Handled = true;
    }

    // A combo box opens its list on Enter, even with Ctrl, so the shortcut has to be taken first.
    private async void ComboBoxKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key is not Windows.System.VirtualKey.Enter || ((ComboBox)sender).IsDropDownOpen
            || !Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.Control)
                .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down))
            return;
        args.Handled = true;
        await CreateAsync();
    }

    private async void CreateShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await CreateAsync();
    }

    private async void CreateClicked(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        // Stay open to show the file and allow another selection.
        args.Cancel = true;
        await CreateAsync();
    }

    private Task CreateAsync() => RunAsync(direct: true, async prepared =>
    {
        var export = await viewModel.ExportSelectionAsync(prepared, AppLanguage.IsGerman);
        exportedFile = export.Path;
        var skipped = export.Skipped.Count == 0 ? "" : " " + Format("QuickPickSkipped", string.Join(", ", export.Skipped));
        if (export.Path is not null && prepared.EmptyKontakt != 0)
            skipped += " " + Format("QuickPickKontakt", prepared.EmptyKontakt);
        ShowResult(export.Path is null ? InfoBarSeverity.Error : skipped.Length == 0 ? InfoBarSeverity.Success : InfoBarSeverity.Warning,
            export.Path is null ? Text("QuickPickNothing") : Format("QuickPickCreated", export.Tracks),
            (export.Path is null ? "" : $"{export.Path}\n{Text(EditorViewModel.ExportTarget == CubaseExportTarget.Pro ? "QuickPickImportHint" : "QuickPickImportHintDawProject")}") + skipped
                + (export.Path is null || prepared.Unrouted == 0 ? "" : " " + Format("QuickPickUnrouted", prepared.Unrouted)));
    });

    private async void AddClicked(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = true;
        var added = false;
        await RunAsync(direct: false, prepared =>
        {
            exportedFile = null;
            SkippedTracks = prepared.Failed;
            UnroutedTracks = prepared.Unrouted;
            if (prepared.Template.Tracks.Count == 0)
                ShowResult(InfoBarSeverity.Error, Text("QuickPickNothing"), Format("QuickPickSkipped", string.Join(", ", prepared.Failed)));
            else
            {
                viewModel.Editor.AppendTracks(prepared.Template);
                AddedTrackId = prepared.Template.Tracks[^1].Id;
                AddedTracks = prepared.Template.Tracks.Count;
                added = true;
            }
            return Task.CompletedTask;
        });
        if (added)
            Hide();
    }

    private async Task RunAsync(bool direct, Func<PickerSelection, Task> finish)
    {
        if (busy || selection.Count == 0)
            return;
        busy = true;
        Result.IsOpen = false;
        Busy.Visibility = Visibility.Visible;
        UpdateSelection();
        try
        {
            var chosen = InstrumentPicker.Group(entries.Where(entry => selection.Contains(entry)), PickerGrouping.Library)
                .SelectMany(group => group.Entries).ToArray();
            viewModel.CheckSelectionSize(chosen.Length, direct);
            BusyBar.Maximum = chosen.Length;
            BusyBar.Value = 0;
            BusyText.Text = "";
            var progress = new Progress<(int Done, string Name)>(step =>
            {
                BusyBar.Value = Math.Max(BusyBar.Value, step.Done);
                BusyText.Text = Format("QuickPickPreparing", step.Name, step.Done, chosen.Length);
            });
            var name = $"{Text("QuickPickFileName")} {DateTime.Now:yyyy-MM-dd HH-mm}";
            var prepared = await viewModel.PrepareSelectionAsync(chosen, selection.Folder, direct, viewModel.PickerRouting, name, progress, closing.Token);
            closing.Token.ThrowIfCancellationRequested();
            await finish(prepared);
        }
        catch (OperationCanceledException) when (closing.IsCancellationRequested) { }
        catch (CubaseLimitException error)
        {
            exportedFile = null;
            ShowResult(InfoBarSeverity.Error, Format("LimitTitle", EditorViewModel.EditionName),
                MainWindow.LimitText(error.Issues) + " " + Text("LimitSelection"));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException
            or Microsoft.Data.Sqlite.SqliteException or System.Xml.XmlException)
        {
            exportedFile = null;
            ShowResult(InfoBarSeverity.Error, Text("QuickPickNothing"), ErrorText.Describe(error));
        }
        finally
        {
            busy = false;
            Busy.Visibility = Visibility.Collapsed;
            UpdateSelection();
        }
    }

    private void ShowResult(InfoBarSeverity severity, string title, string message)
    {
        Result.Severity = severity;
        Result.Title = title;
        Result.Message = message;
        ResultActions.Visibility = exportedFile is null ? Visibility.Collapsed : Visibility.Visible;
        Result.IsOpen = true;
    }

    private void ShowFileClicked(object sender, RoutedEventArgs args)
    {
        if (exportedFile is not null)
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{exportedFile}\""))?.Dispose();
    }

    private void CopyPathClicked(object sender, RoutedEventArgs args)
    {
        if (exportedFile is null)
            return;
        var data = new DataPackage();
        data.SetText(exportedFile);
        Clipboard.SetContent(data);
    }
}
