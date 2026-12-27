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
    private bool syncingProduction;

    private void SetProductionLabels()
    {
        VariantsItem.Content = Text("ProductionVariants");
        NewVariantItem.Content = Text("ProductionNew");
        CheckpointItem.Content = Text("ProductionCheckpoint");
        CompareVariantsItem.Content = Text("ProductionCompareMenu");
        ShareTracksItem.Content = Text("ProductionShareMenu");
        ProductionRoleBox.Header = Text("ProductionFieldRole");
        SetItems(ProductionRoleBox, Enum.GetNames<ProductionRole>().Select(name => Text($"ProductionRole{name}")).ToArray());
        ProductionInclusionModeBox.Header = Text("ProductionInclusionMode");
        SetItems(ProductionInclusionModeBox, Enum.GetNames<SettingMode>().Select(Text).ToArray());
        ProductionInclusionBox.Content = Text("ProductionIncluded");
        UnlockInclusionButton.Content = Text("UnlockInclusion");
    }

    private void RenderProductionHeader(Template current, int activeInstruments)
    {
        var title = viewModel.IsDirty ? $"{current.Name} *" : current.Name;
        var plan = current.Production;
        var profile = ProductionProfiles.ActiveProfile(current);
        DocumentTitle.Text = plan is null ? title
            : $"{title} · {VariantName(plan.Variants.Single(variant => variant.Id == plan.ActiveVariantId), profile)}";
        Counts.Text = plan is null && current.Tracks.All(track => track.Production is null)
            ? Format("Counts", current.Tracks.Count, current.Instances.Count)
            : Format("ProductionCounts", current.Tracks.Count, activeInstruments);
        CompareVariantsItem.IsEnabled = plan?.Variants.Any(variant => variant.Revisions.Count > 0) == true;
        ShareTracksItem.IsEnabled = plan?.Variants.Count > 1 && current.Tracks.Count > 0;
    }

    private void RenderProductionFields(InstrumentTrack track)
    {
        syncingProduction = true;
        var role = track.Production?.Role ?? ProductionRole.Core;
        var mode = track.Production?.Inclusion?.Mode ?? SettingMode.Inherited;
        ProductionRoleBox.SelectedIndex = (int)role;
        ProductionInclusionModeBox.SelectedIndex = (int)mode;
        ProductionInclusionModeBox.IsEnabled = mode != SettingMode.Locked;
        ProductionInclusionBox.IsEnabled = mode == SettingMode.Individual;
        ProductionInclusionBox.IsChecked = ProductionProfiles.Includes(track, ProductionProfiles.ActiveProfile(viewModel.Editor.Current));
        UnlockInclusionButton.Visibility = mode == SettingMode.Locked ? Visibility.Visible : Visibility.Collapsed;
        syncingProduction = false;
    }

    private void ProductionFieldsChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!ready || syncingProduction || ProductionRoleBox.SelectedIndex < 0 || ProductionInclusionModeBox.SelectedIndex < 0)
            return;
        var mode = (SettingMode)ProductionInclusionModeBox.SelectedIndex;
        ProductionInclusionBox.IsEnabled = mode != SettingMode.Inherited
            && SelectedTrack?.Production?.Inclusion?.Mode != SettingMode.Locked;
        if (mode == SettingMode.Inherited)
            ProductionInclusionBox.IsChecked = ProductionProfiles.IncludesByRole((ProductionRole)ProductionRoleBox.SelectedIndex,
                ProductionProfiles.ActiveProfile(viewModel.Editor.Current));
    }

    private TrackProduction? ReadProductionFields(InstrumentTrack track)
    {
        var mode = (SettingMode)ProductionInclusionModeBox.SelectedIndex;
        var role = (ProductionRole)ProductionRoleBox.SelectedIndex;
        if (track.Production is null && role == ProductionRole.Core && mode == SettingMode.Inherited)
            return null;
        var inclusion = mode == SettingMode.Inherited ? null : new Setting<bool>(ProductionInclusionBox.IsChecked == true, mode);
        return new TrackProduction(role, inclusion);
    }

    private void UnlockInclusionClicked(object sender, RoutedEventArgs args)
    {
        if (SelectedTrack is not { } track)
            return;
        viewModel.Editor.UnlockProductionInclusion(track.Id);
        RenderTracks(track.Id);
    }

    private async void NewVariantClicked(object sender, RoutedEventArgs args) => await WithFileOperation(async () =>
    {
        var profiles = Enum.GetValues<ProductionProfile>();
        var profileBox = new ComboBox
        {
            Header = Text("ProductionFieldProfile"),
            ItemsSource = profiles.Select(ProfileName).ToArray(),
            SelectedIndex = 0,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        var name = new TextBox { Header = Text("ProductionVariantName"), MaxLength = 100, PlaceholderText = ProfileName(profiles[0]) };
        var hint = new TextBlock { Text = Text($"ProductionHint{profiles[0]}"), TextWrapping = TextWrapping.Wrap };
        profileBox.SelectionChanged += (_, _) =>
        {
            var profile = profiles[profileBox.SelectedIndex];
            name.PlaceholderText = ProfileName(profile);
            hint.Text = Text($"ProductionHint{profile}");
        };
        var panel = new StackPanel { Spacing = 10, Children = { profileBox, hint, name } };
        var dialog = ProductionDialog(Text("ProductionNew"), panel, Text("ProductionCreate"));
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            return;
        var selectedProfile = profiles[profileBox.SelectedIndex];
        var selectedName = string.IsNullOrWhiteSpace(name.Text) ? ProfileName(selectedProfile) : name.Text;
        viewModel.Editor.CreateProductionVariant(selectedName, selectedProfile);
        RenderTracks(SelectedTrack?.Id);
        Status.Text = Format("ProductionCreated", selectedName.Trim());
    });

    private async void CheckpointClicked(object sender, RoutedEventArgs args) => await WithFileOperation(async () =>
    {
        var label = new TextBox { Header = Text("ProductionCheckpointLabel"), MaxLength = 100 };
        var dialog = ProductionDialog(Text("ProductionCheckpoint"), label, Text("Save"));
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            return;
        viewModel.Editor.SaveProductionCheckpoint(string.IsNullOrWhiteSpace(label.Text) ? null : label.Text);
        RenderTracks(SelectedTrack?.Id);
        Status.Text = Text("ProductionCheckpointSaved");
    });

    private async void CompareVariantsClicked(object sender, RoutedEventArgs args) => await WithFileOperation(async () =>
    {
        var editor = viewModel.Editor;
        var plan = editor.Current.Production;
        if (plan is null)
            return;
        var choices = new List<RevisionChoice> { new(null, editor.WorkingRevision(), Text("ProductionWorking")) };
        foreach (var variant in plan.Variants)
        {
            for (var index = variant.Revisions.Count - 1; index >= 0; index--)
            {
                var revision = variant.Revisions[index];
                var name = VariantName(variant, revision.Profile);
                var stamp = revision.SavedAt.ToLocalTime().ToString("g", System.Globalization.CultureInfo.CurrentCulture);
                var caption = string.IsNullOrWhiteSpace(revision.Label) ? stamp : $"{revision.Label} · {stamp}";
                choices.Add(new(variant.Id, revision, Format("ProductionRevisionLabel", name, index + 1, caption)));
            }
        }

        var left = RevisionBox("ProductionLeft", choices, 0);
        var otherVariant = choices.FindIndex(choice => choice.VariantId is not null && choice.VariantId != plan.ActiveVariantId);
        var right = RevisionBox("ProductionRight", choices, otherVariant > 0 ? otherVariant : 1);
        var rows = new StackPanel { Spacing = 5 };
        var panel = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                TwoColumns(left, right),
                new ScrollViewer { MaxHeight = 330, Content = rows }
            }
        };
        var dialog = ProductionDialog(Text("ProductionCompare"), panel, Text("ProductionRestoreRight"));
        void Refresh()
        {
            if (left.SelectedItem is not RevisionChoice a || right.SelectedItem is not RevisionChoice b)
                return;
            dialog.IsPrimaryButtonEnabled = b.VariantId is not null;
            rows.Children.Clear();
            rows.Children.Add(TwoColumns(ComparisonText(RevisionSummary(a.Revision)), ComparisonText(RevisionSummary(b.Revision))));
            var differences = ProductionComparison.Compare(a.Revision, b.Revision);
            if (differences.Count == 0)
                rows.Children.Add(ComparisonText(Text("ProductionNoDifferences")));
            foreach (var difference in differences)
            {
                var field = Text($"ProductionField{difference.Field}");
                var heading = difference.Subject.Length == 0 ? field : $"{difference.Subject} · {field}";
                var description = ComparisonText(heading);
                description.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
                var values = TwoColumns(ComparisonText(ComparisonValue(difference.Left)), ComparisonText(ComparisonValue(difference.Right)));
                rows.Children.Add(new StackPanel { Spacing = 2, Margin = new Thickness(0, 5, 0, 0), Children = { description, values } });
            }
        }
        left.SelectionChanged += (_, _) => Refresh();
        right.SelectionChanged += (_, _) => Refresh();
        Refresh();
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || right.SelectedItem is not RevisionChoice { VariantId: { } id } selected)
            return;
        editor.RestoreProductionRevision(id, selected.Revision.Id);
        RenderTracks();
        Status.Text = Text("ProductionRestored");
    });

    private async void ShareTracksClicked(object sender, RoutedEventArgs args) => await WithFileOperation(async () =>
    {
        var editor = viewModel.Editor;
        if (editor.Current.Production is not { } plan)
            return;
        var variants = plan.Variants.Where(variant => variant.Id != plan.ActiveVariantId).ToArray();
        var options = new StackPanel { Spacing = 6 };
        options.Children.Add(ComparisonText(Text("ProductionShareHelp")));
        var checkboxes = new List<(ProductionVariant Variant, CheckBox Option)>();
        foreach (var variant in variants)
        {
            var head = variant.Revisions[^1];
            var ids = head.Tracks.Select(track => track.Id).ToHashSet(StringComparer.Ordinal);
            var missing = editor.Current.Tracks.Count(track => !ids.Contains(track.Id));
            var box = new CheckBox { Content = Format("ProductionShareCount", VariantName(variant, head.Profile), missing),
                IsEnabled = missing > 0 };
            checkboxes.Add((variant, box));
            options.Children.Add(box);
        }
        var dialog = ProductionDialog(Text("ProductionShare"),
            new ScrollViewer { Content = options, MaxHeight = 360 }, Text("ProductionApply"));
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            return;
        var count = editor.AddMissingProductionTracks(checkboxes.Where(row => row.Option.IsChecked == true).Select(row => row.Variant.Id));
        RenderTracks(SelectedTrack?.Id);
        Status.Text = Format("ProductionShared", count);
    });

    private ContentDialog ProductionDialog(string title, object content, string action) => new()
    {
        XamlRoot = Shell.XamlRoot,
        RequestedTheme = Shell.RequestedTheme,
        Title = title,
        Content = content,
        PrimaryButtonText = action,
        CloseButtonText = Text("Cancel"),
        DefaultButton = ContentDialogButton.Close
    };

    private static ComboBox RevisionBox(string label, List<RevisionChoice> choices, int index) => new()
    {
        Header = Text(label), ItemsSource = choices, DisplayMemberPath = nameof(RevisionChoice.Label),
        SelectedIndex = index, HorizontalAlignment = HorizontalAlignment.Stretch
    };

    private static Grid TwoColumns(FrameworkElement left, FrameworkElement right)
    {
        var grid = new Grid { ColumnSpacing = 12 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(right, 1);
        grid.Children.Add(left);
        grid.Children.Add(right);
        return grid;
    }

    private static TextBlock ComparisonText(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap };

    private static string RevisionSummary(ProductionRevision revision) => Format("ProductionRevisionSummary",
        ProfileName(revision.Profile), revision.Tracks.Count, revision.Tracks.Count(track => ProductionProfiles.Includes(track, revision.Profile)));

    private static string VariantName(ProductionVariant variant, ProductionProfile profile) => variant.Name ?? ProfileName(profile);
    private static string ProfileName(ProductionProfile profile) => Text($"ProductionProfile{profile}");

    private static string ComparisonValue(object? value) => value switch
    {
        ProductionProfile profile => ProfileName(profile),
        ProductionInclusion inclusion => Format("ModuleSetting", Text(inclusion.Included ? "ProductionIncluded" : "ProductionExcluded"),
            Text(inclusion.Mode.ToString())),
        PatchReference patch => $"{patch.Library.LibraryId} / {patch.RelativePath}",
        _ => FormatModuleValue(value)
    };

    private sealed record RevisionChoice(string? VariantId, ProductionRevision Revision, string Label)
    {
        public override string ToString() => Label;
    }
}
