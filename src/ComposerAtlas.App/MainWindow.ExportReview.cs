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

namespace ComposerAtlas.App;

public sealed partial class MainWindow
{
    private async void CheckExportClicked(object sender, RoutedEventArgs args) => await WithFileOperation(async () =>
    {
        if (await LoadMissingPluginsAsync(viewModel.Editor.Current) is not { } snapshot)
            return;
        var review = await viewModel.ReviewCubaseExportAsync(snapshot, EditorViewModel.ExportTarget);
        var dialog = ProductionDialog(Text("CheckExport"), ExportReviewContent(review), "");
        dialog.CloseButtonText = Text("ExportReviewClose");
        await dialog.ShowAsync();
    });

    /// <summary>Returns null if the user cancels.</summary>
    private async Task<Template?> LoadMissingPluginsAsync(Template snapshot)
    {
        var count = MissingInstruments.Find(snapshot).Length + MissingEffects.Find(snapshot).Length;
        if (count == 0)
            return snapshot;
        using var cancellation = new CancellationTokenSource();
        var step = ComparisonText(Text("QuickPickLoading"));
        var bar = new ProgressBar { Maximum = count };
        var progress = new Progress<(int Done, string Name)>(state =>
        {
            bar.Value = Math.Max(bar.Value, state.Done);
            step.Text = Format("QuickPickPreparing", state.Name, state.Done, count);
        });
        var loading = viewModel.LoadMissingPluginsAsync(snapshot, progress, cancellation.Token);
        // Stored plug-ins are ready at once and need no dialog.
        if (await Task.WhenAny(loading, Task.Delay(400)) != loading)
        {
            var dialog = ProductionDialog(Text("ExportCubase"), new StackPanel { Spacing = 12, MinWidth = 340, Children = { step, bar } }, "");
            var closed = dialog.ShowAsync().AsTask();
            if (await Task.WhenAny(loading, closed) == closed)
                cancellation.Cancel();
            dialog.Hide();
            await closed;
        }
        try { return await loading; }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { return null; }
    }

    private async Task<bool> ConfirmExportReviewAsync(CubaseExportReview review)
    {
        var dialog = ProductionDialog(Text("CheckExport"), ExportReviewContent(review),
            review.ReadyTemplate.Tracks.Count == 0 || review.ExceedsLimits ? "" : Text(review.HasBlockedTracks ? "ExportReviewReadyOnly" : "ExportReviewContinue"));
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private static ScrollViewer ExportReviewContent(CubaseExportReview review)
    {
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(ComparisonText(EditorViewModel.EditionName));
        panel.Children.Add(ComparisonText(review.ExceedsLimits ? Text("LimitExport")
            : Format("ExportReviewCount", review.ReadyTemplate.Tracks.Count, review.RequestedTracks)));
        if (review.RequestedTracks == 0)
            panel.Children.Add(ComparisonText(Text("ResourceEmptyExport")));
        else if (review.Issues.Count == 0)
            panel.Children.Add(ComparisonText(Text("ExportReviewClear")));
        foreach (var issue in review.Issues)
        {
            var message = IssueText(issue);
            var status = Text(issue.BlocksExport || issue.ExceedsLimit ? "ExportReviewBlocked" : "ExportReviewAdvisory");
            panel.Children.Add(ComparisonText($"{issue.TrackName} · {status}\n{message}"));
        }
        return new ScrollViewer { MaxHeight = 370, Content = panel };
    }

    private static string IssueText(CubaseExportIssue issue) =>
        Format($"ExportReview{issue.Kind}", issue.Detail, issue.Limit, EditorViewModel.EditionName);

    internal static string LimitText(IEnumerable<CubaseExportIssue> issues) => string.Join("\n", issues.Select(issue =>
        issue.Kind == CubaseExportIssueKind.TooManyInserts ? $"{issue.TrackName}: {IssueText(issue)}" : IssueText(issue)));

    private async Task ShowLimitDialogAsync(CubaseLimitException error)
    {
        var dialog = ProductionDialog(Format("LimitTitle", EditorViewModel.EditionName), new ScrollViewer
        {
            MaxHeight = 370,
            Content = new StackPanel { Spacing = 8, Children = { ComparisonText(LimitText(error.Issues)), ComparisonText(Text("LimitUnchanged")) } }
        }, "");
        dialog.CloseButtonText = Text("ExportReviewClose");
        await dialog.ShowAsync();
    }

    /// <summary>For changes outside of a file operation. Shows a dialog if the change exceeds the limits of the edition.</summary>
    private bool TryChange(Action change)
    {
        try { change(); }
        catch (CubaseLimitException error)
        {
            _ = WithFileOperation(() => ShowLimitDialogAsync(error));
            return false;
        }
        return true;
    }
}
