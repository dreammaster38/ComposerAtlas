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
/// The channels that an edition imports. Cubase leaves out everything above and shows a message for each item. Null means no known limit.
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

    public IEnumerable<(string Channel, int Count)> InsertsAbove(CubaseLimits limits) => Inserts.Where(item => item.Count > limits.Inserts);

    public bool Exceeds(CubaseLimits limits) => Tracks > limits.Tracks || Groups > limits.Groups || Halls > limits.Halls
        || InsertsAbove(limits).Any();
}
