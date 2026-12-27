// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

namespace ComposerAtlas.Core.Tests;

internal static class ProductionTests
{
    public static async Task RunAsync()
    {
        var editor = new TemplateEditor(new Template("Production", [], []));
        var patch = new PatchReference(OpusCatalog.Library, "Strings.oib");
        var core = editor.AddOpusTrack(new CatalogPatch("Strings", patch));
        var detail = editor.AddOpusTrack(new CatalogPatch("Divisi", patch));
        var ensemble = editor.AddOpusTrack(new CatalogPatch("Harp", patch));
        var baseColor = editor.Current.Tracks[0].Color;
        editor.UpdateTrack(detail, "Divisi", 2, baseColor, new(ProductionRole.Detail));
        editor.UpdateTrack(ensemble, "Harp", 1, baseColor, new(ProductionRole.Ensemble, new(true, SettingMode.Locked)));
        editor.SaveProductionCheckpoint("First arrangement");
        var initial = editor.Current.Production!.Variants[0];
        var first = initial.Revisions[0];

        editor.CreateProductionVariant("Sketch", ProductionProfile.Sketching);
        var sketchId = editor.Current.Production!.ActiveVariantId;
        Check(editor.Current.Tracks.Select(track => track.Id).SequenceEqual(first.Tracks.Select(track => track.Id)),
            "Variants must begin with a shared track identity.");
        var sketchTracks = editor.Current.Tracks.Where(track => ProductionProfiles.Includes(track, ProductionProfile.Sketching)).ToArray();
        Check(sketchTracks.Select(track => track.Id).SequenceEqual([core, ensemble]),
            "Sketching includes core tracks and honors locked inclusion.");
        Check(editor.Current.Tracks.All(track => ProductionProfiles.Includes(track, ProductionProfile.Orchestration)),
            "Orchestration includes details.");
        Check(editor.Current.Tracks.Where(track => ProductionProfiles.Includes(track, ProductionProfile.LowMemory))
            .Select(track => track.Id).SequenceEqual([ensemble]), "Low Memory must honor explicit inclusion and exclude inherited tracks.");

        editor.UpdateTrack(core, "My sketch strings", 8, baseColor, new(ProductionRole.Core, new(false, SettingMode.Individual)));
        editor.SaveProductionCheckpoint("My sketch");
        var beforeComparison = editor.Current;
        var working = editor.WorkingRevision();
        var differences = ProductionComparison.Compare(first, working);
        Check(differences.Any(row => row.Field == ProductionField.Profile)
            && differences.Any(row => row.Field == ProductionField.MidiChannel)
            && differences.Any(row => row.Field == ProductionField.Inclusion && row.Right is ProductionInclusion(false, SettingMode.Individual)),
            "Comparison must show the profile and per-track effective changes.");
        Check(ReferenceEquals(beforeComparison, editor.Current), "Abandoning comparison must preserve the working state.");

        var added = editor.AddOpusTrack(new CatalogPatch("Cello", patch));
        Check(editor.AddMissingProductionTracks([initial.Id]) == 1, "A new track can be transferred to another variant.");
        var shared = editor.Current.Production!.Variants.Single(variant => variant.Id == initial.Id).Revisions[^1];
        Check(shared.Tracks.Any(track => track.Id == added) && shared.Tracks.Single(track => track.Id == core).Name == "Strings",
            "Track transfer must preserve existing target settings and stable IDs.");
        var dir = Directory.CreateTempSubdirectory("composer-atlas-production-");
        var path = Path.Combine(dir.FullName, "production.ctemplate");
        try
        {
            await TemplateFile.SaveAsync(path, editor.Current);
            editor = new TemplateEditor(await TemplateFile.LoadAsync(path));
            editor.RestoreProductionRevision(initial.Id, first.Id);
            Check(editor.Current.Production!.ActiveVariantId == initial.Id
                && editor.Current.Tracks.SequenceEqual(first.Tracks), "Restoring from disk must recover the earlier lineup and settings.");
            var unsavedSketch = editor.Current.Production.Variants.Single(variant => variant.Id == sketchId).Revisions[^1];
            Check(unsavedSketch.Tracks.Any(track => track.Id == added), "Restore must first capture outgoing unsaved changes.");
            Check(editor.Undo() && editor.Current.Production!.ActiveVariantId == sketchId && editor.Redo(), "Restore must be undoable.");

            var newest = editor.Current.Production!.Variants.Single(variant => variant.Id == initial.Id).Revisions[^1];
            editor.UpdateTrack(core, "Strings", 1, new("#112233", SettingMode.Locked));
            var lockedState = editor.Current;
            try
            {
                editor.RestoreProductionRevision(initial.Id, newest.Id);
                throw new InvalidOperationException("Restore should require unlocking the changed value.");
            }
            catch (InvalidOperationException error) when (error.Message.StartsWith("Unlock", StringComparison.Ordinal))
            {
                Check(ReferenceEquals(lockedState, editor.Current), "A blocked restore must preserve settings and history.");
            }
            Console.WriteLine("PASS: production profiles, comparison, shared tracks, checkpoints and locked restore across reopen.");
        }
        finally
        {
            File.Delete(path);
            dir.Delete();
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
