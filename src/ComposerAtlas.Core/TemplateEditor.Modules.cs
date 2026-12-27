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
    public TemplateModule CaptureModule(string name, IEnumerable<string> selectedTrackIds, TemplateModule? previous = null)
    {
        var selection = selectedTrackIds.ToHashSet(StringComparer.Ordinal);
        var tracks = Current.Tracks.Where(track => selection.Contains(track.Id)).Select(track =>
        {
            if (Current.Instances.Single(instance => instance.Id == track.InstanceId).PluginId != "eastwest.opus")
                throw new InvalidDataException("Only Opus tracks can be saved as modules.");
            var sourceId = previous is not null && track.ModuleOrigin is { } origin && origin.ModuleId == previous.Id
                ? origin.SourceTrackId : track.Id;
            return track with { Id = sourceId, InstanceId = sourceId, ModuleOrigin = null };
        }).ToArray();

        var module = new TemplateModule(previous?.Id ?? NewId(), name, checked((previous?.Version ?? 0) + 1), tracks,
            UsedHalls(tracks, TrackRouting.Halls(Current)), UsedGroups(tracks, Current.Groups));
        TemplateModuleFile.Validate(module);
        return module;
    }

    public string InsertModule(TemplateModule module)
    {
        TemplateModuleFile.Validate(module);
        var placement = NewId();
        var copies = module.Tracks.Select(source => CopyModuleTrack(source, module, placement)).ToArray();
        AppendTracks(new Template(module.Name, copies.Select(item => item.Instance).ToArray(),
            copies.Select(item => item.Track).ToArray(), Halls: module.Halls, Groups: module.Groups));
        return copies[0].Track.Id;
    }

    public ModuleUpdate PreviewModuleUpdate(string trackId, TemplateModule module)
    {
        TemplateModuleFile.Validate(module);
        var selected = Current.Tracks.Single(track => track.Id == trackId);
        if (selected.ModuleOrigin is not { } origin || origin.ModuleId != module.Id)
            throw new InvalidDataException("Select a track that was inserted from this module.");

        var placed = PlacementTracks(origin.PlacementId).ToDictionary(track => track.ModuleOrigin!.SourceTrackId);
        if (placed.Values.Any(track => track.ModuleOrigin!.Version > module.Version))
            throw new InvalidDataException("This template already contains a newer version of the module.");

        var changes = new List<ModuleChange>();
        foreach (var source in module.Tracks)
        {
            if (placed.TryGetValue(source.Id, out var track))
                CompareModuleTrack(changes, track, source);
            else
                changes.Add(new(source.Id, source.Name, ModuleField.NewTrack, null, source.Name, ModuleChangeMode.Addition));
        }
        return new ModuleUpdate(Current, module, origin.PlacementId, changes.AsReadOnly());
    }

    public void ApplyModuleUpdate(ModuleUpdate update, IEnumerable<ModuleChange> selectedChanges)
    {
        if (!ReferenceEquals(Current, update.Original))
            throw new InvalidOperationException("The template changed. Open the module preview again.");

        var selected = selectedChanges.ToHashSet();
        var changes = update.Changes.Where(change => change.Mode == ModuleChangeMode.Inherited
            || change.Mode != ModuleChangeMode.Locked && selected.Contains(change)).ToLookup(change => change.TrackId);
        var placed = PlacementTracks(update.PlacementId).ToDictionary(track => track.ModuleOrigin!.SourceTrackId);
        var tracks = Current.Tracks.ToList();
        var instances = Current.Instances.ToList();
        foreach (var source in update.Module.Tracks)
        {
            if (placed.TryGetValue(source.Id, out var track))
            {
                var result = track;
                foreach (var change in changes[track.Id])
                    result = ApplyValue(result, source, change.Field);
                tracks[tracks.IndexOf(track)] = result with
                {
                    ModuleOrigin = Origin(source, update.Module, update.PlacementId)
                };
            }
            else if (changes[source.Id].Any(change => change.Field == ModuleField.NewTrack))
            {
                var copy = CopyModuleTrack(source, update.Module, update.PlacementId);
                instances.Add(copy.Instance);
                tracks.Add(copy.Track);
            }
        }

        if (!tracks.SequenceEqual(Current.Tracks))
            Commit(Current with { Tracks = tracks.ToArray(), Instances = instances.ToArray(),
                Halls = MergeHalls(tracks, TrackRouting.Halls(new("", [], update.Module.Tracks, Halls: update.Module.Halls))),
                Groups = MergeGroups(tracks, update.Module.Groups) });
    }

    private IEnumerable<InstrumentTrack> PlacementTracks(string placementId) =>
        Current.Tracks.Where(track => track.ModuleOrigin?.PlacementId == placementId);

    private static void CompareModuleTrack(List<ModuleChange> changes, InstrumentTrack track, InstrumentTrack source)
    {
        var baseline = track.ModuleOrigin!.Baseline;
        Compare(ModuleField.Name, track.Name, source.Name, LocalMode(track.Name != baseline.Name));
        Compare(ModuleField.MidiChannel, track.MidiChannel, source.MidiChannel, LocalMode(track.MidiChannel != baseline.MidiChannel));
        Compare(ModuleField.Patch, track.Patch, source.Patch, LocalMode(track.Patch != baseline.Patch));
        Compare(ModuleField.Color, track.Color, source.Color, ChangeMode(track.Color.Mode));
        Compare(ModuleField.Send, track.Send, source.Send, track.Send is { } send
            ? ChangeMode(send.Level.Mode) : LocalMode(baseline.Send is not null));
        var role = track.Production?.Role ?? ProductionRole.Core;
        Compare(ModuleField.ProductionRole, role, source.Production?.Role ?? ProductionRole.Core,
            LocalMode(role != (baseline.Production?.Role ?? ProductionRole.Core)));
        Compare(ModuleField.ProductionInclusion, track.Production?.Inclusion, source.Production?.Inclusion,
            ChangeMode(track.Production?.Inclusion?.Mode ?? SettingMode.Inherited));
        Compare(ModuleField.Group, track.Group, source.Group,
            ChangeMode(track.Group?.Mode ?? SettingMode.Inherited));
        Compare(ModuleField.Articulations, track.Articulations, source.Articulations, LocalMode(track.Articulations != baseline.Articulations));
        Compare(ModuleField.Inserts, track.Inserts, source.Inserts, track.Inserts is { } inserts
            ? ChangeMode(inserts.Mode) : LocalMode(baseline.Inserts is not null));

        void Compare<T>(ModuleField field, T current, T proposed, ModuleChangeMode mode)
        {
            if (!EqualityComparer<T>.Default.Equals(current, proposed))
                changes.Add(new(track.Id, track.Name, field, current, proposed, mode));
        }
    }

    private static ModuleChangeMode LocalMode(bool edited) =>
        edited ? ModuleChangeMode.Individual : ModuleChangeMode.Inherited;

    private static ModuleChangeMode ChangeMode(SettingMode mode) => mode switch
    {
        SettingMode.Individual => ModuleChangeMode.Individual,
        SettingMode.Locked => ModuleChangeMode.Locked,
        _ => ModuleChangeMode.Inherited
    };

    private static InstrumentTrack ApplyValue(InstrumentTrack track, InstrumentTrack source, ModuleField field) => field switch
    {
        ModuleField.Name => track with { Name = source.Name },
        ModuleField.MidiChannel => track with { MidiChannel = source.MidiChannel },
        ModuleField.Patch => track with { Patch = source.Patch },
        ModuleField.Color => track with { Color = source.Color },
        ModuleField.Send => track with { Send = source.Send },
        ModuleField.Group => track with { Group = source.Group },
        ModuleField.Articulations => track with { Articulations = source.Articulations },
        ModuleField.Inserts => track with { Inserts = source.Inserts },
        ModuleField.ProductionRole => track with
        {
            Production = new(source.Production?.Role ?? ProductionRole.Core, track.Production?.Inclusion)
        },
        ModuleField.ProductionInclusion => track with
        {
            Production = new(track.Production?.Role ?? ProductionRole.Core, source.Production?.Inclusion)
        },
        _ => throw new ArgumentOutOfRangeException(nameof(field))
    };

    private static (InstrumentTrack Track, InstrumentInstance Instance) CopyModuleTrack(
        InstrumentTrack source, TemplateModule module, string placement)
    {
        var instance = new InstrumentInstance(NewId(), "eastwest.opus");
        return (source with { Id = NewId(), InstanceId = instance.Id, ModuleOrigin = Origin(source, module, placement) }, instance);
    }

    private static ModuleTrackOrigin Origin(InstrumentTrack source, TemplateModule module, string placement) =>
        new(module.Id, placement, source.Id, module.Version, ModuleTrackValues.From(source));

    private static string NewId() => Guid.NewGuid().ToString("N");
}
