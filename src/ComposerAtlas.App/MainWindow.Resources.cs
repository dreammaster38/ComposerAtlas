// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Runtime.InteropServices;
using ComposerAtlas.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ComposerAtlas.App;

public sealed partial class MainWindow
{
    private void SetResourceLabels()
    {
        ResourcesItem.Content = Text("Resources");
        ResourceBudgetItem.Content = Text("ResourceBudget");
        ResourcePreviewItem.Content = Text("ResourcePreview");
        ResourceDeferItem.Content = Text("ResourceDefer");
        ResourceActivateItem.Content = Text("ResourceActivate");
    }

    private void RenderResourceSummary(ResourceUsage usage)
    {
        ResourceSummary.Text = UsageText(usage)
            + (usage.Exceeded ? $" · {Text("ResourceExceeded")}" : "");
    }

    private async void ResourceBudgetClicked(object sender, RoutedEventArgs args) => await WithFileOperation(async () =>
    {
        var editor = viewModel.Editor;
        var budget = editor.Current.Budget ?? ResourceBudget.Default;
        var memory = ReadAvailableMemory();
        var maximum = ResourceNumber("ResourceMaxActive", budget.MaxActiveInstruments, 0);
        var reserve = ResourceNumber("ResourceReserve", budget.ReserveMiB, 0);
        var warning = ResourceNumber("ResourceWarning", budget.WarningPercent, 1, 100);
        var estimate = ResourceNumber("ResourceEstimate", budget.EstimatedMiBPerInstrument, 0);
        var fields = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                ComparisonText(memory is { } available ? Format("ResourceAvailable", available) : Text("ResourceUnknown")),
                maximum, reserve, warning, estimate
            }
        };
        var dialog = ProductionDialog(Text("ResourceBudget"), new ScrollViewer { Content = fields, MaxHeight = 380 }, Text("Apply"));
        var boxes = new[] { maximum, reserve, warning, estimate };
        foreach (var box in boxes)
            box.ValueChanged += (_, _) => dialog.IsPrimaryButtonEnabled = boxes.All(ValidResourceNumber);
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || !boxes.All(ValidResourceNumber))
            return;

        editor.SetResourceBudget(new((int)maximum.Value, (int)reserve.Value, (int)warning.Value, (int)estimate.Value));
        RenderTracks(SelectedTrack?.Id);
        if (ResourcePlanning.Assess(editor.Current, ReadAvailableMemory()).Exceeded)
            await ShowResourcePreviewAsync(editor);
    });

    private async void ResourcePreviewClicked(object sender, RoutedEventArgs args) =>
        await WithFileOperation(() => ShowResourcePreviewAsync(viewModel.Editor));

    private async Task ShowResourcePreviewAsync(TemplateEditor editor)
    {
        var plan = ResourcePlanning.Preview(editor.Current, ReadAvailableMemory());
        var dialog = ProductionDialog(Text("ResourcePreview"), PlanContent(plan), Text("ResourceApply"));
        dialog.IsPrimaryButtonEnabled = plan.DeferredTracks.Count > 0;
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            return;

        editor.ApplyResourceOptimization(plan);
        RenderTracks(SelectedTrack?.Id);
        var count = plan.DeferredTracks.Count;
        Status.Text = Format(count == 1 ? "ResourceAppliedSingle" : "ResourceApplied", count);
    }

    private void ResourceDeferClicked(object sender, RoutedEventArgs args) => SetSelectedInstancesDeferred(true);
    private void ResourceActivateClicked(object sender, RoutedEventArgs args) => SetSelectedInstancesDeferred(false);

    private void SetSelectedInstancesDeferred(bool deferred)
    {
        if (fileOperation)
            return;
        if (TryChange(() => viewModel.Editor.SetInstanceDeferred(Tracks.SelectedItems.OfType<InstrumentTrack>().Select(track => track.Id), deferred)))
            RenderTracks(SelectedTrack?.Id);
    }

    private async Task<Template?> ResourceExportSnapshotAsync(Template snapshot)
    {
        var plan = ResourcePlanning.Preview(snapshot, ReadAvailableMemory());
        if (plan.Before.ActiveInstruments == 0)
        {
            Status.Text = Text("ResourceEmptyExport");
            return null;
        }
        if (!plan.Before.Exceeded)
            return snapshot;

        var dialog = ProductionDialog(Text("ResourceExceeded"), PlanContent(plan), Text("ResourceExportOptimized"));
        dialog.IsPrimaryButtonEnabled = plan.DeferredTracks.Count > 0;
        dialog.SecondaryButtonText = Text("ResourceExportOriginal");
        return (await dialog.ShowAsync()) switch
        {
            ContentDialogResult.Primary => plan.OptimizedTemplate(),
            ContentDialogResult.Secondary => snapshot,
            _ => null
        };
    }

    private static ScrollViewer PlanContent(ResourceOptimization plan)
    {
        var fields = new StackPanel { Spacing = 8 };
        fields.Children.Add(ComparisonText(Format("ResourceCurrent", UsageText(plan.Before))));
        if (plan.Before.AvailableMiB is { } usable)
            fields.Children.Add(ComparisonText(Format("ResourceUsable", usable)));
        if (plan.Before.InstrumentLimitExceeded)
            fields.Children.Add(ComparisonText(Text("ResourceInstrumentWarning")));
        if (plan.Before.MemoryThresholdExceeded)
            fields.Children.Add(ComparisonText(Text("ResourceMemoryWarning")));
        if (plan.DeferredTracks.Count != 0)
        {
            fields.Children.Add(ComparisonText(Format("ResourceProjected", UsageText(plan.After))));
            fields.Children.Add(ComparisonText(Text("ResourceOmittedFromArchive")));
            foreach (var track in plan.DeferredTracks)
                fields.Children.Add(ComparisonText($"• {track.Name}"));
        }
        if (plan.After.Exceeded)
            fields.Children.Add(ComparisonText(Text("ResourceStillExceeded")));
        else if (!plan.Before.Exceeded)
            fields.Children.Add(ComparisonText(Text("ResourceWithinBudget")));
        return new ScrollViewer { Content = fields, MaxHeight = 350 };
    }

    private static string UsageText(ResourceUsage usage)
    {
        var counts = Format("ResourceActiveCounts", usage.ActiveInstruments, usage.ActiveInstances);
        var ram = usage.EstimatedMiB is { } estimate
            ? Format("ResourceEstimatedRam", estimate) : Text("ResourceNoEstimate");
        return $"{counts} · {ram}";
    }

    private static NumberBox ResourceNumber(string label, int value, int minimum, int maximum = int.MaxValue) => new()
    {
        Header = Text(label), Value = value, Minimum = minimum, Maximum = maximum,
        SmallChange = 1, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline
    };

    private static bool ValidResourceNumber(NumberBox box) =>
        box.Value >= box.Minimum && box.Value <= box.Maximum && box.Value == Math.Truncate(box.Value);

    private static long? ReadAvailableMemory()
    {
        var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        return GlobalMemoryStatusEx(ref status) ? (long)(status.AvailablePhysical / (1024 * 1024)) : null;
    }

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }
}
