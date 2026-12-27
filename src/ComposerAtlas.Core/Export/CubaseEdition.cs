// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.


namespace ComposerAtlas.Core.Export;

/// <summary>The Cubase edition that imports the exported file. Only Cubase Pro reads track archives, the others get a DAWproject file.</summary>
public enum CubaseExportTarget { Pro, Artist, Elements }

/// <summary>
/// The channels that an edition imports. Cubase would leave out everything above and show a message for each item. Null means no known limit.
/// </summary>
public sealed record CubaseLimits(int? Tracks, int? Groups, int? Halls, int Inserts)
{
    private static readonly CubaseLimits Pro = new(null, null, null, InsertChain.MaxEffects);
    private static readonly CubaseLimits Artist = Pro with { Groups = 32 };
    private static readonly CubaseLimits Elements = new(24, 16, 8, 8);

    public static CubaseLimits For(CubaseExportTarget target) => target switch
    {
        CubaseExportTarget.Elements => Elements,
        CubaseExportTarget.Artist => Artist,
        _ => Pro
    };
}

/// <summary>The channels that a template takes up in Cubase.</summary>
public sealed record CubaseChannelUsage(int Tracks, int Groups, int Halls, IReadOnlyList<(string Channel, int Count)> Inserts)
{
    /// <summary>Only counts what the active profile exports, so deferred tracks and unused halls stay out.</summary>
    public static CubaseChannelUsage Of(Template template) => OfExported(ProductionProfiles.ForExport(template));

    internal static CubaseChannelUsage OfExported(Template template)
    {
        var groups = template.Tracks.Select(TrackRouting.GroupName).OfType<string>().Distinct(StringComparer.Ordinal).ToArray();
        var halls = template.Tracks.Select(track => TrackRouting.ActiveHall(template, track)).OfType<HallChannel>()
            .DistinctBy(hall => hall.Id).ToArray();
        return new(template.Tracks.Count, groups.Length, halls.Length,
        [
            .. template.Tracks.Select(track => (track.Name, track.Inserts?.Value.Effects.Count ?? 0)),
            .. groups.Select(group => (group, TrackRouting.GroupInserts(template, group).Effects.Count)),
            // The reverb takes the first slot of a hall channel.
            .. halls.Select(hall => (hall.Name, (hall.Inserts?.Effects.Count ?? 0) + 1))
        ]);
    }

    /// <summary>One issue for each limit that is exceeded, and for each channel with too many inserts.</summary>
    public IReadOnlyList<CubaseExportIssue> Exceeded(CubaseLimits limits, string templateName)
    {
        var issues = new List<CubaseExportIssue>();
        Add(templateName, CubaseExportIssueKind.TooManyTracks, Tracks, limits.Tracks);
        Add(templateName, CubaseExportIssueKind.TooManyGroups, Groups, limits.Groups);
        Add(templateName, CubaseExportIssueKind.TooManyHalls, Halls, limits.Halls);
        foreach (var (channel, count) in Inserts)
            Add(channel, CubaseExportIssueKind.TooManyInserts, count, limits.Inserts);
        return issues;

        void Add(string name, CubaseExportIssueKind kind, int count, int? limit)
        {
            if (count > limit)
                issues.Add(new(name, kind, count.ToString(System.Globalization.CultureInfo.InvariantCulture), limit));
        }
    }

    /// <summary>
    /// Rejects a change that goes above a limit, or further above it. A template that is already too large can still be edited and reduced.
    /// </summary>
    public static void CheckChange(Template current, Template next, CubaseLimits limits)
    {
        var (before, after) = (Of(current), Of(next));
        var issues = after.Exceeded(limits, next.Name).Where(issue => after.Excess(issue.Kind, limits) > before.Excess(issue.Kind, limits)).ToArray();
        if (issues.Length != 0)
            throw new CubaseLimitException(issues);
    }

    private int Excess(CubaseExportIssueKind kind, CubaseLimits limits) => kind switch
    {
        CubaseExportIssueKind.TooManyTracks => Above(Tracks, limits.Tracks),
        CubaseExportIssueKind.TooManyGroups => Above(Groups, limits.Groups),
        CubaseExportIssueKind.TooManyHalls => Above(Halls, limits.Halls),
        _ => Inserts.Sum(item => Above(item.Count, limits.Inserts))
    };

    private static int Above(int count, int? limit) => limit is { } most ? Math.Max(0, count - most) : 0;
}

/// <summary>The template would exceed the limits of the chosen Cubase edition.</summary>
public sealed class CubaseLimitException(IReadOnlyList<CubaseExportIssue> issues)
    : InvalidOperationException("The limits of the Cubase edition are exceeded.")
{
    public IReadOnlyList<CubaseExportIssue> Issues { get; } = issues;
}
