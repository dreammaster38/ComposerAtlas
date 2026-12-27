// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

namespace ComposerAtlas.Core;

public sealed record ResourceBudget(int MaxActiveInstruments = 0, int ReserveMiB = 1024,
    int WarningPercent = 85, int EstimatedMiBPerInstrument = 0)
{
    public static ResourceBudget Default { get; } = new();
}

public sealed record ResourceUsage(int ActiveInstruments, int ActiveInstances, long? AvailableMiB, long? EstimatedMiB,
    bool InstrumentLimitExceeded, bool MemoryThresholdExceeded)
{
    public bool Exceeded => InstrumentLimitExceeded || MemoryThresholdExceeded;
}

public sealed class ResourceOptimization
{
    internal ResourceOptimization(Template original, IReadOnlyList<InstrumentTrack> deferredTracks,
        ResourceUsage before, ResourceUsage after)
    {
        Original = original;
        DeferredTracks = deferredTracks;
        Before = before;
        After = after;
    }

    public Template Original { get; }
    public IReadOnlyList<InstrumentTrack> DeferredTracks { get; }
    public ResourceUsage Before { get; }
    public ResourceUsage After { get; }

    public Template OptimizedTemplate()
    {
        if (DeferredTracks.Count == 0)
            return Original;
        var ids = DeferredTracks.Select(track => track.Id).ToHashSet(StringComparer.Ordinal);
        return Original with
        {
            Tracks = Original.Tracks.Select(track => ids.Contains(track.Id) ? track with { Deferred = true } : track).ToArray()
        };
    }
}

public static class ResourcePlanning
{
    internal static IEnumerable<InstrumentTrack> LoadableTracks(Template template)
    {
        var profile = ProductionProfiles.ActiveProfile(template);
        return template.Tracks.Where(track => !track.Deferred && ProductionProfiles.Includes(track, profile));
    }

    public static ResourceUsage Assess(Template template, long? availableMiB)
    {
        var tracks = LoadableTracks(template).ToArray();
        return Assess(template.Budget ?? ResourceBudget.Default, availableMiB, tracks.Length,
            tracks.Select(track => track.InstanceId).Distinct(StringComparer.Ordinal).Count());
    }

    public static ResourceOptimization Preview(Template template, long? availableMiB)
    {
        var budget = template.Budget ?? ResourceBudget.Default;
        var groups = LoadableTracks(template).GroupBy(track => track.InstanceId, StringComparer.Ordinal).ToArray();
        var before = Assess(budget, availableMiB, groups.Sum(group => group.Count()), groups.Length);
        var after = before;
        var deferred = new List<InstrumentTrack>();
        var candidates = groups.Reverse()
            .Where(group => group.All(track => track.Production?.Inclusion is null or { Mode: SettingMode.Inherited }))
            .OrderByDescending(group => group.Min(track => track.Production?.Role ?? ProductionRole.Core));

        foreach (var group in candidates)
        {
            if (!after.Exceeded)
                break;
            var remaining = after.ActiveInstruments - group.Count();
            if (remaining == 0)
                continue;
            deferred.AddRange(group);
            after = Assess(budget, availableMiB, remaining, after.ActiveInstances - 1);
        }

        return new ResourceOptimization(template, deferred.AsReadOnly(), before, after);
    }

    private static ResourceUsage Assess(ResourceBudget budget, long? availableMiB, int active, int instances)
    {
        long? usable = availableMiB is { } available ? Math.Max(0, available - budget.ReserveMiB) : null;
        long? estimate = active == 0 || budget.EstimatedMiBPerInstrument > 0
            ? (long)active * budget.EstimatedMiBPerInstrument : null;
        return new ResourceUsage(active, instances, usable, estimate,
            budget.MaxActiveInstruments > 0 && active > budget.MaxActiveInstruments,
            estimate is { } ram && usable is { } memory && ram > memory * (budget.WarningPercent / 100m));
    }
}
