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
    MissingNucleusLibrary, NucleusSetupRequired, AtlasSetupRequired, UnverifiedVst3, MissingArticulations,
    MissingEffect, UnverifiedEffect,
    // These only concern Cubase Artist.
    InstrumentNotLoaded, ExpressionMapOmitted, MidiChannelOmitted, ReverbReplaced, TooManyGroups
}

public sealed record CubaseExportIssue(string TrackName, CubaseExportIssueKind Kind, string? Detail = null)
{
    public bool BlocksExport => Kind is not (CubaseExportIssueKind.MissingOpusPlugin
        or CubaseExportIssueKind.MissingRetrologuePlugin or CubaseExportIssueKind.MissingKontaktPlugin or CubaseExportIssueKind.UnverifiedVst3
        or CubaseExportIssueKind.MissingArticulations or CubaseExportIssueKind.MissingEffect or CubaseExportIssueKind.UnverifiedEffect
        or CubaseExportIssueKind.NucleusSetupRequired or CubaseExportIssueKind.AtlasSetupRequired
        or CubaseExportIssueKind.ExpressionMapOmitted or CubaseExportIssueKind.MidiChannelOmitted
        or CubaseExportIssueKind.ReverbReplaced or CubaseExportIssueKind.TooManyGroups);
}

public sealed record CubaseExportReview(Template ReadyTemplate, IReadOnlyList<CubaseExportIssue> Issues,
    int RequestedTracks, string? OpusLibraryRoot)
{
    public bool HasBlockedTracks => ReadyTemplate.Tracks.Count != RequestedTracks;
}

public static class CubaseExportValidation
{
    public static CubaseExportReview Review(Template template, string? opusLibraryRoot, bool opusInstalled, bool retrologueInstalled,
        string? nucleusLibraryRoot = null, bool kontaktInstalled = false, IReadOnlySet<string>? atlasClasses = null,
        IReadOnlySet<string>? effectClasses = null, CubaseExportTarget target = CubaseExportTarget.Pro)
    {
        var artist = target == CubaseExportTarget.Artist;
        var exportable = ProductionProfiles.ForExport(template);
        var instances = exportable.Instances.ToLookup(instance => instance.Id, StringComparer.Ordinal);
        var counts = exportable.Tracks.ToLookup(track => track.InstanceId, StringComparer.Ordinal);
        var ready = new List<InstrumentTrack>();
        var issues = new List<CubaseExportIssue>();
        var root = opusLibraryRoot is null ? null : Path.Combine(opusLibraryRoot, OpusCatalog.InstrumentFolder);
        foreach (var track in exportable.Tracks)
        {
            var start = issues.Count;
            var native = track.NativeSource;
            var retrologue = native is null && track.Patch.Library == RetrologueCatalog.Library;
            var nucleus = NucleusCatalog.NeedsKontaktSetup(track);
            var atlas = PluginAtlasInventory.NeedsSetup(track);
            var pluginId = native?.PluginId ?? (atlas ? PluginAtlasInventory.PluginId(track.Patch)
                : nucleus ? NucleusCatalog.PluginId : retrologue ? RetrologueCatalog.PluginId : "eastwest.opus");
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
                else if (native.ClassId.Equals(NucleusCatalog.KontaktClassId, StringComparison.OrdinalIgnoreCase))
                    CheckInstallation(kontaktInstalled, CubaseExportIssueKind.MissingKontaktPlugin);
                else if (atlasClasses?.Contains(native.ClassId) != true)
                    Add(CubaseExportIssueKind.UnverifiedVst3, native.PluginName);
            }
            else if (atlas)
            {
                if (!artist)
                    Add(CubaseExportIssueKind.AtlasSetupRequired, track.Patch.RelativePath);
                if (atlasClasses?.Contains(track.Patch.Library.LibraryId) != true)
                    Add(CubaseExportIssueKind.UnverifiedVst3, track.Patch.RelativePath);
            }
            else if (nucleus)
            {
                CheckInstallation(kontaktInstalled, CubaseExportIssueKind.MissingKontaktPlugin);
                if (!artist)
                    Add(CubaseExportIssueKind.NucleusSetupRequired);
                if (nucleusLibraryRoot is null)
                    Add(CubaseExportIssueKind.MissingNucleusLibrary);
                else
                    CheckPatch(() => NucleusCatalog.ResolvePatch(nucleusLibraryRoot, track.Patch.RelativePath));
            }
            else if (retrologue)
            {
                CheckInstallation(retrologueInstalled, CubaseExportIssueKind.MissingRetrologuePlugin);
                CheckPatch(() => RetrologueCatalog.ResolvePreset(track.Patch.RelativePath));
            }
            else if (track.Patch.Library != OpusCatalog.Library)
            {
                Add(CubaseExportIssueKind.UnsupportedPatch, track.Patch.RelativePath);
            }
            else
            {
                CheckInstallation(opusInstalled, CubaseExportIssueKind.MissingOpusPlugin);
                if (root is null || !Directory.Exists(root))
                    Add(CubaseExportIssueKind.MissingOpusLibrary);
                else
                    CheckPatch(() => CubaseArchiveExporter.ResolvePatch(root, track.Patch.RelativePath));
            }
            // The setup package for instruments without a state builds on track archives.
            if (artist && MissingInstruments.IsMissing(track))
                Add(CubaseExportIssueKind.InstrumentNotLoaded, track.Patch.RelativePath);
            if (artist && track.MidiChannel is > 1 and <= 16)
                Add(CubaseExportIssueKind.MidiChannelOmitted, track.MidiChannel.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (artist && track.Articulations?.Map is { } map)
                Add(CubaseExportIssueKind.ExpressionMapOmitted, map.Name);
            try
            {
                if (!artist && track.Articulations?.Missing() is { Count: > 0 } missing)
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
        if (artist)
        {
            foreach (var hall in result.Tracks.Select(track => TrackRouting.ActiveHall(result, track)).OfType<HallChannel>().DistinctBy(hall => hall.Id))
                issues.Add(new(hall.Name, CubaseExportIssueKind.ReverbReplaced, hall.Program));
            var groups = result.Tracks.Select(TrackRouting.GroupName).OfType<string>().Distinct(StringComparer.Ordinal).Count();
            if (groups > CubaseDawProjectExporter.MaxArtistGroups)
                issues.Add(new(template.Name, CubaseExportIssueKind.TooManyGroups, groups.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }
        return new(result, issues.AsReadOnly(), exportable.Tracks.Count, opusLibraryRoot);
    }
}
