// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

namespace ComposerAtlas.Core.Tests;

internal static class TemplateModuleTests
{
    public static async Task RunAsync()
    {
        var shortPatch = new PatchReference(OpusCatalog.Library, "Short.oib");
        var longPatch = new PatchReference(OpusCatalog.Library, "Long.oib");
        var earlier = new[]
        {
            Track("strings", "Strings", shortPatch, "#AA6622", SettingMode.Inherited,
                new("hall", new(0.20m, SettingMode.Inherited))),
            Track("brass", "Brass", shortPatch, "#22AA66", SettingMode.Locked),
            Track("winds", "Winds", shortPatch, "#2266AA", SettingMode.Inherited)
        };
        var author = new TemplateEditor(TemplateWithTracks(earlier));
        var initial = author.CaptureModule("Section", earlier.Select(track => track.Id));
        var directory = Directory.CreateTempSubdirectory("composer-atlas-module-");
        var modulePath = Path.Combine(directory.FullName, "section.cmodule");
        var templatePath = Path.Combine(directory.FullName, "target.ctemplate");
        try
        {
            await TemplateModuleFile.SaveAsync(modulePath, initial);
            var target = new TemplateEditor(new Template("Target", [], []));
            var reopenedModule = await TemplateModuleFile.LoadAsync(modulePath);
            var strings = target.InsertModule(reopenedModule);
            var otherPlacement = target.InsertModule(reopenedModule);
            Check(strings != otherPlacement && target.Current.Instances.Select(item => item.Id).Distinct().Count() == 6,
                "Two independent insertions must get unique track and instance IDs.");
            target.UpdateTrack(strings, "My strings", 8, new("#112233", SettingMode.Individual));
            var customized = target.Current.Tracks.Single(track => track.Id == strings);
            var trackWithSend = customized with { Send = new("hall", new(0.12m, SettingMode.Individual)) };
            await TemplateFile.SaveAsync(templatePath, target.Current with
            {
                Tracks = target.Current.Tracks.Select(track => track == customized ? trackWithSend : track).ToArray()
            });
            target = new TemplateEditor(await TemplateFile.LoadAsync(templatePath));

            var revision = new[]
            {
                earlier[0] with { Name = "Updated strings", Patch = longPatch, MidiChannel = 4,
                    Color = new("#EE9922", SettingMode.Inherited), Send = new("hall", new(0.25m, SettingMode.Inherited)) },
                earlier[1] with { Color = new("#FF5522", SettingMode.Inherited) },
                earlier[2] with { Color = new("#44AAEE", SettingMode.Inherited) },
                Track("cello", "Cello", longPatch, "#5533AA", SettingMode.Individual)
            };
            author = new TemplateEditor(TemplateWithTracks(revision));
            var updatedModule = author.CaptureModule("Section", revision.Select(track => track.Id), reopenedModule);
            await TemplateModuleFile.SaveAsync(modulePath, updatedModule);
            updatedModule = await TemplateModuleFile.LoadAsync(modulePath);
            Check(updatedModule.Id == initial.Id && updatedModule.Version == 2, "Re-saving advances the module version.");

            var before = target.Current;
            var preview = target.PreviewModuleUpdate(strings, updatedModule);
            Check(ReferenceEquals(before, target.Current) && !target.CanUndo,
                "Closing a preview without applying must preserve the template and its history.");
            var overrideMidi = preview.Changes.Single(change => change.Field == ModuleField.MidiChannel);
            var locked = preview.Changes.Single(change => change.Mode == ModuleChangeMode.Locked);
            var addition = preview.Changes.Single(change => change.Field == ModuleField.NewTrack);
            target.ApplyModuleUpdate(preview, [overrideMidi, locked, addition]);

            var updated = target.Current.Tracks.Single(track => track.Id == strings);
            Check(updated.Name == "My strings" && updated.MidiChannel == 4 && updated.Patch == longPatch
                && updated.Color == trackWithSend.Color && updated.Send == trackWithSend.Send,
                "An explicit MIDI override and the inherited patch must apply while local name, color and send are preserved.");
            Check(target.Current.Tracks[1].Color == earlier[1].Color && target.Current.Tracks[2].Color == revision[2].Color,
                "Locked colors must survive even if selected and inherited colors must update.");
            Check(target.Current.Tracks.Single(track => track.Id == otherPlacement).ModuleOrigin!.Version == 1
                && target.Current.Tracks.Count == 7, "Updating one placement must add chosen tracks only there.");
            Check(target.Undo() && ReferenceEquals(before, target.Current) && target.Redo(), "Update and additions form a single undo step.");

            var secondPreview = target.PreviewModuleUpdate(strings, updatedModule);
            target.ApplyModuleUpdate(secondPreview, secondPreview.Changes.Where(change => change.Field is ModuleField.Color or ModuleField.Send));
            updated = target.Current.Tracks.Single(track => track.Id == strings);
            Check(updated.Color == revision[0].Color && updated.Send == revision[0].Send,
                "Individual color and send can be overridden independently after reopening.");
            Console.WriteLine("PASS: module files, template provenance, independent placements, preview, locks, selective updates and undo.");
        }
        finally
        {
            File.Delete(modulePath);
            File.Delete(templatePath);
            directory.Delete();
        }
    }

    private static InstrumentTrack Track(string id, string name, PatchReference patch, string color, SettingMode mode, TrackSend? send = null) =>
        new(id, name, $"opus-{id}", 1, patch, new(color, mode), send);

    private static Template TemplateWithTracks(InstrumentTrack[] tracks) =>
        new("Source", tracks.Select(track => new InstrumentInstance(track.InstanceId, "eastwest.opus")).ToArray(), tracks);

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
