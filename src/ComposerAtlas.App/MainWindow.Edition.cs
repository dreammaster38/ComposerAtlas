// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.


using ComposerAtlas.Core.Export;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace ComposerAtlas.App;

public sealed partial class MainWindow
{
    private static bool UsesDawProject => EditorViewModel.ExportTarget != CubaseExportTarget.Pro;

    private void SetEditionLabels()
    {
        AutomationProperties.SetName(EditionBox, Text("Edition"));
        ToolTipService.SetToolTip(EditionBox, Text("Edition"));
        if (EditionBox.Items.Count != 0)
            return;
        EditionBox.ItemsSource = EditorViewModel.EditionNames;
        EditionBox.SelectedIndex = (int)EditorViewModel.ExportTarget;
    }

    /// <summary>Asks once. Later the edition is changed at the top of the window.</summary>
    private Task AskForEditionAsync() => EditorViewModel.ChosenEdition is not null ? Task.CompletedTask : WithFileOperation(async () =>
    {
        var editions = new RadioButtons { ItemsSource = EditorViewModel.EditionNames, SelectedIndex = (int)EditorViewModel.ExportTarget };
        AutomationProperties.SetName(editions, Text("Edition"));
        var dialog = ProductionDialog(Text("EditionTitle"),
            new StackPanel { Spacing = 12, Children = { ComparisonText(Text("EditionHelp")), editions } }, Text("Apply"));
        dialog.DefaultButton = ContentDialogButton.Primary;
        dialog.CloseButtonText = "";
        // Escape leaves the question open for the next start.
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || editions.SelectedIndex < 0)
            return;
        EditorViewModel.ExportTarget = (CubaseExportTarget)editions.SelectedIndex;
        ShowEdition();
    });

    private void EditionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!ready || EditionBox.SelectedIndex < 0 || EditionBox.SelectedIndex == (int)EditorViewModel.ExportTarget)
            return;
        EditorViewModel.ExportTarget = (CubaseExportTarget)EditionBox.SelectedIndex;
        ShowEdition();
    }

    /// <summary>Adapts the window to the edition. Unapplied track properties stay.</summary>
    private void ShowEdition()
    {
        EditionBox.SelectedIndex = (int)EditorViewModel.ExportTarget;
        RenderEdition();
        ExpressionMapItem.IsEnabled = SelectedTrack is not null && !UsesDawProject;
        if (SelectedTrack is { } track)
            RenderTrackSummary(track);
    }

    /// <summary>Shows how much of the limits the export takes up, so that Cubase does not have to leave anything out.</summary>
    private void RenderEdition()
    {
        var limits = CubaseLimits.For(EditorViewModel.ExportTarget);
        var usage = CubaseChannelUsage.Of(viewModel.Editor.Current);
        var parts = new List<string>();
        void Add(string key, int count, int? limit)
        {
            if (limit is not null)
                parts.Add(Format(key, $"{count}/{limit}"));
        }
        Add("EditionTracks", usage.Tracks, limits.Tracks);
        Add("EditionGroups", usage.Groups, limits.Groups);
        Add("EditionHalls", usage.Halls, limits.Halls);
        var issues = usage.Exceeded(limits, viewModel.Editor.Current.Name);
        if (issues.Where(issue => issue.Kind == CubaseExportIssueKind.TooManyInserts).Select(issue => issue.TrackName).ToArray() is { Length: > 0 } channels)
            parts.Add(Format("EditionInserts", string.Join(", ", channels)));
        var exceeded = issues.Count != 0;
        if (exceeded)
            parts.Add(Text("EditionExceeded"));
        EditionSummary.Text = $"{EditorViewModel.EditionName}: {string.Join(" · ", parts)}";
        EditionSummary.FontWeight = exceeded ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal;
        EditionSummary.Visibility = parts.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }
}
