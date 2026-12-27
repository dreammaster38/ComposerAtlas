// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

namespace ComposerAtlas.Core;

public sealed partial class TemplateEditor
{
    /// <summary>Replaces the insert effects of several channels in one step. Channels that are not listed stay as they are.</summary>
    /// <param name="halls">The chains by hall ID. They follow the reverb.</param>
    public void SetInserts(IReadOnlyDictionary<string, Setting<InsertChain>> tracks, IReadOnlyDictionary<string, InsertChain> groups,
        IReadOnlyDictionary<string, InsertChain> halls)
    {
        foreach (var chain in tracks.Values.Select(setting => setting.Value))
            chain.Validate();
        var groupList = (Current.Groups ?? []).Where(group => !groups.ContainsKey(group.Name))
            .Concat(groups.Where(group => group.Value.Effects.Count != 0).Select(group => new GroupChannel(group.Key, group.Value))).ToArray();
        TrackRouting.ValidateGroups(groupList);
        var currentHalls = TrackRouting.Halls(Current);
        if (halls.Keys.Any(id => currentHalls.All(hall => hall.Id != id)))
            throw new InvalidOperationException("The hall channel does not exist.");
        var hallList = currentHalls.Select(hall => halls.TryGetValue(hall.Id, out var chain)
            ? hall with { Inserts = chain.Effects.Count == 0 ? null : chain } : hall).ToArray();
        TrackRouting.ValidateHalls(hallList);

        var trackList = Current.Tracks.Select(track =>
        {
            if (!tracks.TryGetValue(track.Id, out var inserts) || inserts == track.Inserts
                || track.Inserts is null && inserts.Value.Effects.Count == 0)
                return track;
            if (track.Inserts is { Mode: SettingMode.Locked })
                throw new InvalidOperationException("Unlock the insert effects before changing them.");
            return track with { Inserts = inserts };
        }).ToArray();

        var sameHalls = hallList.SequenceEqual(currentHalls);
        var sameGroups = groupList.ToHashSet().SetEquals(Current.Groups ?? []);
        if (!sameHalls || !sameGroups || !trackList.SequenceEqual(Current.Tracks))
            Commit(Current with
            {
                Tracks = trackList,
                Halls = sameHalls ? Current.Halls : hallList,
                Groups = sameGroups ? Current.Groups : groupList.Length == 0 ? null : groupList
            });
    }

    public void UnlockInserts(string trackId)
    {
        var track = Current.Tracks.Single(item => item.Id == trackId);
        if (track.Inserts is { Mode: SettingMode.Locked } inserts)
            Replace(track, track with { Inserts = inserts with { Mode = SettingMode.Individual } });
    }
}
