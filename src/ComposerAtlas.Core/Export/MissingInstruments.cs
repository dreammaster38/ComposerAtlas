// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

namespace ComposerAtlas.Core.Export;

/// <summary>Tracks that only name an instrument. Cubase needs its state to create the track on import.</summary>
public static class MissingInstruments
{
    /// <summary>Exported tracks without an instrument state.</summary>
    public static InstrumentTrack[] Find(Template template) => ProductionProfiles.ForExport(template).Tracks.Where(IsMissing).ToArray();

    internal static bool IsMissing(InstrumentTrack track) => track.NativeSource is null
        && (track.Patch.Library == RetrologueCatalog.Library || KontaktCatalog.IsPatch(track.Patch) || SpitfireCatalog.IsPatch(track.Patch)
            || PluginAtlasInventory.IsDiscovered(track.Patch) || OpusCatalog.IsPlayPatch(track.Patch));

    /// <summary>Adds the loaded instruments by track ID. Other settings and tracks without a loaded instrument stay as they are.</summary>
    public static Template Apply(Template template, IReadOnlyDictionary<string, SavedVst3Preset> loaded)
    {
        var instances = template.Instances.ToList();
        var tracks = template.Tracks.Select(track =>
        {
            if (!IsMissing(track) || !loaded.TryGetValue(track.Id, out var preset))
                return track;
            // The archive needs one instance per track.
            var instance = new InstrumentInstance(Guid.NewGuid().ToString("N"), preset.Instrument.PluginId);
            instances.Add(instance);
            return track with
            {
                InstanceId = instance.Id, NativeSource = preset.Instrument,
                // The channel of a Kontakt track belongs to the shared Kontakt setup. The loaded patch has its own.
                MidiChannel = KontaktCatalog.IsPatch(track.Patch) ? preset.MidiChannel : track.MidiChannel
            };
        }).ToArray();
        var used = tracks.Select(track => track.InstanceId).ToHashSet(StringComparer.Ordinal);
        return template with { Tracks = tracks, Instances = instances.Where(instance => used.Contains(instance.Id)).ToArray() };
    }
}
