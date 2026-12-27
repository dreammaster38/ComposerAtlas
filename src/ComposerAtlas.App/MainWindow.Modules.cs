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
using Windows.Storage.Pickers;

namespace ComposerAtlas.App;

public sealed partial class MainWindow
{
    private async void SaveModuleClicked(object sender, RoutedEventArgs args) => await WithFileOperation(async () =>
    {
        var selection = Tracks.SelectedItems.OfType<InstrumentTrack>().ToArray();
        if (selection.Length == 0)
            return;

        var picker = new FileSavePicker { SuggestedFileName = selection.Length == 1 ? selection[0].Name : viewModel.Editor.Current.Name };
        picker.FileTypeChoices.Add(Text("ModuleFile"), [".cmodule"]);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        if (await picker.PickSaveFileAsync() is not { } file)
            return;

        var previous = new FileInfo(file.Path) is { Exists: true, Length: > 0 }
            ? await TemplateModuleFile.LoadAsync(file.Path) : null;
        var module = viewModel.Editor.CaptureModule(Path.GetFileNameWithoutExtension(file.Path),
            selection.Select(track => track.Id), previous);
        await TemplateModuleFile.SaveAsync(file.Path, module);
        Status.Text = Format("ModuleSaved", module.Name, module.Version);
    });

    private async void InsertModuleClicked(object sender, RoutedEventArgs args) => await WithFileOperation(async () =>
    {
        if (await PickModuleAsync() is not { } module)
            return;
        RenderTracks(viewModel.Editor.InsertModule(module));
        Tracks.ScrollIntoView(Tracks.SelectedItem);
        Status.Text = Format("ModuleInserted", module.Name, module.Tracks.Count);
    });

    private async void UpdateModuleClicked(object sender, RoutedEventArgs args) => await WithFileOperation(async () =>
    {
        if (SelectedTrack is not { ModuleOrigin: not null } track || await PickModuleAsync() is not { } module)
            return;
        var update = viewModel.Editor.PreviewModuleUpdate(track.Id, module);
        var selections = new List<(ModuleChange Change, CheckBox Option)>();
        var rows = new StackPanel { Spacing = 8 };
        rows.Children.Add(new TextBlock { Text = Text("ModulePreviewHelp"), TextWrapping = TextWrapping.Wrap });
        if (update.Changes.Count == 0)
            rows.Children.Add(new TextBlock { Text = Text("ModuleNoChanges") });

        foreach (var change in update.Changes)
        {
            var description = change.Field == ModuleField.NewTrack
                ? Format("ModuleAddTrack", change.TrackName)
                : Format("ModuleChangeDetail", change.TrackName, Text($"ModuleField{change.Field}"),
                    FormatModuleValue(change.CurrentValue), FormatModuleValue(change.ProposedValue));
            var option = new CheckBox
            {
                Content = new TextBlock { Text = description, TextWrapping = TextWrapping.Wrap },
                IsChecked = change.Mode is ModuleChangeMode.Inherited or ModuleChangeMode.Addition,
                IsEnabled = change.Mode is ModuleChangeMode.Individual or ModuleChangeMode.Addition
            };
            if (change.Mode == ModuleChangeMode.Locked)
                option.Content = new TextBlock { Text = Format("ModuleLocked", description), TextWrapping = TextWrapping.Wrap };
            selections.Add((change, option));
            rows.Children.Add(option);
        }

        var dialog = new ContentDialog
        {
            XamlRoot = Shell.XamlRoot,
            RequestedTheme = Shell.RequestedTheme,
            Title = Format("ModulePreviewTitle", module.Name, module.Version),
            Content = new ScrollViewer { Content = rows, MaxHeight = 440 },
            PrimaryButtonText = Text("ModuleApply"),
            CloseButtonText = Text("Cancel"),
            DefaultButton = ContentDialogButton.Close
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            return;

        viewModel.Editor.ApplyModuleUpdate(update, selections.Where(row => row.Option.IsChecked == true).Select(row => row.Change));
        RenderTracks(track.Id);
        Status.Text = Format("ModuleUpdated", module.Name, module.Version);
    });

    private async Task<TemplateModule?> PickModuleAsync()
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".cmodule");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        var file = await picker.PickSingleFileAsync();
        return file is null ? null : await TemplateModuleFile.LoadAsync(file.Path);
    }

    private static string FormatModuleValue(object? value) => value switch
    {
        Setting<string> { Value: "" } output => Format("ModuleSetting", "Stereo Out", Text(output.Mode.ToString())),
        Setting<string> color => Format("ModuleSetting", color.Value, Text(color.Mode.ToString())),
        Setting<InsertChain> inserts => Format("ModuleSetting", inserts.Value.Effects.Count == 0 ? Text("InsertsNone") : inserts.Value,
            Text(inserts.Mode.ToString())),
        Setting<bool> flag => Format("ModuleSetting", Text(flag.Value ? "RoutingYes" : "RoutingNo"), Text(flag.Mode.ToString())),
        TrackArticulations articulations => Format("RoutingMapComparison", articulations.Map?.Name ?? Text("RoutingMapNone"),
            articulations.Requirements.ReplaceLineEndings(", ")),
        ProductionRole role => Text($"ProductionRole{role}"),
        TrackSend send => Format("ModuleSendValue", send.TargetId, send.Level.Value, Text(send.Level.Mode.ToString())),
        PatchReference patch => patch.RelativePath,
        null => Text("ModuleNone"),
        _ => value.ToString()!
    };
}
