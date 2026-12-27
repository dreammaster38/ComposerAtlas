// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using ComposerAtlas.Core;
using ComposerAtlas.Core.Export;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;

namespace ComposerAtlas.App;

public sealed partial class MainWindow
{
    private void SetRoutingLabels()
    {
        RoutingItem.Content = Text("RoutingMenu");
        SelectionRoutingItem.Content = Text("RoutingSelection");
        TrackRoutingItem.Content = Text("RoutingTrack");
        HallChannelsItem.Content = Text("RoutingHalls");
        ExpressionMapItem.Content = Text("RoutingMap");
        InsertsItem.Content = Text("Inserts");
    }

    private void RenderRoutingFields(InstrumentTrack track)
    {
        var destination = TrackRouting.GroupName(track) ?? "Stereo Out";
        RoutingSummary.Text = track.Send is { } send
            ? Format("RoutingSummary", destination, HallName(send.TargetId), send.Level.Value)
            : Format("RoutingOutputSummary", destination);
        InsertSummary.Text = Format("InsertsSummary", track.Inserts is { Value.Effects.Count: > 0 } inserts
            ? inserts.Value.ToString() : Text("InsertsNone"));
        var mapName = track.Articulations?.Map?.Name ?? Text("RoutingMapNone");
        MapSummary.Text = Format("RoutingMapSummary", mapName);
        if (UsesDawProject && track.Articulations?.Map is not null)
            MapSummary.Text += "\n" + Format("EditionNoExpressionMaps", EditorViewModel.EditionName);
        else if (track.Articulations?.Missing() is { Count: > 0 } missing)
            MapSummary.Text += "\n" + Format("RoutingMissing", string.Join(", ", missing));
    }

    private async void SelectionRoutingClicked(object sender, RoutedEventArgs args) => await WithFileOperation(async () =>
    {
        var selected = Tracks.SelectedItems.OfType<InstrumentTrack>().ToArray();
        if (selected.Length == 0)
            return;
        var ids = selected.Select(track => track.Id).ToArray();
        var groupBox = GroupBox([Text("RoutingByFamily"), .. KnownGroups()], Text("RoutingByFamily"));
        var hallBox = HallBox(new HallChoice.PerGroup());
        var level = HallLevelBox(TrackRouting.DefaultHallLevel);
        hallBox.SelectionChanged += (_, _) => level.IsEnabled = ReadHall(hallBox) is not HallChoice.None;
        var fields = new StackPanel { Spacing = 10, Children = { ComparisonText(Text("RoutingSelectionHelp")), groupBox, hallBox, level } };
        var dialog = ProductionDialog(Text("RoutingSelection"), Scrollable(fields), Text("Apply"));
        string? group = null;
        CheckBeforeClosing(dialog, () =>
        {
            group = ReadGroup(groupBox, Text("RoutingByFamily"));
            ReadHallLevel(level);
        });
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            return;
        var unknown = viewModel.Editor.ApplyRouting(ids, group, ReadHall(hallBox), ReadHallLevel(level));
        RenderTracks(ids[0]);
        Status.Text = unknown.Count == 0 ? Text("RoutingApplied")
            : Format("RoutingUnknownFamily", string.Join(", ", unknown.Select(track => track.Name)));
    });

    private async void TrackRoutingClicked(object sender, RoutedEventArgs args) => await WithFileOperation(async () =>
    {
        if (SelectedTrack is not { } track)
            return;
        var groupLocked = track.Group?.Mode == SettingMode.Locked;
        var sendLocked = track.Send?.Level.Mode == SettingMode.Locked;
        var groupBox = GroupBox(["Stereo Out", .. KnownGroups()], TrackRouting.GroupName(track) ?? "Stereo Out");
        var groupMode = RoutingModeBox("RoutingGroupMode", track.Group?.Mode ?? SettingMode.Individual);
        var hallBox = HallBox(track.Send is { } send ? new HallChoice.Existing(send.TargetId) : new HallChoice.None());
        var level = HallLevelBox(track.Send?.Level.Value ?? TrackRouting.DefaultHallLevel);
        var hallMode = RoutingModeBox("RoutingHallMode", track.Send?.Level.Mode ?? SettingMode.Individual);
        groupBox.IsEnabled = groupMode.IsEnabled = !groupLocked;
        hallBox.IsEnabled = !sendLocked;
        void Refresh() => level.IsEnabled = hallMode.IsEnabled = !sendLocked && ReadHall(hallBox) is not HallChoice.None;
        hallBox.SelectionChanged += (_, _) => Refresh();
        Refresh();
        var fields = new StackPanel { Spacing = 8, Children = { groupBox, groupMode, hallBox, level, hallMode } };
        var dialog = ProductionDialog(Text("RoutingTrack"), Scrollable(fields), Text("Apply"));
        if (groupLocked || sendLocked)
            OfferUnlock(dialog);
        string? group = null;
        CheckBeforeClosing(dialog, () =>
        {
            group = ReadGroup(groupBox, "Stereo Out");
            ReadHallLevel(level);
            if (group is null && ReadHall(hallBox) is HallChoice.PerGroup)
                throw new InvalidDataException(Text("RoutingHallNeedsGroup"));
        });
        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Secondary)
            viewModel.Editor.UnlockRouting(track.Id);
        else if (result == ContentDialogResult.Primary)
            viewModel.Editor.SetTrackRouting(track.Id, new(group ?? "", (SettingMode)groupMode.SelectedIndex),
                ReadHall(hallBox), new(ReadHallLevel(level), (SettingMode)hallMode.SelectedIndex));
        else
            return;
        RenderTracks(track.Id);
        Status.Text = Text("RoutingApplied");
    });

    private async void HallChannelsClicked(object sender, RoutedEventArgs args) => await WithFileOperation(async () =>
    {
        var rows = new StackPanel { Spacing = 10 };
        var entries = new List<(HallChannel Hall, TextBox Name, ComboBox Program)>();
        var add = new Button { Content = Text("RoutingHallAdd") };
        var maximum = CubaseLimits.For(EditorViewModel.ExportTarget).Halls;
        void LimitHalls() => add.IsEnabled = !(entries.Count >= maximum);
        void Add(HallChannel hall, bool focus)
        {
            var name = new TextBox { Header = Text("RoutingHallName"), Text = hall.Name, MaxLength = TrackRouting.MaxNameLength };
            var program = new ComboBox { Header = Text("RoutingHallProgram"), ItemsSource = CubaseHallPrograms.Names,
                SelectedItem = hall.Program, HorizontalAlignment = HorizontalAlignment.Stretch };
            // Without REVerence there is no program to choose. The template keeps it for Cubase Pro.
            var row = new StackPanel { Spacing = 6, Children = { UsesDawProject ? name : TwoColumns(name, program) } };
            var entry = (hall, name, program);
            entries.Add(entry);
            if (viewModel.Editor.IsHallUsed(hall.Id))
                row.Children.Add(ComparisonText(Text("RoutingHallUsed")));
            else
            {
                var remove = new Button { Content = Text("RoutingHallRemove") };
                remove.Click += (_, _) => { entries.Remove(entry); rows.Children.Remove(row); LimitHalls(); };
                row.Children.Add(remove);
            }
            if (focus)
                name.Loaded += (_, _) => { name.Focus(FocusState.Programmatic); name.SelectAll(); };
            rows.Children.Add(row);
            LimitHalls();
        }
        foreach (var hall in TrackRouting.Halls(viewModel.Editor.Current))
            Add(hall, focus: false);
        add.Click += (_, _) =>
        {
            var number = 1;
            while (entries.Any(entry => entry.Name.Text.Trim().Equals($"CA Hall {number}", StringComparison.OrdinalIgnoreCase)))
                number++;
            Add(new(Guid.NewGuid().ToString("N"), $"CA Hall {number}", CubaseHallPrograms.Default), focus: true);
        };
        var help = UsesDawProject ? Format("RoutingHallsHelpDawProject", EditorViewModel.EditionName) : Text("RoutingHallsHelp");
        if (maximum is { } most)
            help += " " + Format("EditionHallLimit", EditorViewModel.EditionName, most);
        var fields = new StackPanel { Spacing = 12, Children = { ComparisonText(help), rows, add } };
        var dialog = ProductionDialog(Text("RoutingHalls"), Scrollable(fields), Text("Apply"));
        HallChannel[] halls = [];
        CheckBeforeClosing(dialog, () =>
        {
            halls = entries.Select(entry => entry.Hall with
                { Name = entry.Name.Text.Trim(), Program = (string)entry.Program.SelectedItem }).ToArray();
            if (halls.Any(hall => hall.Name.Length == 0)
                || halls.DistinctBy(hall => hall.Name, StringComparer.OrdinalIgnoreCase).Count() != halls.Length)
                throw new InvalidDataException(Text("RoutingHallNames"));
        });
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            return;
        viewModel.Editor.SetHalls(halls);
        RenderTracks(SelectedTrack?.Id);
        Status.Text = Text("RoutingHallsApplied");
    });

    private async void ExpressionMapClicked(object sender, RoutedEventArgs args) => await WithFileOperation(async () =>
    {
        if (SelectedTrack is not { } track)
            return;
        var map = track.Articulations?.Map;
        var available = map?.ArticulationNames() ?? [];
        var requirements = new TextBox { Header = Text("RoutingRequirements"), Text = track.Articulations?.Requirements ?? "",
            AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 75, MaxHeight = 150 };
        var info = new TextBlock { TextWrapping = TextWrapping.Wrap };
        var choose = new Button { Content = Text("RoutingChooseMap") };
        var clear = new Button { Content = Text("RoutingClearMap") };
        void Refresh()
        {
            var current = new TrackArticulations(map, requirements.Text);
            var missing = current.MissingFrom(available);
            info.Text = Format("RoutingMapSummary", map?.Name ?? Text("RoutingMapNone"));
            if (missing.Count > 0)
                info.Text += "\n" + Format("RoutingMissing", string.Join(", ", missing));
        }
        choose.Click += async (_, _) =>
        {
            choose.IsEnabled = false;
            try
            {
                var picker = new FileOpenPicker();
                picker.FileTypeFilter.Add(".expressionmap");
                WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
                if (await picker.PickSingleFileAsync() is { } file)
                {
                    map = ExpressionMap.Read(file.Path);
                    available = map.ArticulationNames();
                    Refresh();
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException
                or System.Xml.XmlException or System.Runtime.InteropServices.COMException)
            {
                info.Text = Format("FileError", ErrorText.Describe(error));
            }
            finally { choose.IsEnabled = true; }
        };
        clear.Click += (_, _) => { map = null; available = []; Refresh(); };
        requirements.TextChanged += (_, _) => Refresh();
        Refresh();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { choose, clear } };
        var fields = new StackPanel { Spacing = 10, Children = { buttons, requirements, info } };
        if (await ProductionDialog(Text("RoutingMap"), fields, Text("Apply")).ShowAsync() != ContentDialogResult.Primary)
            return;
        viewModel.Editor.SetArticulations(track.Id, map is null && string.IsNullOrWhiteSpace(requirements.Text)
            ? null : new TrackArticulations(map, requirements.Text.Trim()));
        RenderTracks(track.Id);
        Status.Text = Text("RoutingApplied");
    });

    private string HallName(string id) =>
        TrackRouting.Halls(viewModel.Editor.Current).FirstOrDefault(hall => hall.Id == id)?.Name ?? id;

    private IEnumerable<string> KnownGroups() => Enum.GetValues<InstrumentFamily>().Select(InstrumentFamilies.GroupName)
        .Concat(viewModel.Editor.Current.Tracks.Select(TrackRouting.GroupName).OfType<string>()).Distinct(StringComparer.Ordinal);

    private static ComboBox GroupBox(string[] names, string selected) => new()
    {
        Header = Text("RoutingGroup"), IsEditable = true, ItemsSource = names, SelectedItem = selected, Text = selected,
        HorizontalAlignment = HorizontalAlignment.Stretch
    };

    /// <summary>Returns null when the first entry, which is not a group, is chosen.</summary>
    private static string? ReadGroup(ComboBox box, string first)
    {
        var name = box.Text.Trim();
        if (name.Length is 0 or > TrackRouting.MaxNameLength || name.Any(char.IsControl))
            throw new InvalidDataException(Format("RoutingInvalidGroup", TrackRouting.MaxNameLength));
        return name.Equals(first, StringComparison.CurrentCultureIgnoreCase) ? null : name;
    }

    private ComboBox HallBox(HallChoice selected)
    {
        var choices = new List<HallOption>
        {
            new(Text("RoutingHallNone"), new HallChoice.None()),
            new(Text("RoutingHallPerGroup"), new HallChoice.PerGroup())
        };
        choices.AddRange(TrackRouting.Halls(viewModel.Editor.Current).Select(hall => new HallOption(hall.Name, new HallChoice.Existing(hall.Id))));
        // A send to a target outside the hall list must stay visible.
        if (choices.All(option => option.Choice != selected) && selected is HallChoice.Existing { HallId: var id })
            choices.Add(new(id, selected));
        return new()
        {
            Header = Text("RoutingHall"), ItemsSource = choices, DisplayMemberPath = nameof(HallOption.Label),
            SelectedIndex = choices.FindIndex(option => option.Choice == selected), HorizontalAlignment = HorizontalAlignment.Stretch
        };
    }

    private static HallChoice ReadHall(ComboBox box) => ((HallOption)box.SelectedItem).Choice;

    private static ScrollViewer Scrollable(StackPanel fields)
    {
        fields.Padding = new Thickness(0, 0, 16, 0);
        return new() { Content = fields };
    }

    private void OfferUnlock(ContentDialog dialog)
    {
        dialog.SecondaryButtonText = Text("UnlockSettings");
        // The default width cuts off the German labels of three buttons.
        dialog.Resources["ContentDialogMinWidth"] = dialog.Resources["ContentDialogMaxWidth"] = 620d;
    }

    /// <summary>Keeps the dialog open and shows the reason while its input is invalid.</summary>
    private static void CheckBeforeClosing(ContentDialog dialog, Action check)
    {
        var message = new InfoBar { Severity = InfoBarSeverity.Error, IsClosable = false, Margin = new Thickness(0, 12, 0, 0) };
        // The message stays below the scrolling fields, so it is visible at any scroll position.
        var content = new Grid { MaxHeight = 440, RowDefinitions = { new(), new() { Height = GridLength.Auto } } };
        var fields = (FrameworkElement)dialog.Content;
        dialog.Content = content;
        content.Children.Add(fields);
        content.Children.Add(message);
        Grid.SetRow(message, 1);
        dialog.PrimaryButtonClick += (_, args) =>
        {
            try { check(); }
            catch (InvalidDataException error)
            {
                args.Cancel = true;
                message.Message = ErrorText.Describe(error);
                message.IsOpen = true;
            }
        };
    }

    private sealed record HallOption(string Label, HallChoice Choice)
    {
        public override string ToString() => Label;
    }

    private static NumberBox HallLevelBox(decimal value) => new()
    {
        Header = Text("RoutingHallLevel"), Minimum = 0, Maximum = 100, Value = (double)(100 * value),
        SmallChange = 1, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline
    };

    private static decimal ReadHallLevel(NumberBox box) => double.IsFinite(box.Value) && box.Value is >= 0 and <= 100
        ? (decimal)box.Value / 100 : throw new InvalidDataException(Text("RoutingInvalidLevel"));

    private static ComboBox RoutingModeBox(string heading, SettingMode mode) => new()
    {
        Header = Text(heading), ItemsSource = Enum.GetNames<SettingMode>().Select(Text).ToArray(), SelectedIndex = (int)mode
    };
}
