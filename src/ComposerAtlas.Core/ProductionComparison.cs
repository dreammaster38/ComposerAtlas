// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

namespace ComposerAtlas.Core;

public enum ProductionField
{
    Profile, Track, TrackOrder, Name, MidiChannel, Patch, Instance, Plugin, Color, Send, Role, Inclusion, ModuleVersion,
    Group, Articulations, Inserts, Deferred
}

public sealed record ProductionDifference(string Subject, ProductionField Field, object? Left, object? Right);

public sealed record ProductionInclusion(bool Included, SettingMode Mode);

public static class ProductionComparison
{
    public static IReadOnlyList<ProductionDifference> Compare(ProductionRevision left, ProductionRevision right)
    {
        var differences = new List<ProductionDifference>();
        CompareValue("", ProductionField.Profile, left.Profile, right.Profile);
        var leftTracks = left.Tracks.Select((track, index) => (track, index)).ToDictionary(item => item.track.Id);
        var rightTracks = right.Tracks.Select((track, index) => (track, index)).ToDictionary(item => item.track.Id);
        foreach (var id in leftTracks.Keys.Union(rightTracks.Keys))
        {
            leftTracks.TryGetValue(id, out var a);
            rightTracks.TryGetValue(id, out var b);
            if (a.track is null || b.track is null)
            {
                differences.Add(new("", ProductionField.Track, a.track?.Name, b.track?.Name));
                continue;
            }

            var subject = a.track.Name;
            CompareValue(subject, ProductionField.TrackOrder, a.index + 1, b.index + 1);
            CompareValue(subject, ProductionField.Name, a.track.Name, b.track.Name);
            CompareValue(subject, ProductionField.MidiChannel, a.track.MidiChannel, b.track.MidiChannel);
            CompareValue(subject, ProductionField.Patch, a.track.Patch, b.track.Patch);
            CompareValue(subject, ProductionField.Instance, a.track.InstanceId, b.track.InstanceId);
            CompareValue(subject, ProductionField.Color, a.track.Color, b.track.Color);
            CompareValue(subject, ProductionField.Send, a.track.Send, b.track.Send);
            CompareValue(subject, ProductionField.Group, a.track.Group, b.track.Group);
            CompareValue(subject, ProductionField.Articulations, a.track.Articulations, b.track.Articulations);
            CompareValue(subject, ProductionField.Inserts, a.track.Inserts, b.track.Inserts);
            CompareValue(subject, ProductionField.Deferred, a.track.Deferred, b.track.Deferred);
            CompareValue(subject, ProductionField.Role, a.track.Production?.Role ?? ProductionRole.Core,
                b.track.Production?.Role ?? ProductionRole.Core);
            CompareValue(subject, ProductionField.Inclusion, Inclusion(a.track, left.Profile), Inclusion(b.track, right.Profile));
            CompareValue(subject, ProductionField.ModuleVersion, a.track.ModuleOrigin?.Version, b.track.ModuleOrigin?.Version);
        }

        var leftInstances = left.Instances.ToDictionary(instance => instance.Id);
        var rightInstances = right.Instances.ToDictionary(instance => instance.Id);
        foreach (var id in leftInstances.Keys.Union(rightInstances.Keys))
        {
            leftInstances.TryGetValue(id, out var a);
            rightInstances.TryGetValue(id, out var b);
            var subject = left.Tracks.FirstOrDefault(track => track.InstanceId == id)?.Name
                ?? right.Tracks.FirstOrDefault(track => track.InstanceId == id)?.Name ?? id;
            CompareValue(subject, ProductionField.Plugin, a?.PluginId, b?.PluginId);
        }
        return differences.AsReadOnly();

        void CompareValue<T>(string subject, ProductionField field, T oldValue, T newValue)
        {
            if (!EqualityComparer<T>.Default.Equals(oldValue, newValue))
                differences.Add(new(subject, field, oldValue, newValue));
        }
    }

    private static ProductionInclusion Inclusion(InstrumentTrack track, ProductionProfile profile) =>
        new(ProductionProfiles.Includes(track, profile), track.Production?.Inclusion?.Mode ?? SettingMode.Inherited);
}
