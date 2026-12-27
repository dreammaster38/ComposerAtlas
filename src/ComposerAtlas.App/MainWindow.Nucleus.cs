// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.ComponentModel;
using System.Text.Json;
using ComposerAtlas.Core;
using ComposerAtlas.Core.Export;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;

namespace ComposerAtlas.App;

public sealed partial class MainWindow
{
    private const int NucleusSourceIndex = 3;
    private const int AllInstrumentsSourceIndex = 4;
    private const int PluginAtlasSourceIndex = 5;
    private readonly Dictionary<int, Task<ScannedInstrument>> catalogScans = [];
    private int scanRequest;
    private DateTime atlasInventoryRead;

    private StoredPatch[] BrowseAllInstruments(string query, bool refresh)
    {
        StoredPatch[] opus;
        try { opus = viewModel.Browse("", favoritesOnly: false, refresh); }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException) { opus = []; }
        var terms = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return opus.Select(patch => patch with { CatalogDetail = $"Opus · {patch.Reference.RelativePath}" })
            .Concat(viewModel.BrowseNucleus("", refresh).Select(NucleusDisplay))
            .Concat(RetrologueCatalog.Search("").Select(patch => patch with { CatalogDetail = $"Steinberg · {patch.Description}" }))
            .Concat(viewModel.BrowseNativePresets(""))
            .Concat(BrowseAtlasForAll())
            .Where(patch => terms.All(term => patch.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || patch.Description.Contains(term, StringComparison.OrdinalIgnoreCase)))
            .ToArray();
    }

    private StoredPatch[] BrowseAtlasForAll()
    {
        try { return viewModel.BrowsePluginAtlas("").Select(AtlasDisplay).ToArray(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or InvalidDataException) { return []; }
    }

    private static StoredPatch NucleusDisplay(StoredPatch patch) => patch with
    {
        CatalogDetail = $"Nucleus · {patch.Reference.RelativePath} · {Text(patch.HasBoundState ? "NucleusStateReady" : "NucleusKontaktSetup")}"
    };

    private static StoredPatch AtlasDisplay(StoredPatch patch) => patch with
    {
        CatalogDetail = $"{patch.Description} · {Text(patch.HasBoundState ? "NucleusStateReady" : "AtlasCubaseSetup")}"
    };

    private void UpdateReferenceButton()
    {
        BindNucleusButton.Visibility = CatalogSource.SelectedIndex is NucleusSourceIndex or PluginAtlasSourceIndex or AllInstrumentsSourceIndex
            ? Visibility.Visible : Visibility.Collapsed;
        BindNucleusButton.IsEnabled = BindNucleusButton.Visibility == Visibility.Visible
            && Patches.SelectedItems.Count > 0
            && Patches.SelectedItems.OfType<StoredPatch>().All(patch => OpusCatalogStore.ExpectedClass(patch.Reference) is not null);
    }

    private async Task ScanCatalogSourceAsync(bool refresh)
    {
        var source = CatalogSource.SelectedIndex;
        var request = ++scanRequest;
        CatalogScanStatus.Visibility = source is 0 or NucleusSourceIndex ? Visibility.Visible : Visibility.Collapsed;
        if (CatalogScanStatus.Visibility == Visibility.Collapsed)
            return;

        CatalogScanStatus.Text = Text("PluginAtlasScanning");
        try
        {
            if (refresh || !catalogScans.TryGetValue(source, out var scan))
            {
                var (module, id) = source == NucleusSourceIndex
                    ? (NucleusCatalog.KontaktModule, NucleusCatalog.KontaktClassId)
                    : (Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles), "VST3", "Opus.vst3"),
                        OpusCatalog.OpusClassId);
                scan = catalogScans[source] = PluginAtlasScanner.ScanAsync(module, id);
            }
            var instrument = await scan;
            if (scanRequest == request)
                CatalogScanStatus.Text = Format("PluginAtlasDetected", instrument.Name, instrument.Version ?? "");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException
            or InvalidDataException or Win32Exception or JsonException)
        {
            if (scanRequest == request)
                CatalogScanStatus.Text = Text("PluginAtlasLocal");
        }
    }

    private async void BindNucleusClicked(object sender, RoutedEventArgs args) => await WithFileOperation(async () =>
    {
        var selected = SelectedCatalogPatches();
        if (selected.Length == 0 || selected.Any(patch => OpusCatalogStore.ExpectedClass(patch.Reference) is null))
            return;
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".xml");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        var file = await picker.PickSingleFileAsync();
        if (file is null)
            return;
        var archive = await Task.Run(() => CubaseArchiveImporter.Import(file.Path, preferNativeStates: true));
        var assignments = new List<(CatalogPatch Patch, InstrumentTrack Source)>();
        foreach (var patch in selected)
        {
            var classId = OpusCatalogStore.ExpectedClass(patch.Reference)!;
            var compatible = archive.Template.Tracks.Where(track => string.Equals(track.NativeSource?.ClassId, classId,
                StringComparison.OrdinalIgnoreCase)).ToArray();
            var oneSelectionForClass = selected.Count(item =>
                string.Equals(OpusCatalogStore.ExpectedClass(item.Reference), classId, StringComparison.OrdinalIgnoreCase)) == 1;
            var matches = oneSelectionForClass && compatible.Length == 1 ? compatible
                : compatible.Where(track => string.Equals(track.Name, patch.Name, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (matches.Length != 1 || assignments.Any(item => item.Source.Id == matches[0].Id))
            {
                Status.Text = Format("NucleusMatchFailed", patch.Name);
                return;
            }
            assignments.Add((new(patch.Name, patch.Reference), matches[0]));
        }
        var summary = new StackPanel { Spacing = 6 };
        summary.Children.Add(ComparisonText(Text("NucleusBindConfirm")));
        foreach (var (patch, track) in assignments)
            summary.Children.Add(ComparisonText($"{patch.Name} ← {track.Name}"));
        var dialog = ProductionDialog(Text("NucleusBind"), new ScrollViewer { Content = summary, MaxHeight = 340 }, Text("Apply"));
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            return;
        viewModel.BindCatalogPresets(assignments);
        Browse();
        Status.Text = Format("NucleusBound", assignments.Count);
    });
}
