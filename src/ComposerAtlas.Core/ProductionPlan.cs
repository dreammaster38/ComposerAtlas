// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

namespace ComposerAtlas.Core;

public enum ProductionProfile { Sketching, Composing, Orchestration, Mixing, LowMemory }

public enum ProductionRole { Core, Ensemble, Detail }

public sealed record TrackProduction(ProductionRole Role, Setting<bool>? Inclusion = null);

public sealed record ProductionPlan(string ActiveVariantId, ProductionProfile Profile, IReadOnlyList<ProductionVariant> Variants);

public sealed record ProductionVariant(string Id, string? Name, IReadOnlyList<ProductionRevision> Revisions);

public sealed record ProductionRevision(string Id, string? Label, DateTimeOffset SavedAt, ProductionProfile Profile,
    IReadOnlyList<InstrumentInstance> Instances, IReadOnlyList<InstrumentTrack> Tracks);

public static class ProductionProfiles
{
    public static ProductionProfile ActiveProfile(Template template) => template.Production?.Profile ?? ProductionProfile.Composing;

    public static bool Includes(InstrumentTrack track, ProductionProfile profile) =>
        track.Production?.Inclusion is { Mode: not SettingMode.Inherited } own
            ? own.Value : IncludesByRole(track.Production?.Role ?? ProductionRole.Core, profile);

    public static bool IncludesByRole(ProductionRole role, ProductionProfile profile) => profile switch
    {
        ProductionProfile.Sketching => role == ProductionRole.Core,
        ProductionProfile.Composing => role != ProductionRole.Detail,
        ProductionProfile.LowMemory => false,
        _ => true
    };

    internal static Template ForExport(Template template)
    {
        var tracks = ResourcePlanning.LoadableTracks(template).ToArray();
        var instanceIds = tracks.Select(track => track.InstanceId).ToHashSet(StringComparer.Ordinal);
        return template with
        {
            Tracks = tracks,
            Instances = template.Instances.Where(instance => instanceIds.Contains(instance.Id)).ToArray()
        };
    }
}
