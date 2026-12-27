// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Collections.ObjectModel;
using ComposerAtlas.Core;
using ComposerAtlas.Core.Export;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace ComposerAtlas.App;

public sealed partial class MainWindow
{
    private enum InsertChannelKind { Track, Group, Hall }

    private sealed record InsertChannel(InsertChannelKind Kind, string Id, string Label, InsertChain Inserts, SettingMode Mode)
    {
        public override string ToString() => Label;
    }

    /// <summary>A row of the effect list. Read by screen readers as well.</summary>
    private sealed record EffectChoice(PluginAtlasInstrument Plugin)
    {
        public override string ToString() => $"{Plugin.Name} · {Plugin.Vendor}";
    }

    private List<InsertChannel> InsertChannels()
    {
        var current = viewModel.Editor.Current;
        var channels = new List<InsertChannel>();
        if (SelectedTrack is { } track)
            channels.Add(new(InsertChannelKind.Track, track.Id, Format("InsertsTrack", track.Name), track.Inserts?.Value ?? InsertChain.Empty,
                track.Inserts?.Mode ?? SettingMode.Individual));
        channels.AddRange(current.Tracks.Select(TrackRouting.GroupName).OfType<string>().Concat((current.Groups ?? []).Select(group => group.Name))
            .Distinct(StringComparer.Ordinal).Select(name => new InsertChannel(InsertChannelKind.Group, name, Format("InsertsGroup", name),
                TrackRouting.GroupInserts(current, name), SettingMode.Individual)));
        channels.AddRange(TrackRouting.Halls(current).Select(hall => new InsertChannel(InsertChannelKind.Hall, hall.Id,
            Format("InsertsHall", hall.Name), hall.Inserts ?? InsertChain.Empty, SettingMode.Individual)));
        return channels;
    }

    private async void InsertsClicked(object sender, RoutedEventArgs args) => await WithFileOperation(async () =>
    {
        var channels = InsertChannels();
        if (channels.Count == 0)
            return;
        var installed = (await Task.Run(EditorViewModel.Effects)).Where(plugin => Path.Exists(plugin.ModulePath))
            .Select(plugin => new EffectChoice(plugin)).ToArray();
        var chains = channels.Select(channel => new ObservableCollection<InsertEffect>(channel.Inserts.Effects)).ToArray();

        var channelBox = new ComboBox { Header = Text("InsertsChannel"), ItemsSource = channels, DisplayMemberPath = nameof(InsertChannel.Label),
            SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
        var modeBox = RoutingModeBox("InsertsMode", channels[0].Mode);
        var chainHelp = ComparisonText("");
        var chainList = new ListView { DisplayMemberPath = nameof(InsertEffect.PluginName), MinHeight = 44, MaxHeight = 124,
            BorderThickness = new Thickness(1), BorderBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"] };
        AutomationProperties.SetName(chainList, Text("InsertsChain"));
        var up = new Button { Content = Text("InsertsUp") };
        var down = new Button { Content = Text("InsertsDown") };
        var remove = new Button { Content = Text("Remove") };
        var search = new TextBox { Header = Text("InsertsAdd"), PlaceholderText = Text("InsertsSearch") };
        var found = new ListView { ItemsSource = installed, Height = 124, IsItemClickEnabled = false };
        AutomationProperties.SetName(found, Text("InsertsAvailable"));
        var add = new Button { Content = Text("InsertsAddButton"), VerticalAlignment = VerticalAlignment.Bottom };
        var searchRow = new Grid { ColumnSpacing = 8, Children = { search, add } };
        searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(add, 1);
        var fields = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                channelBox, modeBox, chainHelp, chainList,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { up, down, remove } }
            }
        };
        if (installed.Length == 0)
            fields.Children.Add(ComparisonText(Text("InsertsNoEffects")));
        else
        {
            fields.Children.Add(searchRow);
            fields.Children.Add(found);
        }

        var locked = channels[0] is { Kind: InsertChannelKind.Track, Mode: SettingMode.Locked };
        var dialog = ProductionDialog(Text("Inserts"), Scrollable(fields), Text("Apply"));
        // Unlocking closes the dialog, so it is only offered before other channels are edited.
        if (locked)
            OfferUnlock(dialog);
        CheckBeforeClosing(dialog, () => { });

        ObservableCollection<InsertEffect> Chain() => chains[channelBox.SelectedIndex];
        bool Editable() => !(locked && channelBox.SelectedIndex == 0);
        // The reverb takes the first slot of a hall channel.
        int Limit() => CubaseLimits.For(EditorViewModel.ExportTarget).Inserts - (channels[channelBox.SelectedIndex].Kind == InsertChannelKind.Hall ? 1 : 0);
        var changing = false;
        void Refresh()
        {
            // The selection is briefly empty while the chain changes. Disabling the used button then would move the keyboard focus.
            if (changing)
                return;
            var index = chainList.SelectedIndex;
            up.IsEnabled = Editable() && index > 0;
            down.IsEnabled = Editable() && index >= 0 && index < Chain().Count - 1;
            remove.IsEnabled = Editable() && index >= 0;
            add.IsEnabled = Editable() && found.SelectedItem is not null && Chain().Count < Limit();
        }
        void ShowChannel()
        {
            var channel = channels[channelBox.SelectedIndex];
            chainList.ItemsSource = Chain();
            modeBox.Visibility = channel.Kind == InsertChannelKind.Track ? Visibility.Visible : Visibility.Collapsed;
            modeBox.IsEnabled = Editable();
            chainHelp.Text = Text(!Editable() ? "InsertsLocked" : channel.Kind == InsertChannelKind.Hall ? "InsertsHallHelp" : "InsertsHelp");
            if (Editable())
                chainHelp.Text += " " + Format("EditionInsertLimit", EditorViewModel.EditionName, Limit());
            Refresh();
        }
        void Edited(int selection)
        {
            dialog.IsSecondaryButtonEnabled = false;
            chainList.SelectedIndex = Math.Min(selection, Chain().Count - 1);
            changing = false;
            Refresh();
        }
        void Move(int offset)
        {
            var index = chainList.SelectedIndex;
            changing = true;
            Chain().Move(index, index + offset);
            Edited(index + offset);
        }
        void RemoveEffect()
        {
            var index = chainList.SelectedIndex;
            changing = true;
            Chain().RemoveAt(index);
            Edited(index);
        }
        void AddEffect()
        {
            if (!add.IsEnabled || found.SelectedItem is not EffectChoice { Plugin: var plugin })
                return;
            Chain().Add(new(plugin.Name, plugin.ClassId.ToUpperInvariant()));
            Edited(Chain().Count - 1);
        }

        channelBox.SelectionChanged += (_, _) => ShowChannel();
        chainList.SelectionChanged += (_, _) => Refresh();
        found.SelectionChanged += (_, _) => Refresh();
        search.TextChanged += (_, _) =>
        {
            var terms = search.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            var matches = installed.Where(choice => terms.All(term => choice.ToString().Contains(term, StringComparison.OrdinalIgnoreCase))).ToArray();
            found.ItemsSource = matches;
            found.SelectedIndex = terms.Length != 0 && matches.Length != 0 ? 0 : -1;
        };
        // Enter adds the first match directly from the search box.
        search.KeyDown += (_, key) => { if (key.Key == Windows.System.VirtualKey.Enter) { AddEffect(); key.Handled = true; } };
        found.PreviewKeyDown += (_, key) => { if (key.Key == Windows.System.VirtualKey.Enter) { AddEffect(); key.Handled = true; } };
        found.DoubleTapped += (_, _) => AddEffect();
        chainList.KeyDown += (_, key) => { if (key.Key == Windows.System.VirtualKey.Delete && remove.IsEnabled) { RemoveEffect(); key.Handled = true; } };
        up.Click += (_, _) => Move(-1);
        down.Click += (_, _) => Move(1);
        remove.Click += (_, _) => RemoveEffect();
        add.Click += (_, _) => AddEffect();
        ShowChannel();

        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Secondary)
            viewModel.Editor.UnlockInserts(channels[0].Id);
        else if (result == ContentDialogResult.Primary)
        {
            Dictionary<string, InsertChain> Chosen(InsertChannelKind kind) => channels.Zip(chains).Where(item => item.First.Kind == kind)
                .ToDictionary(item => item.First.Id, item => new InsertChain(item.Second.ToArray()), StringComparer.Ordinal);
            viewModel.Editor.SetInserts(Chosen(InsertChannelKind.Track).ToDictionary(item => item.Key,
                item => new Setting<InsertChain>(item.Value, (SettingMode)modeBox.SelectedIndex)),
                Chosen(InsertChannelKind.Group), Chosen(InsertChannelKind.Hall));
        }
        else
            return;
        RenderTracks(SelectedTrack?.Id);
        Status.Text = Text(result == ContentDialogResult.Secondary ? "InsertsUnlocked" : "InsertsApplied");
    });
}
