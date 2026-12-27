// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Text.Json.Serialization;

namespace ComposerAtlas.Core;

public sealed record Template(
    string Name,
    IReadOnlyList<InstrumentInstance> Instances,
    IReadOnlyList<InstrumentTrack> Tracks,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    ProductionPlan? Production = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    ResourceBudget? Budget = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<HallChannel>? Halls = null,
    // Only groups with settings of their own are listed.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<GroupChannel>? Groups = null);

public sealed record InstrumentInstance(string Id, string PluginId);

public sealed record InstrumentTrack(
    string Id,
    string Name,
    string InstanceId,
    int MidiChannel,
    PatchReference Patch,
    Setting<string> Color,
    TrackSend? Send = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    ModuleTrackOrigin? ModuleOrigin = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    TrackProduction? Production = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    // The name of the output group. An empty name stands for the stereo output.
    Setting<string>? Group = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    TrackArticulations? Articulations = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    bool Deferred = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    NativeInstrumentSource? NativeSource = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Folder = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    Setting<InsertChain>? Inserts = null)
{
    [JsonIgnore]
    public string PatchDescription => (Folder is null ? "" : $"[{Folder}] ") + (NativeSource?.PluginName ?? Patch.RelativePath);

    // Read by screen readers.
    public override string ToString() => $"{Name}, {PatchDescription}";
}

public sealed record NativeInstrumentSource(string PluginName, string ClassId, string ArchiveEntry)
{
    [JsonIgnore]
    public string PluginId => $"vst3:{ClassId}";
}

public sealed record LibraryReference(string ManufacturerId, string LibraryId);

public sealed record PatchReference(LibraryReference Library, string RelativePath);

// The target is the ID of a hall channel. Level is a fraction from 0 to 1.
public sealed record TrackSend(string TargetId, Setting<decimal> Level);

public sealed record Setting<T>(T Value, SettingMode Mode);

public enum SettingMode
{
    Inherited,
    Individual,
    Locked
}
