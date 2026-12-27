// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using ComposerAtlas.Core;

namespace ComposerAtlas.Core.Tests;

internal static class TemplateEditorTests
{
    public static void Run()
    {
        var editor = new TemplateEditor(new Template("Orchester", [], []));
        var patch = new CatalogPatch("1st Violins Stac RRx14", new PatchReference(OpusCatalog.Library,
            "1st Violins/02 Short/1st Violins Stac RRx14.oib"));
        var id = editor.AddOpusTrack(patch);
        var added = editor.Current.Tracks.Single();
        Check(added.Id == id && added.Name == patch.Name && added.Patch == patch.Reference
            && added.InstanceId == editor.Current.Instances.Single().Id, "Adding a patch must create its track and Opus instance.");

        var color = new Setting<string>("#B23044", SettingMode.Locked);
        editor.UpdateTrack(id, "Staccato", 3, color);
        Check(editor.Current.Tracks.Single() == added with { Name = "Staccato", MidiChannel = 3, Color = color },
            "Applying properties must retain the patch and update the name, MIDI channel and color.");
        Check(editor.Undo() && editor.Current.Tracks.Single() == added, "Undo must restore the prior properties.");
        Check(editor.Redo() && editor.Current.Tracks.Single().Color == color, "Redo must restore the color lock.");
        editor.UnlockColor(id);
        Check(editor.Current.Tracks.Single().Color.Mode == SettingMode.Individual, "Unlock must preserve a deliberate override.");
        Check(editor.Undo() && editor.Current.Tracks.Single().Color == color, "Undo must restore the lock after unlocking.");

        editor.RemoveTracks([id]);
        Check(editor.Current.Tracks.Count == 0 && editor.Current.Instances.Count == 0 && !editor.CanRedo,
            "Removing the last track must remove its instance and clear the previous redo branch.");
        Check(editor.Undo() && editor.Current.Tracks.Single().Id == id && editor.Current.Instances.Count == 1,
            "Undoing removal must restore the track and its instance.");

        editor.Undo();
        editor.Undo();
        Check(editor.Current.Tracks.Count == 0 && editor.Current.Instances.Count == 0, "Undoing addition must restore the empty template.");
        Console.WriteLine("PASS: Add, edit, unlock, remove, undo and redo for Opus tracks.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
