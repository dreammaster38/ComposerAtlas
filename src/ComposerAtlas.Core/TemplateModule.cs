using System.Text.Json.Serialization;

namespace ComposerAtlas.Core;

public sealed record TemplateModule(string Id, string Name, int Version, IReadOnlyList<InstrumentTrack> Tracks,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<HallChannel>? Halls = null);

public sealed record ModuleTrackOrigin(
    string ModuleId, string PlacementId, string SourceTrackId, int Version, ModuleTrackValues Baseline);

public sealed record ModuleTrackValues(string Name, int MidiChannel, PatchReference Patch, Setting<string> Color, TrackSend? Send,
    TrackProduction? Production = null, Setting<string>? Group = null, TrackArticulations? Articulations = null)
{
    internal static ModuleTrackValues From(InstrumentTrack track) =>
        new(track.Name, track.MidiChannel, track.Patch, track.Color, track.Send, track.Production, track.Group, track.Articulations);
}

public enum ModuleField { Name, MidiChannel, Patch, Color, Send, ProductionRole, ProductionInclusion, Group, Articulations, NewTrack }

public enum ModuleChangeMode { Inherited, Individual, Locked, Addition }

public sealed record ModuleChange(string TrackId, string TrackName, ModuleField Field,
    object? CurrentValue, object? ProposedValue, ModuleChangeMode Mode);

public sealed class ModuleUpdate
{
    internal ModuleUpdate(Template original, TemplateModule module, string placementId,
        IReadOnlyList<ModuleChange> changes)
    {
        Original = original;
        Module = module;
        PlacementId = placementId;
        Changes = changes;
    }

    internal Template Original { get; }
    internal TemplateModule Module { get; }
    internal string PlacementId { get; }
    public IReadOnlyList<ModuleChange> Changes { get; }
}
