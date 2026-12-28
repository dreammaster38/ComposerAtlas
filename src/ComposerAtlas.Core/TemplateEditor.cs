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
    private readonly Stack<Template> undo = new();
    private readonly Stack<Template> redo = new();

    public TemplateEditor(Template initial) => Current = initial;

    public Template Current { get; private set; }
    /// <summary>Sees the current and the changed template before each change. An exception rejects the change and keeps the template as it is.</summary>
    public Action<Template, Template>? BeforeChange { get; init; }
    public bool CanUndo => undo.Count != 0;
    public bool CanRedo => redo.Count != 0;

    public string AddOpusTrack(CatalogPatch patch) => AddInstrumentTrack(patch);

    public string AddInstrumentTrack(CatalogPatch patch, int midiChannel = 1)
    {
        var plugin = PluginAtlasInventory.IsDiscovered(patch.Reference) ? PluginAtlasInventory.PluginId(patch.Reference)
            : KontaktCatalog.IsPatch(patch.Reference) ? KontaktCatalog.PluginId
            : SpitfireCatalog.FindPlugin(patch.Reference) is { } spitfire ? $"vst3:{spitfire.ClassId}"
            : patch.Reference.Library == RetrologueCatalog.Library ? RetrologueCatalog.PluginId : "eastwest.opus";
        ArgumentOutOfRangeException.ThrowIfLessThan(midiChannel, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(midiChannel, 16);
        return AddInstrumentTrack(patch.Name, patch.Reference, plugin, midiChannel, null);
    }

    public string AddSavedVst3Preset(SavedVst3Preset preset) =>
        AddInstrumentTrack(preset.Name, preset.Reference, preset.Instrument.PluginId, preset.MidiChannel, preset.Instrument);

    private string AddInstrumentTrack(string name, PatchReference reference, string plugin, int midiChannel, NativeInstrumentSource? source)
    {
        var instance = new InstrumentInstance(Guid.NewGuid().ToString("N"), plugin);
        var track = new InstrumentTrack(Guid.NewGuid().ToString("N"), name, instance.Id, midiChannel, reference,
            new Setting<string>("#4E79A7", SettingMode.Inherited), NativeSource: source,
            Inserts: source is null ? null : Export.CubaseInserts.Read(source));
        Commit(Current with { Instances = [.. Current.Instances, instance], Tracks = [.. Current.Tracks, track] });
        return track.Id;
    }

    public void AppendTracks(Template source)
    {
        if (source.Tracks.Count != 0)
            Commit(Current with { Instances = [.. Current.Instances, .. source.Instances], Tracks = [.. Current.Tracks, .. source.Tracks],
                Halls = MergeHalls(source.Tracks, TrackRouting.Halls(source)),
                Groups = MergeGroups(source.Tracks, source.Groups) });
    }

    public void UpdateTrack(string trackId, string name, int midiChannel, Setting<string> color, TrackProduction? production = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfLessThan(midiChannel, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(midiChannel, 16);
        var track = Current.Tracks.Single(item => item.Id == trackId);
        if (track.Color.Mode == SettingMode.Locked && color != track.Color)
            throw new InvalidOperationException("Unlock the track color before changing it.");
        if (production is not null && track.Production?.Inclusion is { Mode: SettingMode.Locked } locked
            && production.Inclusion != locked)
            throw new InvalidOperationException("Unlock the track inclusion before changing it.");
        Replace(track, track with { Name = name.Trim(), MidiChannel = midiChannel, Color = color,
            Production = production ?? track.Production });
    }

    public void UnlockColor(string trackId)
    {
        var track = Current.Tracks.Single(item => item.Id == trackId);
        if (track.Color.Mode == SettingMode.Locked)
            Replace(track, track with { Color = track.Color with { Mode = SettingMode.Individual } });
    }

    public void RemoveTracks(IEnumerable<string> trackIds)
    {
        var ids = trackIds.ToHashSet(StringComparer.Ordinal);
        var removedInstances = Current.Tracks.Where(track => ids.Contains(track.Id)).Select(track => track.InstanceId).ToHashSet();
        if (removedInstances.Count == 0)
            return;

        var tracks = Current.Tracks.Where(track => !ids.Contains(track.Id)).ToArray();
        var remainingInstances = tracks.Select(track => track.InstanceId).ToHashSet();
        Commit(Current with
        {
            Tracks = tracks,
            Instances = Current.Instances.Where(instance =>
                !removedInstances.Contains(instance.Id) || remainingInstances.Contains(instance.Id)).ToArray()
        });
    }

    public bool Undo()
    {
        if (!undo.TryPop(out var previous))
            return false;
        redo.Push(Current);
        Current = previous;
        return true;
    }

    public bool Redo()
    {
        if (!redo.TryPop(out var next))
            return false;
        undo.Push(Current);
        Current = next;
        return true;
    }

    private void Replace(InstrumentTrack oldTrack, InstrumentTrack newTrack)
    {
        if (oldTrack != newTrack)
            Commit(Current with { Tracks = Current.Tracks.Select(track => track.Id == oldTrack.Id ? newTrack : track).ToArray() });
    }

    private void Commit(Template next)
    {
        BeforeChange?.Invoke(Current, next);
        undo.Push(Current);
        Current = next;
        redo.Clear();
    }
}
