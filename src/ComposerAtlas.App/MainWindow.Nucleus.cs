// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Text.Json;
using ComposerAtlas.Core;
using ComposerAtlas.Core.Export;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;

namespace ComposerAtlas.App;

public sealed partial class MainWindow
{
    private DateTime atlasInventoryRead;

    private StoredPatch[] BrowseAllInstruments(string query, bool favoritesOnly, bool refresh)
    {
        var vendors = viewModel.PluginVendors();
        var terms = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return viewModel.Browse("", favoritesOnly: false)
            .Select(patch => patch with { CatalogDetail = $"Opus · {patch.LibraryName} · {patch.Reference.RelativePath}" })
            .Concat(viewModel.BrowseNucleus("", refresh).Select(NucleusDisplay))
            .Concat(RetrologueCatalog.Search("").Select(patch => patch with { CatalogDetail = $"Steinberg · {patch.Description}" }))
            .Concat(viewModel.BrowseNativePresets(""))
            .Concat(BrowseAtlasForAll())
            .Where(patch => (!favoritesOnly || patch.Favorite) && InstrumentPicker.Matches(patch, terms, vendors))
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
        var presets = SavedPresetsSelected;
        RemovePresetButton.Visibility = presets ? Visibility.Visible : Visibility.Collapsed;
        BindNucleusButton.Visibility = source != NativePresetSourceIndex && !presets
            ? Visibility.Visible : Visibility.Collapsed;
        BindNucleusButton.IsEnabled = BindNucleusButton.Visibility == Visibility.Visible
            && Patches.SelectedItems.Count > 0
            && Patches.SelectedItems.OfType<StoredPatch>().All(patch => OpusCatalogStore.ExpectedClass(patch.Reference) is not null);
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
