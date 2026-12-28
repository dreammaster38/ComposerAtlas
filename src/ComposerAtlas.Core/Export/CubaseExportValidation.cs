// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

namespace ComposerAtlas.Core.Export;

public enum CubaseExportIssueKind
{
    InvalidInstance, SharedInstance, InvalidMidiChannel, UnsupportedPatch, MissingOpusLibrary, MissingPatch,
    InvalidPatchPath, InvalidExpressionMap, MissingOpusPlugin, MissingRetrologuePlugin, MissingKontaktPlugin,
    MissingKontaktLibrary, KontaktSetupRequired, AtlasSetupRequired, OpusSetupRequired, UnverifiedVst3, MissingArticulations,
    MissingEffect, UnverifiedEffect,
    // These only concern Cubase Artist and Elements.
    InstrumentNotLoaded, ExpressionMapOmitted, MidiChannelOmitted, ReverbReplaced,
    TooManyTracks, TooManyGroups, TooManyHalls, TooManyInserts
}

public sealed record CubaseExportIssue(string TrackName, CubaseExportIssueKind Kind, string? Detail = null, int? Limit = null)
{
    public bool BlocksExport => Kind is not (CubaseExportIssueKind.MissingOpusPlugin
        or CubaseExportIssueKind.MissingRetrologuePlugin or CubaseExportIssueKind.MissingKontaktPlugin or CubaseExportIssueKind.UnverifiedVst3
        or CubaseExportIssueKind.MissingArticulations or CubaseExportIssueKind.MissingEffect or CubaseExportIssueKind.UnverifiedEffect
        or CubaseExportIssueKind.KontaktSetupRequired or CubaseExportIssueKind.AtlasSetupRequired
        or CubaseExportIssueKind.OpusSetupRequired
        or CubaseExportIssueKind.ExpressionMapOmitted or CubaseExportIssueKind.MidiChannelOmitted
        or CubaseExportIssueKind.ReverbReplaced or CubaseExportIssueKind.TooManyTracks
        or CubaseExportIssueKind.TooManyGroups or CubaseExportIssueKind.TooManyHalls or CubaseExportIssueKind.TooManyInserts);

    /// <summary>Concerns the whole template. The file is not written until it fits the edition.</summary>
    public bool ExceedsLimit => Kind is CubaseExportIssueKind.TooManyTracks or CubaseExportIssueKind.TooManyGroups
        or CubaseExportIssueKind.TooManyHalls or CubaseExportIssueKind.TooManyInserts;

    /// <summary>
    /// Whether the export has to stop for this issue. The editor already shows what the chosen edition replaces or leaves out.
    /// </summary>
    public bool NeedsConfirmation => Kind is not (CubaseExportIssueKind.UnverifiedVst3 or CubaseExportIssueKind.UnverifiedEffect
        or CubaseExportIssueKind.ReverbReplaced or CubaseExportIssueKind.ExpressionMapOmitted);
}

public sealed record CubaseExportReview(Template ReadyTemplate, IReadOnlyList<CubaseExportIssue> Issues,
    int RequestedTracks)
{
    public bool HasBlockedTracks => ReadyTemplate.Tracks.Count != RequestedTracks;
    public bool ExceedsLimits => Issues.Any(issue => issue.ExceedsLimit);
}

public static class CubaseExportValidation
{
    public static CubaseExportReview Review(Template template, IReadOnlyDictionary<LibraryReference, string>? opusLibraries, bool opusInstalled, bool retrologueInstalled,
        IReadOnlyDictionary<LibraryReference, string>? kontaktLibraries = null, bool kontaktInstalled = false, IReadOnlySet<string>? atlasClasses = null,
        IReadOnlySet<string>? effectClasses = null, CubaseExportTarget target = CubaseExportTarget.Pro)
    {
        var dawProject = target != CubaseExportTarget.Pro;
        var exportable = ProductionProfiles.ForExport(template);
        var instances = exportable.Instances.ToLookup(instance => instance.Id, StringComparer.Ordinal);
        var counts = exportable.Tracks.ToLookup(track => track.InstanceId, StringComparer.Ordinal);
        var ready = new List<InstrumentTrack>();
        var issues = new List<CubaseExportIssue>();
        foreach (var track in exportable.Tracks)
        {
            var start = issues.Count;
            var native = track.NativeSource;
            var retrologue = native is null && track.Patch.Library == RetrologueCatalog.Library;
            var kontakt = KontaktCatalog.NeedsKontaktSetup(track);
            var atlas = PluginAtlasInventory.NeedsSetup(track);
            var spitfire = native is null ? SpitfireCatalog.FindPlugin(track.Patch) : null;
            var pluginId = native?.PluginId ?? (spitfire is not null ? $"vst3:{spitfire.ClassId}" : atlas ? PluginAtlasInventory.PluginId(track.Patch)
                : kontakt ? KontaktCatalog.PluginId : retrologue ? RetrologueCatalog.PluginId : "eastwest.opus");
            if (instances[track.InstanceId].Count() != 1 || instances[track.InstanceId].Single().PluginId != pluginId)
                Add(CubaseExportIssueKind.InvalidInstance);
            else if (!retrologue && counts[track.InstanceId].Count() != 1)
                Add(CubaseExportIssueKind.SharedInstance);
            if (track.MidiChannel is < 1 or > 16)
                Add(CubaseExportIssueKind.InvalidMidiChannel);

            if (native is not null)
            {
                if (native.ClassId.Equals(OpusCatalog.OpusClassId, StringComparison.OrdinalIgnoreCase))
                    CheckInstallation(opusInstalled, CubaseExportIssueKind.MissingOpusPlugin);
                else if (native.ClassId.Equals(RetrologueCatalog.ClassId, StringComparison.OrdinalIgnoreCase))
                    CheckInstallation(retrologueInstalled, CubaseExportIssueKind.MissingRetrologuePlugin);
                else if (native.ClassId.Equals(KontaktCatalog.KontaktClassId, StringComparison.OrdinalIgnoreCase))
                    CheckInstallation(kontaktInstalled, CubaseExportIssueKind.MissingKontaktPlugin);
                else if (atlasClasses?.Contains(native.ClassId) != true)
                    Add(CubaseExportIssueKind.UnverifiedVst3, native.PluginName);
            }
            else if (atlas)
            {
                if (!dawProject)
                    Add(CubaseExportIssueKind.AtlasSetupRequired, track.Patch.RelativePath);
                if (atlasClasses?.Contains(track.Patch.Library.LibraryId) != true)
                    Add(CubaseExportIssueKind.UnverifiedVst3, track.Patch.RelativePath);
            }
            else if (spitfire is not null)
            {
                if (!dawProject)
                    Add(CubaseExportIssueKind.AtlasSetupRequired, track.Patch.RelativePath);
                if (atlasClasses?.Contains(spitfire.ClassId) != true)
                    Add(CubaseExportIssueKind.UnverifiedVst3, spitfire.Name);
            }
            else if (kontakt)
            {
                CheckInstallation(kontaktInstalled, CubaseExportIssueKind.MissingKontaktPlugin);
                if (!dawProject)
                    Add(CubaseExportIssueKind.KontaktSetupRequired);
                if (kontaktLibraries?.ContainsKey(track.Patch.Library) != true)
                    Add(CubaseExportIssueKind.MissingKontaktLibrary, track.Patch.Library.LibraryId);
                else
                    CheckPatch(() => KontaktCatalog.ResolvePatch(kontaktLibraries, track.Patch));
            }
            else if (retrologue)
            {
                CheckInstallation(retrologueInstalled, CubaseExportIssueKind.MissingRetrologuePlugin);
                CheckPatch(() => RetrologueCatalog.ResolvePreset(track.Patch.RelativePath));
            }
            else if (!OpusCatalog.IsPatch(track.Patch))
            {
                Add(CubaseExportIssueKind.UnsupportedPatch, track.Patch.RelativePath);
            }
            else
            {
                CheckInstallation(opusInstalled, CubaseExportIssueKind.MissingOpusPlugin);
                if (!dawProject && MissingInstruments.IsMissing(track))
                    Add(CubaseExportIssueKind.OpusSetupRequired, track.Patch.RelativePath);
                if (opusLibraries?.TryGetValue(track.Patch.Library, out var root) != true || !Directory.Exists(root))
                    Add(CubaseExportIssueKind.MissingOpusLibrary, track.Patch.Library.LibraryId);
                else
                    CheckPatch(() => OpusCatalog.ResolvePatch(opusLibraries, track.Patch));
            }
            // The setup package for instruments without a state builds on track archives.
            if (dawProject && MissingInstruments.IsMissing(track))
                Add(CubaseExportIssueKind.InstrumentNotLoaded, track.Patch.RelativePath);
            if (dawProject && track.MidiChannel is > 1 and <= 16)
                Add(CubaseExportIssueKind.MidiChannelOmitted, track.MidiChannel.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (dawProject && track.Articulations?.Map is { } map)
                Add(CubaseExportIssueKind.ExpressionMapOmitted, map.Name);
            try
            {
                if (!dawProject && track.Articulations?.Missing() is { Count: > 0 } missing)
                    Add(CubaseExportIssueKind.MissingArticulations, string.Join(", ", missing));
            }
            catch (Exception error) when (error is InvalidDataException or FormatException or System.Xml.XmlException)
            {
                Add(CubaseExportIssueKind.InvalidExpressionMap, track.Articulations?.Map?.Name);
            }
            if (!issues.Skip(start).Any(issue => issue.BlocksExport))
                ready.Add(track);

            void CheckInstallation(bool installed, CubaseExportIssueKind kind)
            {
                if (!installed)
                    Add(kind);
            }

            void CheckPatch(Func<string?> resolve)
            {
                try { _ = resolve(); }
                catch (FileNotFoundException) { Add(CubaseExportIssueKind.MissingPatch, track.Patch.RelativePath); }
                catch (Exception error) when (error is InvalidDataException or ArgumentException or NotSupportedException)
                {
                    Add(CubaseExportIssueKind.InvalidPatchPath, track.Patch.RelativePath);
                }
            }

            void Add(CubaseExportIssueKind kind, string? detail = null) => issues.Add(new(track.Name, kind, detail));
        }

        var ids = ready.Select(track => track.InstanceId).ToHashSet(StringComparer.Ordinal);
        var result = exportable with { Tracks = ready.AsReadOnly(), Instances = exportable.Instances
            .Where(instance => ids.Contains(instance.Id)).ToArray() };
        foreach (var (channel, inserts) in MissingEffects.Channels(result))
            foreach (var effect in inserts.Effects)
                if (effect.State is null)
                    issues.Add(new(channel, CubaseExportIssueKind.MissingEffect, effect.PluginName));
                else if (effectClasses?.Contains(effect.ClassId) != true)
                    issues.Add(new(channel, CubaseExportIssueKind.UnverifiedEffect, effect.PluginName));
        if (dawProject)
        {
            foreach (var hall in result.Tracks.Select(track => TrackRouting.ActiveHall(result, track)).OfType<HallChannel>().DistinctBy(hall => hall.Id))
                issues.Add(new(hall.Name, CubaseExportIssueKind.ReverbReplaced, hall.Program));
        }
        issues.AddRange(CubaseChannelUsage.OfExported(result).Exceeded(CubaseLimits.For(target), template.Name));
        return new(result, issues.AsReadOnly(), exportable.Tracks.Count);
    }
}
