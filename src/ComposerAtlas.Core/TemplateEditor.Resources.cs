namespace ComposerAtlas.Core;

public sealed partial class TemplateEditor
{
    public void SetResourceBudget(ResourceBudget budget)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(budget.MaxActiveInstruments);
        ArgumentOutOfRangeException.ThrowIfNegative(budget.ReserveMiB);
        ArgumentOutOfRangeException.ThrowIfLessThan(budget.WarningPercent, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(budget.WarningPercent, 100);
        ArgumentOutOfRangeException.ThrowIfNegative(budget.EstimatedMiBPerInstrument);
        if (budget != (Current.Budget ?? ResourceBudget.Default))
            Commit(Current with { Budget = budget });
    }

    public void ApplyResourceOptimization(ResourceOptimization plan)
    {
        if (!ReferenceEquals(Current, plan.Original))
            throw new InvalidOperationException("The template changed after the resource preview.");
        var optimized = plan.OptimizedTemplate();
        if (!ReferenceEquals(Current, optimized))
            Commit(optimized);
    }

    public void SetInstanceDeferred(IEnumerable<string> trackIds, bool deferred)
    {
        var selected = trackIds.ToHashSet(StringComparer.Ordinal);
        var instances = Current.Tracks.Where(track => selected.Contains(track.Id)).Select(track => track.InstanceId)
            .ToHashSet(StringComparer.Ordinal);
        if (Current.Tracks.Any(track => instances.Contains(track.InstanceId) && track.Deferred != deferred))
            Commit(Current with
            {
                Tracks = Current.Tracks.Select(track => instances.Contains(track.InstanceId)
                    ? track with { Deferred = deferred } : track).ToArray()
            });
    }
}
