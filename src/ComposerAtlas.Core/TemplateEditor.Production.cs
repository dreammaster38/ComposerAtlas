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
    public ProductionRevision WorkingRevision() => Capture(Current, "", null);

    public void SaveProductionCheckpoint(string? label = null)
    {
        var plan = PlanFor(Current);
        var head = ActiveVariant(plan).Revisions.LastOrDefault();
        if (head is not null && SameState(head, WorkingRevision()) && string.IsNullOrWhiteSpace(label))
            return;
        Commit(Current with { Production = AddRevision(plan, Capture(Current, NewId(), label?.Trim())) });
    }

    public void SaveProductionCheckpointIfStarted()
    {
        if (Current.Production is not null)
            SaveProductionCheckpoint();
    }

    public void CreateProductionVariant(string name, ProductionProfile profile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!Enum.IsDefined(profile))
            throw new ArgumentOutOfRangeException(nameof(profile));
        var plan = SaveWorkingRevision(PlanFor(Current));
        var variant = new ProductionVariant(NewId(), name.Trim(), [Capture(Current, NewId(), null) with { Profile = profile }]);
        Commit(Current with { Production = new ProductionPlan(variant.Id, profile, [.. plan.Variants, variant]) });
    }

    public void RestoreProductionRevision(string variantId, string revisionId)
    {
        var plan = Current.Production ?? throw new InvalidOperationException("This template has no saved variants.");
        var target = plan.Variants.Single(variant => variant.Id == variantId);
        var revision = target.Revisions.Single(item => item.Id == revisionId);
        var working = WorkingRevision();
        if (variantId == plan.ActiveVariantId && SameState(revision, working))
            return;

        var checkpointed = SaveWorkingRevision(plan);
        if (variantId == plan.ActiveVariantId)
            CheckRestoreLocks(working, revision);
        else
            CheckRestoreLocks(target.Revisions[^1], revision);

        var activated = checkpointed with { ActiveVariantId = target.Id, Profile = revision.Profile };
        if (revision.Id != ActiveVariant(activated).Revisions[^1].Id)
            activated = AddRevision(activated, revision with { Id = NewId(), Label = null, SavedAt = DateTimeOffset.UtcNow });
        Commit(Current with { Tracks = revision.Tracks, Instances = revision.Instances, Production = activated });
    }

    public int AddMissingProductionTracks(IEnumerable<string> variantIds)
    {
        var plan = Current.Production ?? throw new InvalidOperationException("This template has no saved variants.");
        var targetIds = variantIds.ToHashSet(StringComparer.Ordinal);
        var count = 0;
        foreach (var variant in plan.Variants.Where(item => item.Id != plan.ActiveVariantId && targetIds.Contains(item.Id)))
        {
            var updated = AddMissingTracks(variant, Current);
            if (updated != variant)
            {
                count += updated.Revisions[^1].Tracks.Count - variant.Revisions[^1].Tracks.Count;
                plan = ReplaceVariant(plan, updated);
            }
        }
        if (count != 0)
            Commit(Current with { Production = plan });
        return count;
    }

    private static ProductionVariant AddMissingTracks(ProductionVariant variant, Template current)
    {
        var head = variant.Revisions[^1];
        var existing = head.Tracks.Select(track => track.Id).ToHashSet(StringComparer.Ordinal);
        var additions = current.Tracks.Where(track => !existing.Contains(track.Id)).ToArray();
        if (additions.Length == 0)
            return variant;

        var instanceIds = additions.Select(track => track.InstanceId).ToHashSet(StringComparer.Ordinal);
        var instances = head.Instances.ToDictionary(instance => instance.Id, StringComparer.Ordinal);
        foreach (var instance in current.Instances.Where(instance => instanceIds.Contains(instance.Id)))
        {
            if (instances.TryGetValue(instance.Id, out var previous) && previous != instance)
                throw new InvalidDataException("An instrument instance differs between the two variants.");
            instances[instance.Id] = instance;
        }

        var revision = new ProductionRevision(NewId(), null, DateTimeOffset.UtcNow, head.Profile,
            instances.Values.ToArray(), [.. head.Tracks, .. additions]);
        return variant with { Revisions = [.. variant.Revisions, revision] };
    }

    public void UnlockProductionInclusion(string trackId)
    {
        var track = Current.Tracks.Single(item => item.Id == trackId);
        if (track.Production is { Inclusion: { Mode: SettingMode.Locked } inclusion } production)
            Replace(track, track with { Production = production with { Inclusion = inclusion with { Mode = SettingMode.Individual } } });
    }

    private ProductionPlan SaveWorkingRevision(ProductionPlan plan)
    {
        var working = WorkingRevision();
        var head = ActiveVariant(plan).Revisions.LastOrDefault();
        return head is not null && SameState(head, working) ? plan : AddRevision(plan, working with { Id = NewId() });
    }

    private static ProductionPlan PlanFor(Template template)
    {
        if (template.Production is { } plan)
            return plan;
        var variant = new ProductionVariant(NewId(), null, []);
        return new ProductionPlan(variant.Id, ProductionProfile.Composing, [variant]);
    }

    private static ProductionRevision Capture(Template template, string id, string? label) =>
        new(id, label, DateTimeOffset.UtcNow, ProductionProfiles.ActiveProfile(template),
            template.Instances.ToArray(), template.Tracks.ToArray());

    private static bool SameState(ProductionRevision left, ProductionRevision right) =>
        left.Profile == right.Profile && left.Tracks.SequenceEqual(right.Tracks) && left.Instances.SequenceEqual(right.Instances);

    private static ProductionVariant ActiveVariant(ProductionPlan plan) =>
        plan.Variants.Single(variant => variant.Id == plan.ActiveVariantId);

    private static ProductionPlan AddRevision(ProductionPlan plan, ProductionRevision revision)
    {
        var active = ActiveVariant(plan);
        return ReplaceVariant(plan, active with { Revisions = [.. active.Revisions, revision] });
    }

    private static ProductionPlan ReplaceVariant(ProductionPlan plan, ProductionVariant replacement) =>
        plan with { Variants = plan.Variants.Select(variant => variant.Id == replacement.Id ? replacement : variant).ToArray() };

    private static void CheckRestoreLocks(ProductionRevision current, ProductionRevision destination)
    {
        var targets = destination.Tracks.ToDictionary(track => track.Id, StringComparer.Ordinal);
        foreach (var track in current.Tracks)
        {
            targets.TryGetValue(track.Id, out var proposed);
            if (track.Color.Mode == SettingMode.Locked && track.Color != proposed?.Color
                || track.Send is { Level.Mode: SettingMode.Locked } && track.Send != proposed?.Send
                || track.Group is { Mode: SettingMode.Locked } && track.Group != proposed?.Group
                || track.Inserts is { Mode: SettingMode.Locked } && track.Inserts != proposed?.Inserts
                || track.Production?.Inclusion is { Mode: SettingMode.Locked } locked && locked != proposed?.Production?.Inclusion)
                throw new InvalidOperationException($"Unlock the settings on {track.Name} before restoring this version.");
        }
    }
}
