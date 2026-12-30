// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Globalization;
using ComposerAtlas.Core;
using ComposerAtlas.Core.Export;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage.Pickers;

namespace ComposerAtlas.App;

public sealed partial class MainWindow : Window
{
    private readonly EditorViewModel viewModel = new(Text("Untitled"));
    private bool ready;
    private string browsedText = "";
    private bool fileOperation;
    private bool allowClose;
    private bool syncingColor;

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint window);

    public MainWindow()
    {
        InitializeComponent();
        SourceBox.AddHandler(UIElement.TappedEvent, new TappedEventHandler(SourceTapped), handledEventsToo: true);
        viewModel.SearchChanged += LibrarySearchChanged;
        SetLabels();
        Shell.RequestedTheme = ThemePreference.Load();
        SelectPreferences();
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "ComposerAtlas.ico"));
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        // AppWindow uses physical pixels.
        var scale = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0;
        AppWindow.Resize(new Windows.Graphics.SizeInt32(Math.Min((int)(1300 * scale), area.Width - 40), Math.Min((int)(820 * scale), area.Height - 40)));
        AppWindow.Closing += WindowClosing;
        Activated += (_, args) =>
        {
            if (ready && args.WindowActivationState != WindowActivationState.Deactivated
                && source != NativePresetSourceIndex
                && File.GetLastWriteTimeUtc(PluginAtlasInventory.DefaultPath) != atlasInventoryRead)
                Browse();
        };
        _ = OfferUpdateAsync();
    }

    internal static string Text(string key) => AppLanguage.Text(key);
    internal static string Format(string key, params object?[] values) => AppLanguage.Format(key, values);

    private void SetLabels()
    {
        SetQuickPickLabels();
        SetVendorLabels();
        NewItem.Content = Text("NewTemplate");
        OpenItem.Content = Text("Open");
        ImportButton.Content = Text("ImportCubase");
        SaveButton.Content = Text("Save");
        ExportButton.Content = Text("ExportCubase");
        SetEditionLabels();
        CheckExportItem.Content = Text("CheckExport");
        ModulesItem.Content = Text("Modules");
        SaveModuleItem.Content = Text("SaveModule");
        InsertModuleItem.Content = Text("InsertModule");
        UpdateModuleItem.Content = Text("UpdateModule");
        SetProductionLabels();
        SetRoutingLabels();
        SetResourceLabels();
        UndoButton.Content = Text("Undo");
        RedoButton.Content = Text("Redo");
        SetSettingsLabels();
        SetAboutLabels();
        SetUpdateLabels();
        ToolTipService.SetToolTip(OpenItem, $"{Text("Open")} (Ctrl+O)");
        ToolTipService.SetToolTip(SaveButton, $"{Text("Save")} (Ctrl+S)");
        ToolTipService.SetToolTip(UndoButton, $"{Text("Undo")} (Ctrl+Z)");
        ToolTipService.SetToolTip(RedoButton, $"{Text("Redo")} (Ctrl+Y)");
        LibraryHeading.Text = Text("Library");
        SetSourceLabels();
        SetPreviewLabels();
        SaveNativePresetButton.Content = Text("SaveNativePreset");
        BindNucleusButton.Content = Text("NucleusBind");
        RemovePresetButton.Content = Text("RemoveNativePreset");
        TracksHeading.Text = Text("Tracks");
        PropertiesHeading.Text = Text("Properties");
        SearchBox.PlaceholderText = Text("Search");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(SearchBox, Text("Search"));
        FavoritesBox.Content = Text("Favorites");
        RefreshButton.Content = Text("Refresh");
        AddButton.Content = Text("Add");
        RemoveButton.Content = Text("Remove");
        EmptyTracks.Text = Text("EmptyTracks");
        EmptyProperties.Text = Text("EmptyProperties");
        NameBox.Header = Text("Name");
        MidiBox.Header = Text("Midi");
        ColorBox.Header = Text("Color");
        PaletteLabel.Text = Text("Palette");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(ColorPickerButton, Text("Palette"));
        ColorModeBox.Header = Text("ColorMode");
        SetItems(ColorModeBox, Enum.GetNames<SettingMode>().Select(Text).ToArray());
        UnlockButton.Content = Text("Unlock");
        ApplyButton.Content = Text("Apply");
    }

    private void MenuItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        // Commands do not select an item, so the collapsed menu would keep its submenu open.
        if (!MainMenu.IsPaneOpen && args.InvokedItemContainer is NavigationViewItem { MenuItems.Count: 0 })
            foreach (var group in MainMenu.MenuItems.OfType<NavigationViewItem>())
                group.IsExpanded = false;

        // Groups only open their submenu. Everything else belongs to one of the pages.
        if (args.InvokedItemContainer is NavigationViewItem { MenuItems.Count: 0 } item)
            ShowPage(item);

        var routed = new RoutedEventArgs();
        switch (args.InvokedItemContainer?.Name)
        {
            case nameof(QuickPickItem): QuickPickClicked(sender, routed); break;
            case nameof(NewItem): NewClicked(sender, routed); break;
            case nameof(OpenItem): OpenClicked(sender, routed); break;
            case nameof(CheckExportItem): CheckExportClicked(sender, routed); break;
            case nameof(SaveModuleItem): SaveModuleClicked(sender, routed); break;
            case nameof(InsertModuleItem): InsertModuleClicked(sender, routed); break;
            case nameof(UpdateModuleItem): UpdateModuleClicked(sender, routed); break;
            case nameof(NewVariantItem): NewVariantClicked(sender, routed); break;
            case nameof(CheckpointItem): CheckpointClicked(sender, routed); break;
            case nameof(CompareVariantsItem): CompareVariantsClicked(sender, routed); break;
            case nameof(ShareTracksItem): ShareTracksClicked(sender, routed); break;
            case nameof(SelectionRoutingItem): SelectionRoutingClicked(sender, routed); break;
            case nameof(TrackRoutingItem): TrackRoutingClicked(sender, routed); break;
            case nameof(HallChannelsItem): HallChannelsClicked(sender, routed); break;
            case nameof(InsertsItem): InsertsClicked(sender, routed); break;
            case nameof(ExpressionMapItem): ExpressionMapClicked(sender, routed); break;
            case nameof(ResourceBudgetItem): ResourceBudgetClicked(sender, routed); break;
            case nameof(ResourcePreviewItem): ResourcePreviewClicked(sender, routed); break;
            case nameof(ResourceDeferItem): ResourceDeferClicked(sender, routed); break;
            case nameof(ResourceActivateItem): ResourceActivateClicked(sender, routed); break;
            case nameof(SettingsMenuItem): RenderSearchPaths(); break;
        }
    }

    private async void ShellLoaded(object sender, RoutedEventArgs args)
    {
        if (ready)
            return;
        ready = true;
        RenderTracks();
        Browse();
        _ = ScanLibrariesAsync(refresh: false);
        var firstStart = EditorViewModel.ChosenEdition is null;
        await AskForEditionAsync();
        await ShowWhatsNewAsync(firstStart);
    }

    private void SearchChanged(object sender, TextChangedEventArgs args)
    {
        // The event arrives late, after code that cleared the box has already searched again.
        if (ready && SearchBox.Text != browsedText)
            Browse();
    }
    private void FiltersChanged(object sender, RoutedEventArgs args) { if (ready) Browse(); }
    private async void RefreshClicked(object sender, RoutedEventArgs args)
    {
        Browse();
        if (ShowsAllInstruments)
            await ScanLibrariesAsync(refresh: true);
    }

    private async Task ScanLibrariesAsync(bool refresh)
    {
        RefreshButton.IsEnabled = false;
        try
        {
            await viewModel.ScanLibrariesAsync(refresh);
            if (ShowsAllInstruments)
                Browse();
            await ScanOpusLibrariesAsync(refresh);
        }
        catch (OperationCanceledException) { Status.Text = Text("SearchPathCanceled"); }
        finally { RefreshButton.IsEnabled = true; }
    }

    /// <summary>Finds the EastWest libraries on first use and on request. This can take a while on a slow drive.</summary>
    private async Task ScanOpusLibrariesAsync(bool refresh)
    {
        try
        {
            if (!refresh && !viewModel.NeedsOpusScan())
                return;
            Status.Text = Text("OpusScanning");
            await viewModel.ScanOpusAsync();
            if (ShowsAllInstruments)
                Browse();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or System.Text.Json.JsonException or InvalidDataException or Microsoft.Data.Sqlite.SqliteException)
        {
            // The other sources work without EastWest.
            Status.Text = refresh ? Format("CatalogError", ErrorText.Describe(error)) : "";
        }
    }

    private void Browse()
    {
        browsedText = SearchBox.Text;
        try
        {
            browsed = source switch
            {
                NativePresetSourceIndex => viewModel.BrowseNativePresets(SearchBox.Text),
                PluginAtlasSourceIndex => viewModel.BrowsePluginAtlas(SearchBox.Text).Select(AtlasDisplay).ToArray(),
                _ => BrowseAllInstruments($"{savedSearch} {SearchBox.Text}", FavoritesBox.IsChecked == true)
            };
            RenderVendors();
            ShowPatches();
            if (source != NativePresetSourceIndex)
                atlasInventoryRead = File.GetLastWriteTimeUtc(PluginAtlasInventory.DefaultPath);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or System.Text.Json.JsonException or InvalidDataException or Microsoft.Data.Sqlite.SqliteException)
        {
            Status.Text = Format("CatalogError", ErrorText.Describe(error));
        }
    }

    private void PatchSelected(object sender, SelectionChangedEventArgs args)
    {
        if (RemoveGroupsFromSelection(args))
            return;
        var count = Patches.SelectedItems.Count;
        AddButton.IsEnabled = count > 0;
        AddButton.Content = count > 1 ? Format("AddSelectedPatches", count) : Text("Add");
        PreviewButton.IsEnabled = count == 1 && Patches.SelectedItem is StoredPatch { Available: not false, NativePluginName: null } selected
            && !KontaktCatalog.IsPatch(selected.Reference) && !SpitfireCatalog.IsPatch(selected.Reference) && !PluginAtlasInventory.IsDiscovered(selected.Reference);
        UpdateReferenceButton();
    }
    private void AddClicked(object sender, RoutedEventArgs args) => AddSelectedPatch();
    private void PatchDoubleTapped(object sender, DoubleTappedRoutedEventArgs args)
    {
        if (args.OriginalSource is not FrameworkElement { DataContext: PatchGroup })
            AddSelectedPatch();
    }

    private void PatchKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if ((args.OriginalSource as ListViewItem)?.Content is PatchGroup group)
        {
            var toggle = args.Key is Windows.System.VirtualKey.Enter or Windows.System.VirtualKey.Space
                || args.Key == (group.Expanded ? Windows.System.VirtualKey.Left : Windows.System.VirtualKey.Right);
            if (toggle)
                ToggleGroup(group);
            args.Handled = toggle;
        }
        else if (args.Key == Windows.System.VirtualKey.Enter && Patches.SelectedItems.Count > 0)
        {
            AddSelectedPatch();
            args.Handled = true;
        }
        else if (args.Key == Windows.System.VirtualKey.Delete && SavedPresetsSelected)
        {
            RemoveNativePresets();
            args.Handled = true;
        }
    }

    private void AddSelectedPatch()
    {
        var selection = SelectedCatalogPatches();
        if (selection.Length > 0)
            AddTracks(selection);
    }

    private StoredPatch[] SelectedCatalogPatches()
    {
        var selected = Patches.SelectedItems.OfType<StoredPatch>().ToHashSet();
        return Patches.Items.OfType<StoredPatch>().Where(selected.Contains).ToArray();
    }

    private void AddTracks(IReadOnlyList<StoredPatch> patches)
    {
        try
        {
            var id = "";
            if (!TryChange(() => id = viewModel.AddCatalogTracks(patches)))
                return;
            RenderTracks(id);
            Tracks.ScrollIntoView(Tracks.SelectedItem);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or InvalidDataException or Microsoft.Data.Sqlite.SqliteException)
        {
            Status.Text = Format("CatalogError", ErrorText.Describe(error));
        }
    }

    private void PatchDragStarting(object sender, DragItemsStartingEventArgs args)
    {
        var references = args.Items.OfType<StoredPatch>().Select(patch => patch.Reference).ToArray();
        if (references.Length == 0)
        {
            args.Cancel = true;
            return;
        }
        args.Data.RequestedOperation = DataPackageOperation.Copy;
        args.Data.Properties["ComposerAtlasPatch"] = System.Text.Json.JsonSerializer.Serialize(references);
    }

    private void TrackDragOver(object sender, DragEventArgs args)
    {
        if (args.DataView.Properties.ContainsKey("ComposerAtlasPatch"))
            args.AcceptedOperation = DataPackageOperation.Copy;
    }

    private void TrackDrop(object sender, DragEventArgs args)
    {
        if (!args.DataView.Properties.TryGetValue("ComposerAtlasPatch", out var value) || value is not string data)
            return;
        HashSet<PatchReference>? selected;
        try { selected = System.Text.Json.JsonSerializer.Deserialize<HashSet<PatchReference>>(data); }
        catch (System.Text.Json.JsonException) { return; }
        var patches = Patches.Items.OfType<StoredPatch>().Where(patch => selected?.Contains(patch.Reference) == true).ToArray();
        if (patches.Length == 0)
            return;
        AddTracks(patches);
        args.Handled = true;
    }

    private InstrumentTrack? SelectedTrack => Tracks.SelectedItems.Count == 1 ? Tracks.SelectedItems[0] as InstrumentTrack : null;

    private void RenderTracks(string? selectionId = null)
    {
        var current = viewModel.Editor.Current;
        Tracks.ItemsSource = current.Tracks;
        if (selectionId is not null)
            Tracks.SelectedItem = current.Tracks.FirstOrDefault(track => track.Id == selectionId);
        EmptyTracks.Visibility = current.Tracks.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        var resources = ResourcePlanning.Assess(current, ReadAvailableMemory());
        RenderProductionHeader(current, resources.ActiveInstruments);
        RenderResourceSummary(resources);
        RenderEdition();
        UndoButton.IsEnabled = viewModel.Editor.CanUndo;
        RedoButton.IsEnabled = viewModel.Editor.CanRedo;
        ExportButton.IsEnabled = current.Tracks.Count != 0;
        CheckExportItem.IsEnabled = ExportButton.IsEnabled;
        RenderProperties();
    }

    private void TrackSelected(object sender, SelectionChangedEventArgs args) => RenderProperties();

    private void RenderProperties()
    {
        if (!ready)
            return;
        RemoveButton.IsEnabled = Tracks.SelectedItems.Count != 0;
        SelectionRoutingItem.IsEnabled = RemoveButton.IsEnabled;
        SaveModuleItem.IsEnabled = RemoveButton.IsEnabled
            && Tracks.SelectedItems.OfType<InstrumentTrack>().All(item =>
                item.NativeSource is null && OpusCatalog.IsPatch(item.Patch));
        var track = SelectedTrack;
        SaveNativePresetButton.Visibility = track?.NativeSource is null ? Visibility.Collapsed : Visibility.Visible;
        var selection = Tracks.SelectedItems.OfType<InstrumentTrack>();
        ResourceDeferItem.IsEnabled = selection.Any(item => !item.Deferred);
        ResourceActivateItem.IsEnabled = selection.Any(item => item.Deferred);
        TrackRoutingItem.IsEnabled = track is not null;
        ExpressionMapItem.IsEnabled = track is not null && !UsesDawProject;
        InsertsItem.IsEnabled = InsertChannels().Count != 0;
        UpdateModuleItem.IsEnabled = track?.ModuleOrigin is not null;
        Fields.Visibility = track is null ? Visibility.Collapsed : Visibility.Visible;
        ApplyButton.Visibility = Fields.Visibility;
        EmptyProperties.Visibility = track is null ? Visibility.Visible : Visibility.Collapsed;
        if (track is null)
            return;

        NameBox.Text = track.Name;
        MidiBox.Value = track.MidiChannel;
        ColorBox.Text = track.Color.Value;
        if (TryParseColor(track.Color.Value, out var color))
            ColorSwatch.Background = new SolidColorBrush(color);
        ColorModeBox.SelectedIndex = (int)track.Color.Mode;
        var locked = track.Color.Mode == SettingMode.Locked;
        ColorBox.IsEnabled = !locked;
        ColorPickerButton.IsEnabled = !locked;
        ColorModeBox.IsEnabled = !locked;
        UnlockButton.Visibility = locked ? Visibility.Visible : Visibility.Collapsed;
        PatchPath.Text = track.NativeSource is null ? track.Patch.RelativePath : "";
        PatchPath.Visibility = track.NativeSource is null ? Visibility.Visible : Visibility.Collapsed;
        InstrumentLabel.Text = track.NativeSource?.PluginName ?? (KontaktCatalog.IsPatch(track.Patch) ? $"Kontakt 8 · {viewModel.KontaktLibraryName(track.Patch.Library)}"
            : SpitfireCatalog.FindPlugin(track.Patch) is { } spitfire ? spitfire.Name
            : PluginAtlasInventory.IsDiscovered(track.Patch) ? track.Patch.RelativePath
            : track.Patch.Library == RetrologueCatalog.Library ? "Retrologue" : "Opus");
        RenderProductionFields(track);
        RenderTrackSummary(track);
    }

    private void RenderTrackSummary(InstrumentTrack track)
    {
        // Channel 1 is what Cubase uses without further input.
        MidiBox.Description = UsesDawProject && track.MidiChannel > 1
            ? new TextBlock { Text = Format("EditionNoMidiChannel", EditorViewModel.EditionName), TextWrapping = TextWrapping.Wrap } : null;
        LoadSummary.Text = Text(track.Deferred ? "ResourceTrackDeferred" : "ResourceTrackActive");
        RenderRoutingFields(track);
    }

    private void ApplyClicked(object sender, RoutedEventArgs args)
    {
        if (SelectedTrack is not { } track)
            return;
        var midi = MidiBox.Value;
        var color = ColorBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(NameBox.Text) || !double.IsFinite(midi) || midi != Math.Truncate(midi)
            || midi is < 1 or > 16 || !TryParseColor(color, out _)
            || ColorModeBox.SelectedIndex < 0)
        {
            Status.Text = Text("InvalidTrack");
            return;
        }
        var colorSetting = track.Color.Mode == SettingMode.Locked ? track.Color
            : new Setting<string>(color.ToUpperInvariant(), (SettingMode)ColorModeBox.SelectedIndex);
        if (!TryChange(() => viewModel.Editor.UpdateTrack(track.Id, NameBox.Text, (int)midi, colorSetting, ReadProductionFields(track))))
            return;
        Status.Text = "";
        RenderTracks(track.Id);
    }

    internal static bool TryParseColor(string hex, out Windows.UI.Color color)
    {
        if (hex.Length == 7 && hex[0] == '#'
            && uint.TryParse(hex.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var rgb))
        {
            color = Windows.UI.Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
            return true;
        }
        color = default;
        return false;
    }

    private void ColorFlyoutOpened(object sender, object args)
    {
        if (TryParseColor(ColorBox.Text, out var color))
        {
            syncingColor = true;
            TrackColorPicker.Color = color;
            syncingColor = false;
        }
    }

    private void PickerColorChanged(ColorPicker sender, ColorChangedEventArgs args)
    {
        if (!ready || syncingColor || SelectedTrack is not { Color.Mode: not SettingMode.Locked })
            return;
        var color = args.NewColor;
        ColorBox.Text = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        ColorSwatch.Background = new SolidColorBrush(color);
        if (ColorModeBox.SelectedIndex == (int)SettingMode.Inherited)
            ColorModeBox.SelectedIndex = (int)SettingMode.Individual;
    }

    private void ColorTextChanged(object sender, TextChangedEventArgs args)
    {
        // A typed color counts as a choice, like one from the palette.
        if (!ready || SelectedTrack is not { Color.Mode: not SettingMode.Locked } track || !TryParseColor(ColorBox.Text.Trim(), out var color)
            || ColorBox.Text.Trim().Equals(track.Color.Value, StringComparison.OrdinalIgnoreCase))
            return;
        ColorSwatch.Background = new SolidColorBrush(color);
        if (ColorModeBox.SelectedIndex == (int)SettingMode.Inherited)
            ColorModeBox.SelectedIndex = (int)SettingMode.Individual;
    }

    private void UnlockClicked(object sender, RoutedEventArgs args)
    {
        if (SelectedTrack is not { } track)
            return;
        viewModel.Editor.UnlockColor(track.Id);
        RenderTracks(track.Id);
    }

    private void RemoveClicked(object sender, RoutedEventArgs args) => RemoveSelected();
    private void RemoveShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        RemoveSelected();
        args.Handled = true;
    }

    private void RemoveSelected()
    {
        viewModel.Editor.RemoveTracks(Tracks.SelectedItems.OfType<InstrumentTrack>().Select(track => track.Id));
        RenderTracks();
    }

    private void UndoClicked(object sender, RoutedEventArgs args) => MoveHistory(undo: true);
    private void RedoClicked(object sender, RoutedEventArgs args) => MoveHistory(undo: false);
    private void UndoShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) => args.Handled = MoveHistory(undo: true);
    private void RedoShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) => args.Handled = MoveHistory(undo: false);

    private bool MoveHistory(bool undo)
    {
        ShowPage(EditorItem);
        var id = SelectedTrack?.Id;
        var changed = undo ? viewModel.Editor.Undo() : viewModel.Editor.Redo();
        if (changed)
        {
            RenderTracks(id);
            Status.Text = Text(undo ? "UndoStatus" : "RedoStatus");
        }
        return changed;
    }

    private async void NewClicked(object sender, RoutedEventArgs args) => await WithFileOperation(async () =>
    {
        if (viewModel.IsDirty && !await ConfirmDiscardAsync())
            return;
        viewModel.New(Text("Untitled"));
        Status.Text = "";
        RenderTracks();
    });

    private async void OpenClicked(object sender, RoutedEventArgs args) => await OpenDocumentAsync();
    private async void SaveClicked(object sender, RoutedEventArgs args) => await SaveDocumentAsync();
    private async void ImportClicked(object sender, RoutedEventArgs args) => await WithFileOperation(async () =>
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".xml");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        var file = await picker.PickSingleFileAsync();
        if (file is null)
            return;

        var result = await viewModel.ImportCubaseAsync(file.Path);
        RenderTracks(result.Template.Tracks[0].Id);
        Status.Text = result.SkippedTracks.Count == 0
            ? Format("CubaseImported", result.Template.Tracks.Count)
            : Format("CubaseImportedPartial", result.Template.Tracks.Count, string.Join(", ", result.SkippedTracks));
        if (result.UnreadInserts.Count != 0)
            Status.Text += " " + Format("InsertsUnread", string.Join(", ", result.UnreadInserts));
    });
    private async void ExportClicked(object sender, RoutedEventArgs args) => await WithFileOperation(async () =>
    {
        var target = EditorViewModel.ExportTarget;
        var snapshot = await ResourceExportSnapshotAsync(viewModel.Editor.Current);
        if (snapshot is not null)
            snapshot = await LoadMissingPluginsAsync(snapshot);
        if (snapshot is null)
            return;
        var review = await viewModel.ReviewCubaseExportAsync(snapshot, target);
        if (review.Issues.Any(issue => issue.NeedsConfirmation) && !await ConfirmExportReviewAsync(review))
            return;
        var dawProject = target != CubaseExportTarget.Pro;
        var package = !dawProject && CubaseSetupPackage.IsNeeded(review.ReadyTemplate);
        var picker = new FileSavePicker { SuggestedFileName = snapshot.Name };
        picker.FileTypeChoices.Add(Text(dawProject ? "DawProjectFile" : package ? "RoutingPackage" : "CubaseArchive"),
            [dawProject ? ".dawproject" : package ? ".zip" : ".xml"]);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        var file = await picker.PickSaveFileAsync();
        if (file is null)
            return;
        await viewModel.ExportCubaseAsync(review.ReadyTemplate, file.Path, target, package,
            AppLanguage.IsGerman);
        Status.Text = Text(dawProject ? "DawProjectExported" : package ? "RoutingPackageSaved" : "CubaseExported");
        if (review.HasBlockedTracks)
            Status.Text += " " + Format("ExportReviewSkipped", review.RequestedTracks - review.ReadyTemplate.Tracks.Count);
    });

    private async void OpenShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        ShowPage(EditorItem);
        await OpenDocumentAsync();
    }

    private async void SaveShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await SaveDocumentAsync();
    }

    private async Task OpenDocumentAsync() => await WithFileOperation(async () =>
    {
        if (viewModel.IsDirty && !await ConfirmDiscardAsync())
            return;
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".ctemplate");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        var file = await picker.PickSingleFileAsync();
        if (file is null)
            return;
        await viewModel.OpenAsync(file.Path);
        Status.Text = "";
        RenderTracks();
    });

    private async Task SaveDocumentAsync() => await WithFileOperation(async () =>
    {
        var path = viewModel.FilePath;
        if (path is null)
        {
            var picker = new FileSavePicker { SuggestedFileName = viewModel.Editor.Current.Name };
            picker.FileTypeChoices.Add(Text("TemplateType"), [".ctemplate"]);
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
            path = (await picker.PickSaveFileAsync())?.Path;
            if (path is null)
                return;
        }
        await viewModel.SaveAsync(path);
        Status.Text = Text("Saved");
        RenderTracks(SelectedTrack?.Id);
    });

    private async Task WithFileOperation(Func<Task> action)
    {
        if (fileOperation)
            return;
        fileOperation = true;
        try { await action(); }
        catch (CubaseLimitException error) { await ShowLimitDialogAsync(error); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException
            or System.Text.Json.JsonException or ArgumentException or System.Runtime.InteropServices.COMException
            or InvalidDataException or InvalidOperationException or Microsoft.Data.Sqlite.SqliteException or System.Xml.XmlException)
        {
            Status.Text = Format("FileError", ErrorText.Describe(error));
        }
        finally { fileOperation = false; }
    }

    private async Task<bool> ConfirmDiscardAsync()
    {
        var dialog = new ContentDialog
        {
            XamlRoot = Shell.XamlRoot,
            RequestedTheme = Shell.RequestedTheme,
            Title = Text("DiscardTitle"),
            Content = Text("DiscardBody"),
            PrimaryButtonText = Text("Discard"),
            CloseButtonText = Text("Cancel"),
            DefaultButton = ContentDialogButton.Close
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private async void WindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (allowClose || !viewModel.IsDirty && !fileOperation)
            return;
        args.Cancel = true;
        if (fileOperation)
            return;
        await WithFileOperation(async () =>
        {
            if (await ConfirmDiscardAsync())
            {
                allowClose = true;
                Close();
            }
        });
    }
}
