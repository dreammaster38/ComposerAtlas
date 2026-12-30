// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Text.Json;
using ComposerAtlas.Core;

namespace ComposerAtlas.Core.Tests;

internal static class TemplateFileTests
{
    public static async Task Main()
    {
        await CheckTemplateFile();
        OpusCatalogTests.Run();
        KontaktCatalogTests.Run();
        SearchPathTests.Run();
        SpitfireCatalogTests.Run();
        TemplateEditorTests.Run();
        TranslationTests.Run();
        CubaseArchiveTests.Run();
        await RoutingTests.RunAsync();
        await InsertTests.RunAsync();
        DawProjectTests.Run();
        InstrumentPickerTests.Run();
        ReleaseNotesTests.Run();
        await TemplateModuleTests.RunAsync();
        await ProductionTests.RunAsync();
        await ResourceTests.RunAsync();
    }

    private static async Task CheckTemplateFile()
    {
        var instance = new InstrumentInstance("opus-1", "eastwest.opus");
        var strings = new LibraryReference("eastwest", "hollywood-strings");
        var staccatissimo = new PatchReference(strings, "1st Violins/02 Short/1st Violins Staccatissimo RRx9.oib");
        var staccato = new PatchReference(strings, "1st Violins/02 Short/1st Violins Stac RRx14.oib");
        var violin = new InstrumentTrack(
            "violins-short", "Erste Violinen", instance.Id, 1, staccatissimo,
            new Setting<string>("#A64436", SettingMode.Locked),
            new TrackSend("strings-reverb", new Setting<decimal>(0.12m, SettingMode.Individual)));
        var doubles = new InstrumentTrack(
            "violins-doubles", "Erste Violinen II", instance.Id, 2, staccato,
            new Setting<string>("#A64436", SettingMode.Inherited), null);
        var original = new Template("Streicher", [instance], [violin, doubles]);

        var directory = Directory.CreateTempSubdirectory("composer-atlas-");
        var path = Path.Combine(directory.FullName, "streicher.ctemplate");
        try
        {
            await TemplateFile.SaveAsync(path, original);

            using var json = JsonDocument.Parse(await File.ReadAllTextAsync(path));
            Check(json.RootElement.GetProperty("formatVersion").GetInt32() == 3, "The file must declare format version 3.");

            var reopened = await TemplateFile.LoadAsync(path);
            Check(reopened.Name == "Streicher", "The template name must survive reopening.");
            Check(reopened.Instances.SequenceEqual([instance]), "There must still be exactly one shared instance.");
            Check(reopened.Tracks.SequenceEqual([violin, doubles]),
                "Both tracks must retain their patch, instance, MIDI channel, color and send settings.");

            // This catalog entry only becomes available after the file has been opened.
            var availableLibraries = new Dictionary<LibraryReference, string>();
            var patch = reopened.Tracks[0].Patch;
            Check(!availableLibraries.ContainsKey(patch.Library), "The library must be absent during the round trip.");
            await TemplateFile.SaveAsync(path, reopened);
            reopened = await TemplateFile.LoadAsync(path);
            availableLibraries.Add(strings, "libraries/reinstalled-strings");
            patch = reopened.Tracks[0].Patch;
            Check(availableLibraries.TryGetValue(patch.Library, out var libraryRoot)
                && libraryRoot == "libraries/reinstalled-strings", "The library reference must resolve after reinstalling.");
            Check(patch.RelativePath == "1st Violins/02 Short/1st Violins Staccatissimo RRx9.oib",
                "Re-saving without a catalog must retain the patch's relative path.");

            Console.WriteLine("PASS: .ctemplate round trip, shared instance, settings and library reference.");
        }
        finally
        {
            File.Delete(path);
            directory.Delete();
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
