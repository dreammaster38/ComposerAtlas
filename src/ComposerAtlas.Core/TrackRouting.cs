// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Text.Json.Serialization;
using ComposerAtlas.Core.Export;

namespace ComposerAtlas.Core;

/// <summary>A reverb return that tracks can send to. The program names a factory program of the reverb.</summary>
public sealed record HallChannel(string Id, string Name, string Program,
    // These effects follow the reverb.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    InsertChain? Inserts = null);

/// <summary>Routing that new tracks get without further input.</summary>
public enum AutomaticRouting { GroupsAndHalls, Groups, None }

/// <summary>Group outputs and hall sends of the tracks in a template.</summary>
public static class TrackRouting
{
    public const string StringsHallId = "strings-reverb";
    public const decimal DefaultHallLevel = 0.20m;
    public const int MaxNameLength = 60;

    private static readonly HallChannel StringsHall = NewHall(StringsHallId, InstrumentFamilies.GroupName(InstrumentFamily.Strings));

    /// <summary>The group that receives the output of the track, or null for the stereo output.</summary>
    public static string? GroupName(InstrumentTrack track) => string.IsNullOrEmpty(track.Group?.Value) ? null : track.Group.Value;

    /// <summary>Templates from before the hall list only use the strings hall.</summary>
    public static IReadOnlyList<HallChannel> Halls(Template template) => template.Halls
        ?? (AllTracks(template).Any(track => track.Send?.TargetId == StringsHallId) ? [StringsHall] : []);

    public static InsertChain GroupInserts(Template template, string group) =>
        template.Groups?.FirstOrDefault(item => item.Name == group)?.Inserts ?? InsertChain.Empty;

    public static HallChannel? Hall(Template template, InstrumentTrack track) =>
        track.Send is { } send ? Halls(template).FirstOrDefault(hall => hall.Id == send.TargetId) : null;

    /// <summary>The hall that receives an audible send of the track.</summary>
    public static HallChannel? ActiveHall(Template template, InstrumentTrack track) =>
        track.Send is { Level.Value: > 0 } ? Hall(template, track) : null;

    /// <summary>
    /// Routes all tracks to the group of their instrument family. A hall of the template that belongs to the group is reused.
    /// </summary>
    public static (Template Template, int Unrouted) RouteByFamily(Template template, AutomaticRouting routing)
    {
        if (routing == AutomaticRouting.None || template.Tracks.Count == 0)
            return (template, 0);
        var editor = new TemplateEditor(template);
        var unknown = editor.ApplyRouting(template.Tracks.Select(track => track.Id), null,
            routing == AutomaticRouting.Groups ? new HallChoice.None() : new HallChoice.PerGroup(), DefaultHallLevel);
        return (editor.Current, unknown.Count);
    }

    public static double ToDecibels(decimal level) => 20 * Math.Log10((double)level);

    internal static HallChannel NewHall(string id, string group) => new(id, $"{Shorten(group, MaxNameLength - 5)} Hall", CubaseHallPrograms.Default);

    internal static string Shorten(string name, int length) => name.Length <= length ? name : name[..length].TrimEnd();

    // Saved versions can be restored, so their tracks count as well.
    internal static IEnumerable<InstrumentTrack> AllTracks(Template template) => template.Tracks.Concat(
        template.Production?.Variants.SelectMany(variant => variant.Revisions).SelectMany(revision => revision.Tracks) ?? []);

    internal static void ValidateName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > MaxNameLength || name != name.Trim() || name.Any(char.IsControl))
            throw new InvalidDataException($"Channel names need 1 to {MaxNameLength} characters.");
    }

    internal static void ValidateGroups(IReadOnlyList<GroupChannel> groups)
    {
        foreach (var group in groups)
        {
            ValidateName(group.Name);
            group.Inserts.Validate();
        }
        if (groups.DistinctBy(group => group.Name, StringComparer.Ordinal).Count() != groups.Count)
            throw new InvalidDataException("Group channels need unique names.");
    }

    internal static void ValidateHalls(IReadOnlyList<HallChannel> halls)
    {
        foreach (var hall in halls)
        {
            ValidateName(hall.Name);
            if (string.IsNullOrWhiteSpace(hall.Id) || !CubaseHallPrograms.Names.Contains(hall.Program))
                throw new InvalidDataException($"Invalid hall channel {hall.Name}.");
            hall.Inserts?.Validate(InsertChain.MaxHallEffects);
        }
        if (halls.DistinctBy(hall => hall.Id).Count() != halls.Count
            || halls.DistinctBy(hall => hall.Name, StringComparer.OrdinalIgnoreCase).Count() != halls.Count)
            throw new InvalidDataException("Hall channels need unique names.");
    }
}
