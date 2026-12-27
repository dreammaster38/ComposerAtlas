// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

namespace ComposerAtlas.Core;

/// <summary>Selects the hall that receives the sends of a routed selection.</summary>
public abstract record HallChoice
{
    private HallChoice() { }

    /// <summary>Leaves the sends as they are.</summary>
    public sealed record None : HallChoice;

    /// <summary>Gives each group a hall of its own, for example CA Brass Hall for CA Brass.</summary>
    public sealed record PerGroup : HallChoice;

    public sealed record Existing(string HallId) : HallChoice;
}

public sealed partial class TemplateEditor
{
    /// <summary>
    /// Routes the tracks to one group or, without a group, to the group of their instrument family.
    /// Individual and locked values stay in place. Returns the tracks whose family is unknown. They are not changed.
    /// </summary>
    public IReadOnlyList<InstrumentTrack> ApplyRouting(IEnumerable<string> trackIds, string? group, HallChoice choice, decimal level)
    {
        ValidateLevel(level);
        if (group is not null)
            TrackRouting.ValidateName(group);
        var ids = trackIds.ToHashSet(StringComparer.Ordinal);
        var halls = TrackRouting.Halls(Current).ToList();
        if (choice is HallChoice.Existing existing && halls.All(hall => hall.Id != existing.HallId))
            throw new InvalidOperationException("The hall channel does not exist.");
        var unknown = new List<InstrumentTrack>();
        var tracks = Current.Tracks.Select(track =>
        {
            if (!ids.Contains(track.Id))
                return track;
            var target = group ?? (InstrumentFamilies.Detect(track) is { } family ? InstrumentFamilies.GroupName(family) : null);
            if (target is null)
            {
                unknown.Add(track);
                return track;
            }
            var routed = track.Group is null or { Mode: SettingMode.Inherited }
                ? track with { Group = new(target, SettingMode.Inherited) } : track;
            if (choice is HallChoice.None || track.Send is { Level.Mode: not SettingMode.Inherited })
                return routed;
            // An individual output keeps the hall of the group that the track really uses.
            var hall = choice is HallChoice.Existing { HallId: var id } ? id : HallFor(halls, TrackRouting.GroupName(routed) ?? target);
            return routed with { Send = new(hall, new(level, SettingMode.Inherited)) };
        }).ToArray();
        CommitRouting(tracks, halls);
        return unknown;
    }

    /// <param name="group">An empty name stands for the stereo output.</param>
    public void SetTrackRouting(string trackId, Setting<string> group, HallChoice choice, Setting<decimal> level)
    {
        ValidateLevel(level.Value);
        if (group.Value.Length != 0)
            TrackRouting.ValidateName(group.Value);
        var track = Current.Tracks.Single(item => item.Id == trackId);
        var halls = TrackRouting.Halls(Current).ToList();
        if (choice is HallChoice.Existing existing && existing.HallId != track.Send?.TargetId && halls.All(hall => hall.Id != existing.HallId))
            throw new InvalidOperationException("The hall channel does not exist.");
        if (choice is HallChoice.PerGroup && group.Value.Length == 0)
            throw new InvalidOperationException("The stereo output has no hall of its own.");
        var send = choice switch
        {
            HallChoice.None => null,
            HallChoice.Existing { HallId: var id } => new TrackSend(id, level),
            _ => new TrackSend(HallFor(halls, group.Value), level)
        };
        if (track.Group is { Mode: SettingMode.Locked } && track.Group != group
            || track.Send is { Level.Mode: SettingMode.Locked } && track.Send != send)
            throw new InvalidOperationException("Unlock the routing settings before changing them.");
        CommitRouting(Current.Tracks.Select(item => item.Id == trackId ? item with { Group = group, Send = send } : item).ToArray(), halls);
    }

    public void UnlockRouting(string trackId)
    {
        var track = Current.Tracks.Single(item => item.Id == trackId);
        Replace(track, track with
        {
            Group = track.Group is { Mode: SettingMode.Locked } group
                ? group with { Mode = SettingMode.Individual } : track.Group,
            Send = track.Send is { Level.Mode: SettingMode.Locked } send
                ? send with { Level = send.Level with { Mode = SettingMode.Individual } } : track.Send
        });
    }

    /// <summary>Tells whether the working state or a saved version sends to the hall.</summary>
    public bool IsHallUsed(string hallId) => TrackRouting.AllTracks(Current).Any(track => track.Send?.TargetId == hallId);

    /// <summary>Replaces the hall list. Halls that still receive a send cannot be removed.</summary>
    public void SetHalls(IReadOnlyList<HallChannel> halls)
    {
        TrackRouting.ValidateHalls(halls);
        if (TrackRouting.Halls(Current).FirstOrDefault(hall => halls.All(item => item.Id != hall.Id) && IsHallUsed(hall.Id)) is { } used)
            throw new InvalidOperationException($"{used.Name} still receives sends.");
        if (!halls.SequenceEqual(TrackRouting.Halls(Current)))
            Commit(Current with { Halls = halls.ToArray() });
    }

    public void SetArticulations(string trackId, TrackArticulations? articulations)
    {
        var track = Current.Tracks.Single(item => item.Id == trackId);
        Replace(track, track with { Articulations = articulations });
    }

    private void CommitRouting(InstrumentTrack[] tracks, IReadOnlyList<HallChannel> halls)
    {
        if (!tracks.SequenceEqual(Current.Tracks))
            Commit(Current with { Tracks = tracks, Halls = halls.SequenceEqual(TrackRouting.Halls(Current)) ? Current.Halls : halls.ToArray() });
    }

    private static string HallFor(List<HallChannel> halls, string group)
    {
        var strings = group == InstrumentFamilies.GroupName(InstrumentFamily.Strings);
        var hall = TrackRouting.NewHall(strings ? TrackRouting.StringsHallId : NewId(), group);
        // The strings hall keeps its ID when it is renamed.
        if (halls.FirstOrDefault(item => strings && item.Id == hall.Id
                || item.Name.Equals(hall.Name, StringComparison.OrdinalIgnoreCase)) is { } existing)
            return existing.Id;
        halls.Add(hall);
        return hall.Id;
    }

    private static HallChannel[]? UsedHalls(IEnumerable<InstrumentTrack> tracks, IReadOnlyList<HallChannel> halls)
    {
        var targets = tracks.Select(track => track.Send?.TargetId).ToHashSet();
        var used = halls.Where(hall => targets.Contains(hall.Id)).ToArray();
        return used.Length == 0 ? null : used;
    }

    /// <summary>Adds the halls that the new tracks send to. A hall that the template already has stays as it is.</summary>
    private IReadOnlyList<HallChannel>? MergeHalls(IEnumerable<InstrumentTrack> tracks, IReadOnlyList<HallChannel>? added)
    {
        var halls = TrackRouting.Halls(Current).ToList();
        var count = halls.Count;
        foreach (var hall in UsedHalls(tracks, added ?? []) ?? [])
        {
            if (halls.Any(item => item.Id == hall.Id))
                continue;
            var name = hall.Name;
            for (var number = 2; halls.Any(item => item.Name.Equals(name, StringComparison.OrdinalIgnoreCase)); number++)
                name = $"{TrackRouting.Shorten(hall.Name, TrackRouting.MaxNameLength - 4)} {number}";
            halls.Add(hall with { Name = name });
        }
        return halls.Count == count ? Current.Halls : halls;
    }

    private static GroupChannel[]? UsedGroups(IEnumerable<InstrumentTrack> tracks, IReadOnlyList<GroupChannel>? groups)
    {
        var names = tracks.Select(TrackRouting.GroupName).ToHashSet();
        return groups?.Where(group => names.Contains(group.Name)).ToArray() is { Length: > 0 } used ? used : null;
    }

    /// <summary>Adds the groups that only the new tracks use. The effects of a group that the template already has stay as they are.</summary>
    private IReadOnlyList<GroupChannel>? MergeGroups(IEnumerable<InstrumentTrack> tracks, IReadOnlyList<GroupChannel>? added)
    {
        var known = Current.Tracks.Select(TrackRouting.GroupName).Concat((Current.Groups ?? []).Select(group => group.Name)).ToHashSet();
        var groups = (UsedGroups(tracks, added) ?? []).Where(group => !known.Contains(group.Name)).ToArray();
        return groups.Length == 0 ? Current.Groups : [.. Current.Groups ?? [], .. groups];
    }

    private static void ValidateLevel(decimal level)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(level, 1);
    }
}
