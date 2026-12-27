// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

namespace ComposerAtlas.Core.Tests;

internal static class ResourceTests
{
    public static async Task RunAsync()
    {
        var core = new InstrumentInstance("core", "eastwest.opus");
        var shared = new InstrumentInstance("shared", "eastwest.opus");
        var individual = new InstrumentInstance("individual", "eastwest.opus");
        var locked = new InstrumentInstance("locked", "eastwest.opus");
        var deferred = new InstrumentInstance("deferred", "eastwest.opus");
        var tracks = new[]
        {
            Track("core", core),
            Track("ensemble 1", shared, new(ProductionRole.Ensemble)),
            Track("ensemble 2", shared, new(ProductionRole.Ensemble)) with { MidiChannel = 2 },
            Track("individual", individual, new(ProductionRole.Detail, new(true, SettingMode.Individual))),
            Track("locked", locked, new(ProductionRole.Detail, new(true, SettingMode.Locked))),
            Track("already deferred", deferred) with { Deferred = true }
        };
        var initial = new Template("Resources", [core, shared, individual, locked, deferred], tracks);
        var editor = new TemplateEditor(initial);
        var budget = new ResourceBudget(3, 100, 50, 100);
        editor.SetResourceBudget(budget);
        var original = editor.Current;
        var plan = ResourcePlanning.Preview(original, 750);
        Check(plan.Before is { ActiveInstruments: 5, ActiveInstances: 4, AvailableMiB: 650, EstimatedMiB: 500,
            InstrumentLimitExceeded: true, MemoryThresholdExceeded: true }, "Count active patches and unique instances independently.");
        Check(plan.DeferredTracks.Select(track => track.Id).SequenceEqual(["ensemble 1", "ensemble 2"])
            && plan.After is { ActiveInstruments: 3, ActiveInstances: 3, EstimatedMiB: 300, Exceeded: false },
            "The optimization must keep protected tracks and defer an entire shared instance.");
        var export = plan.OptimizedTemplate();
        Check(ReferenceEquals(editor.Current, original) && original.Tracks.SequenceEqual(tracks)
            && ReferenceEquals(export.Instances, original.Instances), "Discarding either preview or export snapshot must preserve the editor.");
        Check(ResourcePlanning.Assess(export, 750) == plan.After, "The optimized snapshot must match the preview.");

        editor.ApplyResourceOptimization(plan);
        Check(editor.Current.Tracks.SequenceEqual(export.Tracks) && ReferenceEquals(editor.Current.Instances, original.Instances)
            && editor.Undo() && ReferenceEquals(editor.Current, original) && editor.Redo(), "Apply must be a single reversible edit.");
        var path = Path.Combine(Path.GetTempPath(), $"composer-atlas-resources-{Guid.NewGuid():N}.ctemplate");
        try
        {
            await TemplateFile.SaveAsync(path, editor.Current);
            var reopened = await TemplateFile.LoadAsync(path);
            Check(reopened.Budget == budget && reopened.Instances.SequenceEqual(initial.Instances)
                && reopened.Tracks.SequenceEqual(export.Tracks), "Budget and load states must survive saving and reopening.");
        }
        finally { File.Delete(path); }

        editor.SetInstanceDeferred(["ensemble 1"], false);
        Check(editor.Current.Tracks.SequenceEqual(tracks), "Reactivating one track must reactivate the shared instance.");
        try
        {
            editor.ApplyResourceOptimization(plan);
            throw new Exception("A stale proposal changed the template.");
        }
        catch (InvalidOperationException) { }
        var insufficient = ResourcePlanning.Preview(original with { Budget = budget with { MaxActiveInstruments = 1 } }, null);
        Check(insufficient.After is { ActiveInstruments: 2, Exceeded: true }
            && insufficient.DeferredTracks.All(track => track.InstanceId != locked.Id && track.InstanceId != individual.Id),
            "Report a remaining excess if protected tracks alone exceed the budget.");
        Check(ResourcePlanning.Assess(initial, 0) is { EstimatedMiB: null, Exceeded: false },
            "Unknown patch memory must not be interpreted as measured usage.");
        Console.WriteLine("PASS: resource budget, shared instances, cancel, protected tracks, undo and persistence.");
    }

    private static InstrumentTrack Track(string id, InstrumentInstance instance, TrackProduction? production = null) =>
        new(id, id, instance.Id, 1, new(OpusCatalog.Library, $"{id}.oib"), new("#123456", SettingMode.Inherited),
            Production: production);

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
