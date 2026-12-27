// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

namespace ComposerAtlas.Core.Export;

/// <summary>Insert effects that only name a plug-in. Cubase needs their state.</summary>
public static class MissingEffects
{
    /// <summary>Each plug-in without a state on an exported channel, once.</summary>
    public static InsertEffect[] Find(Template template) => Channels(ProductionProfiles.ForExport(template))
        .SelectMany(channel => channel.Inserts.Effects).Where(effect => effect.State is null)
        .DistinctBy(effect => effect.ClassId, StringComparer.OrdinalIgnoreCase).ToArray();

    /// <summary>Adds the loaded states by class ID. Effects with a state of their own stay as they are.</summary>
    public static Template Apply(Template template, IReadOnlyDictionary<string, InsertEffect> loaded)
    {
        if (loaded.Count == 0)
            return template;
        return template with
        {
            Tracks = template.Tracks.Select(track => track.Inserts is { } inserts
                ? track with { Inserts = inserts with { Value = Fill(inserts.Value) } } : track).ToArray(),
            Groups = template.Groups?.Select(group => group with { Inserts = Fill(group.Inserts) }).ToArray(),
            Halls = template.Halls?.Select(hall => hall.Inserts is { } inserts ? hall with { Inserts = Fill(inserts) } : hall).ToArray()
        };

        InsertChain Fill(InsertChain chain) => new(chain.Effects.Select(effect =>
            effect.State is null && loaded.TryGetValue(effect.ClassId, out var source) ? effect with { State = source.State } : effect).ToArray());
    }

    /// <summary>The channels of an exported template that have inserts. Each group and hall is listed once.</summary>
    internal static IEnumerable<(string Name, InsertChain Inserts)> Channels(Template exported) =>
        exported.Tracks.Select(track => (track.Name, Inserts: track.Inserts?.Value ?? InsertChain.Empty))
            .Concat(exported.Tracks.Select(TrackRouting.GroupName).OfType<string>().Distinct(StringComparer.Ordinal)
                .Select(group => (Name: group, Inserts: TrackRouting.GroupInserts(exported, group))))
            .Concat(exported.Tracks.Select(track => TrackRouting.ActiveHall(exported, track)).OfType<HallChannel>().DistinctBy(hall => hall.Id)
                .Select(hall => (hall.Name, Inserts: hall.Inserts ?? InsertChain.Empty)))
            .Where(channel => channel.Inserts.Effects.Count != 0);
}
