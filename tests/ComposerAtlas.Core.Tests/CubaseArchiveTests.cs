// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using ComposerAtlas.Core.Export;

namespace ComposerAtlas.Core.Tests;

internal static class CubaseArchiveTests
{
    public static void Run()
    {
        var directory = Directory.CreateTempSubdirectory("composer-atlas-archive-");
        var folder = Path.Combine(directory.FullName, OpusCatalog.InstrumentFolder);
        Directory.CreateDirectory(folder);
        var firstFile = Path.Combine(folder, "Short.oib");
        var secondFile = Path.Combine(folder, "Long.oib");
        var output = Path.Combine(directory.FullName, "strings.xml");
        try
        {
            WritePatch(firstFile, "Short");
            WritePatch(secondFile, "Long");
            var editor = new TemplateEditor(new Template("Strings", [], []));
            editor.AddOpusTrack(new CatalogPatch("Short & tight", new PatchReference(OpusCatalog.Library, "Short.oib")));
            var second = editor.AddOpusTrack(new CatalogPatch("Long", new PatchReference(OpusCatalog.Library, "Long.oib")));
            editor.UpdateTrack(second, "Long", 3, new Setting<string>("#E77A37", SettingMode.Locked));
            CubaseArchiveExporter.Export(editor.Current, OpusCatalogTests.Libraries(directory.FullName), output);

            var archive = XDocument.Load(output);
            var tracks = archive.Root!.Elements("list").Single(element => (string?)element.Attribute("name") == "track")
                .Elements("obj").ToArray();
            Check(tracks.Length == 2, "Both tracks must be exported in one archive.");
            Check(Name(tracks[0]) == "Short & tight" && Name(tracks[1]) == "Long", "Track names must survive the XML encoding.");
            Check(Channel(tracks[0]) == 0 && Channel(tracks[1]) == 2, "Cubase MIDI channels must be zero based.");
            Check(LoadedInstrument(tracks[0]) == "Short" && LoadedInstrument(tracks[1]) == "Long",
                "Each track must embed the data for its selected Opus instrument.");
            Check(ColorAttribute(tracks[0], "IntID:2661534894") == 1
                && ColorAttribute(tracks[1], "IntID:2661534894") == 3,
                "Inherited colors must remain on Cubase default and orange must use the second swatch.");
            Check(ColorAttribute(tracks[0], "Farb") is null && ColorAttribute(tracks[1], "Farb") == 1,
                "Cubase imports the zero-based Farb swatch index on explicitly colored tracks.");

            var objectIds = archive.Descendants("obj").Where(element =>
                element.Attribute("class") is not null && element.Attribute("ID") is not null)
                .Select(element => (string)element.Attribute("ID")!).ToArray();
            var uniqueIds = objectIds.ToHashSet(StringComparer.Ordinal);
            Check(objectIds.Length == uniqueIds.Count, "Cloned tracks must not duplicate XML object IDs.");
            Check(archive.Descendants("obj").Where(element => element.Attribute("class") is null)
                .Attributes("ID").All(id => uniqueIds.Contains(id.Value)), "Cloned tracks must retain their object references.");

            var imported = CubaseArchiveImporter.Import(output);
            Check(imported.SkippedTracks.Count == 0 && imported.Template.Tracks.Count == 2,
                "Both exported Opus tracks must import.");
            var restored = imported.Template.Tracks[1];
            Check(restored.Name == "Long" && restored.MidiChannel == 3
                && restored.Patch == new PatchReference(OpusCatalog.Library, "Long.oib")
                && restored.Color == new Setting<string>("#E57636", SettingMode.Individual),
                "Import must recover the track name, channel, library patch and actual palette color.");
            Check(editor.Current.Tracks[1].Color.Value == "#E77A37", "Export must keep the original RGB value in the template.");
            var profileEditor = new TemplateEditor(editor.Current);
            profileEditor.UpdateTrack(second, "Long", 3, editor.Current.Tracks[1].Color, new(ProductionRole.Detail));
            profileEditor.CreateProductionVariant("Sketch", ProductionProfile.Sketching);
            var profilePath = Path.Combine(directory.FullName, "sketch.xml");
            try
            {
                CubaseArchiveExporter.Export(profileEditor.Current, OpusCatalogTests.Libraries(directory.FullName), profilePath);
                var sketch = CubaseArchiveImporter.Import(profilePath).Template;
                Check(sketch.Tracks.Single().Name == "Short & tight" && sketch.Instances.Count == 1
                    && profileEditor.Current.Tracks.Count == 2, "Profile export must keep only the selected tracks without editing the template.");
            }
            finally { File.Delete(profilePath); }
            var resourceEditor = new TemplateEditor(editor.Current);
            resourceEditor.SetResourceBudget(new(MaxActiveInstruments: 1));
            var optimized = ResourcePlanning.Preview(resourceEditor.Current, null).OptimizedTemplate();
            try
            {
                CubaseArchiveExporter.Export(optimized, OpusCatalogTests.Libraries(directory.FullName), profilePath);
                var archiveTracks = CubaseArchiveImporter.Import(profilePath).Template.Tracks;
                Check(archiveTracks.Single().Name == "Short & tight" && resourceEditor.Current.Tracks.All(track => !track.Deferred),
                    "The optimized export must omit the deferred Opus track without altering the working template.");
            }
            finally { File.Delete(profilePath); }
            CheckStringsSetup(editor.Current, directory.FullName);
            CheckRetrologuePackage(editor.Current, directory.FullName);
            CheckNativeCombination(editor.Current, directory.FullName, archive);
            CheckExportReview(editor.Current, directory.FullName);
            CheckNucleusPackage(editor.Current, directory.FullName, archive);
            CheckPluginAtlasInventory(directory.FullName, editor.Current);
            editor.AppendTracks(imported.Template);
            Check(editor.Current.Tracks.Count == 4 && editor.Undo() && editor.Current.Tracks.Count == 2,
                "The entire append must be undoable as one edit.");

            var originalXml = File.ReadAllText(output);
            File.Delete(secondFile);
            try
            {
                CubaseArchiveExporter.Export(editor.Current, OpusCatalogTests.Libraries(directory.FullName), output);
                throw new InvalidOperationException("Export should fail when an instrument goes missing.");
            }
            catch (FileNotFoundException)
            {
                Check(File.ReadAllText(output) == originalXml, "Failed export must leave the preceding archive intact.");
            }
            Console.WriteLine("PASS: Cubase XML round trip retains Opus patches, names, channels, IDs and palette colors.");
        }
        finally
        {
            File.Delete(firstFile);
            File.Delete(secondFile);
            File.Delete(output);
            Directory.Delete(folder);
            directory.Delete();
        }
    }

    private static void CheckPluginAtlasInventory(string directory, Template opus)
    {
        var index = Path.Combine(directory, "plugin-atlas-index.json");
        var module = Path.Combine(directory, "Synth.vst3");
        var output = Path.Combine(directory, "atlas-mixed.zip");
        try
        {
            File.WriteAllText(module, "");
            var instrument = new
            {
                classId = "ABCDEF01234567890011223344556677", name = "Fixture Synth",
                vendor = "Fixture Vendor", version = "1.2", modulePath = module
            };
            File.WriteAllText(index, System.Text.Json.JsonSerializer.Serialize(new
            {
                protocolVersion = 1,
                folders = new[] { new { root = directory, instruments = new[] { instrument, instrument } } }
            }));
            var discovered = PluginAtlasInventory.Read(index).Single();
            var editor = new TemplateEditor(opus);
            var added = editor.AddInstrumentTrack(new(discovered.Name, discovered.Reference));
            editor.UpdateTrack(added, discovered.Name, 1, new("#5E81EB", SettingMode.Individual));
            var review = CubaseExportValidation.Review(editor.Current, OpusCatalogTests.Libraries(directory), true, true,
                atlasClasses: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { discovered.ClassId });
            Check(review.Issues.Single().Kind == CubaseExportIssueKind.AtlasSetupRequired && !review.HasBlockedTracks,
                "The shared inventory must produce a generic instrument with its own VST3 class and an explicit setup status.");
            CubaseSetupPackage.Export(review.ReadyTemplate, OpusCatalogTests.Libraries(directory), output, CubaseTrackPalette.Default, true);
            using var zip = ZipFile.OpenRead(output);
            using var instructions = new StreamReader(zip.GetEntry("Cubase-Setup.txt")!.Open());
            Check(zip.GetEntry("Tracks.xml") is not null && instructions.ReadToEnd() is var steps && steps.Contains("Fixture Synth") && steps.Contains("Spurfarbe → #5E81EB"),
                "A discovered instrument without an archived state must be listed with its color alongside the native tracks.");
            CheckLoadedInstruments(editor.Current, discovered, directory);
        }
        finally
        {
            File.Delete(index);
            File.Delete(module);
            File.Delete(output);
        }
        Console.WriteLine("PASS: shared Plugin Atlas inventory and a mixed setup for a discovered VST3 instrument.");
    }

    private static void CheckNucleusPackage(Template opus, string directory, XDocument fixture)
    {
        var nucleusRoot = Path.Combine(directory, "test-nucleus");
        var instruments = Path.Combine(nucleusRoot, "Instruments");
        Directory.CreateDirectory(instruments);
        File.WriteAllText(Path.Combine(instruments, "Celli.nki"), "");
        File.WriteAllText(Path.Combine(instruments, "Flöte.nki"), "");
        File.WriteAllText(Path.Combine(instruments, "ignore.nksn"), "");
        var roots = new Dictionary<LibraryReference, string> { [KontaktCatalog.Nucleus] = instruments };
        var files = KontaktCatalog.Open([new("Nucleus", instruments)]).Patches.Select(patch => new CatalogPatch(patch.Name, patch.Reference)).ToArray();
        Check(files.Length == 2 && files.All(patch => patch.Reference.Library == KontaktCatalog.Nucleus),
            "The Nucleus catalog must discover instrument patches, not snapshots.");
        var editor = new TemplateEditor(opus);
        editor.AddInstrumentTrack(files[0], 1);
        editor.AddInstrumentTrack(files[1], 2);
        editor.AddInstrumentTrack(files[1], 1);
        var review = CubaseExportValidation.Review(editor.Current, OpusCatalogTests.Libraries(directory), true, true, roots, true);
        Check(review.Issues.Count == 3 && review.Issues.All(issue => issue.Kind == CubaseExportIssueKind.KontaktSetupRequired)
            && review.ReadyTemplate.Tracks.Count == opus.Tracks.Count + 3,
            "Installed Nucleus and Opus selections should both pass export review.");
        var output = Path.Combine(directory, "nucleus.zip");
        var referenceFile = Path.Combine(directory, "kontakt-source.xml");
        var database = Path.Combine(directory, "nucleus-test.sqlite3");
        try
        {
            CubaseSetupPackage.Export(review.ReadyTemplate, OpusCatalogTests.Libraries(directory), output, CubaseTrackPalette.Default, true, roots);
            using (var zip = ZipFile.OpenRead(output))
            {
                var scripts = zip.Entries.Where(entry => entry.Name.EndsWith(".lua")).ToArray();
                Check(scripts.Length == 2 && zip.GetEntry("Tracks.xml") is not null,
                    "Nucleus uses separate Kontakt groups for overlapping channels and preserves the Opus XML.");
                using var reader = new StreamReader(scripts[0].Open());
                var lua = reader.ReadToEnd();
                Check(lua.Contains("Celli.nki") && lua.Contains(@"Fl\195\182te.nki")
                    && lua.Contains("set_instrument_midi_channel(slot, 2)") && lua.Contains("get_num_instruments() == 0"),
                    "The script must load Unicode paths into an empty Kontakt and address the selected channels.");
            }
            var sample = new XDocument(fixture);
            var trackList = sample.Root!.Elements("list").Single(element => (string?)element.Attribute("name") == "track");
            trackList.Elements("obj").Last().Remove();
            var plugin = trackList.Descendants("member").Single(element => (string?)element.Attribute("name") == "Synth Slot")
                .Elements("member").Single(element => (string?)element.Attribute("name") == "Plugin");
            plugin.Elements("member").Single(element => (string?)element.Attribute("name") == "Plugin UID")
                .Element("string")!.SetAttributeValue("value", KontaktCatalog.KontaktClassId);
            sample.Save(referenceFile);
            var imported = CubaseArchiveImporter.Import(referenceFile).Template.Tracks.Single();
            using (var store = new OpusCatalogStore(database))
            {
                var atlas = new CatalogPatch("Kontakt 8", new(new("plugin-atlas", KontaktCatalog.KontaktClassId), "Kontakt 8"));
                store.BindCatalogPresets([(files[0], imported), (atlas, imported)]);
                var linked = store.ReadCatalogBinding(new(atlas.Name, atlas.Reference, false, false, null));
                Check(linked?.Instrument == imported.NativeSource, "A generic Plugin Atlas instrument must bind the scanned class.");
            }
            SavedVst3Preset bound;
            using (var store = new OpusCatalogStore(database))
                bound = store.ReadCatalogBinding(new(files[0].Name, files[0].Reference, false, false, null))!;
            var fresh = new TemplateEditor(opus);
            fresh.AddSavedVst3Preset(bound);
            Check(fresh.Current.Tracks.Last().NativeSource == imported.NativeSource && !CubaseSetupPackage.IsNeeded(fresh.Current),
                "A bound Nucleus preset must enter the direct XML path with its native state after reopening the catalog.");
            using (var store = new OpusCatalogStore(database))
            {
                var presets = store.SearchNativePresets("").Select(preset => preset.Reference).ToArray();
                Check(presets.Sum(store.CountBindings) == 2, "The instruments that use a preset must be counted.");
                store.DeleteNativePresets(presets);
                Check(store.SearchNativePresets("").Length == 0 && store.CatalogBindings().Count == 0,
                    "Removing a preset must release the instruments bound to it.");
            }
        }
        finally
        {
            File.Delete(output);
            File.Delete(referenceFile);
            File.Delete(database);
            File.Delete(Path.Combine(instruments, "Celli.nki"));
            File.Delete(Path.Combine(instruments, "Flöte.nki"));
            File.Delete(Path.Combine(instruments, "ignore.nksn"));
            Directory.Delete(instruments);
            Directory.Delete(nucleusRoot);
        }
        Console.WriteLine("PASS: Nucleus catalog, Kontakt batch setup, persistent bindings and mixed native export.");
    }

    private static void CheckExportReview(Template original, string directory)
    {
        var editor = new TemplateEditor(original);
        editor.AddOpusTrack(new("Missing", new(OpusCatalog.Library, "Missing.oib")));
        var bad = editor.AddOpusTrack(new("Unsafe path", new(OpusCatalog.Library, "../Other.oib")));
        var deferred = editor.AddOpusTrack(new("Deferred track", new(OpusCatalog.Library, "Absent.oib")));
        editor.SetInstanceDeferred([deferred], true);
        var ready = editor.Current.Tracks[0];
        var template = editor.Current with
        {
            Tracks = editor.Current.Tracks.Select(track => track.Id == ready.Id
                ? track with { Articulations = new(null, "Pizzicato") } : track).ToArray()
        };
        var review = CubaseExportValidation.Review(template, OpusCatalogTests.Libraries(directory), opusInstalled: false, retrologueInstalled: true);
        Check(review.RequestedTracks == 4 && review.ReadyTemplate.Tracks.Count == 2 && review.HasBlockedTracks
            && review.ReadyTemplate.Instances.Count == 2, "Validation must return the ready tracks and their instances.");
        Check(review.Issues.Count(issue => issue.Kind == CubaseExportIssueKind.MissingPatch) == 1
            && review.Issues.Any(issue => issue.Kind == CubaseExportIssueKind.InvalidPatchPath && issue.TrackName == "Unsafe path")
            && review.Issues.Any(issue => issue.Kind == CubaseExportIssueKind.MissingOpusPlugin && !issue.BlocksExport)
            && review.Issues.Any(issue => issue.Kind == CubaseExportIssueKind.MissingArticulations && issue.Detail == "Pizzicato")
            && review.Issues.All(issue => issue.TrackName != "Deferred track"), "Report each failure and advisory on the right track.");
        Check(template.Tracks.Count == 5 && template.Tracks.Any(track => track.Id == bad)
            && template.Tracks.Single(track => track.Id == deferred).Deferred, "Validation must not modify the working template.");
        var path = Path.Combine(directory, "review-ready.xml");
        try
        {
            CubaseArchiveExporter.Export(review.ReadyTemplate, OpusCatalogTests.Libraries(directory), path);
            Check(CubaseArchiveImporter.Import(path).Template.Tracks.Count == 2, "Export after confirmation must omit blocked tracks.");
        }
        finally { File.Delete(path); }
        Check(CubaseExportValidation.Review(original, null, opusInstalled: true, retrologueInstalled: true)
            .ReadyTemplate.Tracks.Count == 0, "A missing library blocks its patches.");
        Console.WriteLine("PASS: Cubase export review, missing patches, advisories and a non-destructive partial export.");
    }

    private static void CheckNativeCombination(Template original, string directory, XDocument fixture)
    {
        var source = new XDocument(fixture);
        var list = source.Root!.Elements("list").Single(element => (string?)element.Attribute("name") == "track");
        list.Elements("obj").Last().Remove();
        var plugin = list.Descendants("member").Single(element => (string?)element.Attribute("name") == "Synth Slot")
            .Elements("member").Single(element => (string?)element.Attribute("name") == "Plugin");
        plugin.Elements("member").Single(element => (string?)element.Attribute("name") == "Plugin UID")
            .Element("string")!.SetAttributeValue("value", "ABCDEF01234567890011223344556677");
        plugin.Elements("string").Single(element => (string?)element.Attribute("name") == "Plugin Name")
            .SetAttributeValue("value", "Native Test Instrument");
        var originalState = plugin.Elements("bin").Single(element => (string?)element.Attribute("name") == "audioComponent").Value;
        var sourcePath = Path.Combine(directory, "native-source.xml");
        var output = Path.Combine(directory, "native-combination.xml");
        var saved = Path.Combine(directory, "native-template.ctemplate");
        try
        {
            source.Save(sourcePath);
            var imported = CubaseArchiveImporter.Import(sourcePath).Template;
            var native = imported.Tracks.Single();
            Check(native.NativeSource?.PluginName == "Native Test Instrument", "Import must recognize a generic native VST3 track.");
            var editor = new TemplateEditor(imported);
            editor.UpdateTrack(native.Id, "My new name", 7, native.Color);
            editor.SetTrackRouting(native.Id, new("CA Strings", SettingMode.Individual), new HallChoice.PerGroup(), new(0.25m, SettingMode.Individual));
            editor.AppendTracks(original);
            TemplateFile.SaveAsync(saved, editor.Current).GetAwaiter().GetResult();
            var reopened = TemplateFile.LoadAsync(saved).GetAwaiter().GetResult();
            CubaseArchiveExporter.Export(reopened, OpusCatalogTests.Libraries(directory), output);
            var combined = XDocument.Load(output);
            var tracks = combined.Root!.Elements("list").Single(element => (string?)element.Attribute("name") == "track")
                .Elements("obj").ToArray();
            var state = tracks[0].Descendants("member").Single(element => (string?)element.Attribute("name") == "Synth Slot")
                .Elements("member").Single(element => (string?)element.Attribute("name") == "Plugin")
                .Elements("bin").Single(element => (string?)element.Attribute("name") == "audioComponent").Value;
            Check(state == originalState && Name(tracks[0]) == "My new name" && Channel(tracks[0]) == 6
                && LoadedInstrument(tracks[1]) == "Short", "Mixed export must preserve native state and include generated Opus tracks.");
            var ids = combined.Descendants("obj").Where(element => element.Attribute("class") is not null)
                .Attributes("ID").Select(attribute => attribute.Value).ToArray();
            Check(ids.Distinct().Count() == ids.Length
                && combined.Descendants("obj").Where(element => element.Attribute("class") is null)
                    .Attributes("ID").All(attribute => ids.Contains(attribute.Value)),
                "A native track at the start of a mixed archive must keep unique and resolvable IDs, including the returns.");
            var nativeOnly = reopened with { Tracks = [reopened.Tracks[0]], Instances = [reopened.Instances[0]] };
            CubaseArchiveExporter.Export(nativeOnly, null, output);
            Check(CubaseArchiveImporter.Import(output).Template.Tracks.Single().NativeSource?.PluginName == "Native Test Instrument",
                "A native-only template must export without an Opus library.");
            File.Delete(sourcePath);
            CheckPersistentNativePreset(reopened.Tracks[0], original, directory, output, originalState);
        }
        finally
        {
            File.Delete(sourcePath);
            File.Delete(output);
            File.Delete(saved);
        }
        Console.WriteLine("PASS: native VST3 capture, template persistence, renaming and combined Cubase export.");
    }

    private static void CheckPersistentNativePreset(InstrumentTrack native, Template opus, string libraryRoot,
        string output, string originalState)
    {
        var db = Path.Combine(libraryRoot, "native-catalog.sqlite3");
        try
        {
            PatchReference reference;
            using (var store = new OpusCatalogStore(db))
            {
                store.Refresh(OpusCatalog.Open(libraryRoot));
                reference = store.SaveNativePreset("My saved sound", native);
                Check(store.SaveNativePreset("my saved sound", native) == reference, "Repeated saves should reuse the catalog entry.");
                var differentChannel = store.SaveNativePreset("My saved sound", native with { MidiChannel = 12 });
                Check(differentChannel != reference, "Saving another MIDI setup must preserve the prior preset.");
                store.Refresh(OpusCatalog.Open(libraryRoot));
                Check(store.Search("Short").Length == 1, "The existing Opus catalog must remain searchable.");
            }

            var fresh = new TemplateEditor(new Template("New template", [], []));
            using (var store = new OpusCatalogStore(db))
            {
                var matches = store.SearchNativePresets("saved Native Test");
                Check(matches.Length == 2 && matches.All(match => match.NativePluginName == "Native Test Instrument"),
                    "Search must find persisted presets by name and instrument, independently of the source archive.");
                var saved = store.ReadNativePreset(matches.Single(match => match.Reference == reference).Reference);
                Check(saved.Instrument == native.NativeSource && saved.MidiChannel == native.MidiChannel,
                    "Reopening must preserve the original VST3 state and MIDI channel.");
                var first = fresh.AddSavedVst3Preset(saved);
                var second = fresh.AddSavedVst3Preset(saved);
                Check(first != second && fresh.Current.Instances.Select(instance => instance.Id).Distinct().Count() == 2,
                    "Each catalog placement must have its own instrument instance.");
                Check(fresh.Undo() && fresh.Current.Tracks.Count == 1 && fresh.Current.Tracks[0].Name == "My saved sound",
                    "Undo must remove only the last placement.");
                store.DeleteNativePresets([reference]);
                Check(store.SearchNativePresets("saved Native Test") is [var kept] && kept.Reference != reference
                    && fresh.Current.Tracks.Count == 1, "Removing a preset must keep other presets and the tracks made from it.");
            }
            fresh.AppendTracks(opus);
            CubaseArchiveExporter.Export(fresh.Current, OpusCatalogTests.Libraries(libraryRoot), output);
            var tracks = XDocument.Load(output).Root!.Elements("list")
                .Single(element => (string?)element.Attribute("name") == "track").Elements("obj").ToArray();
            var state = tracks[0].Descendants("member").Single(element => (string?)element.Attribute("name") == "Synth Slot")
                .Elements("member").Single(element => (string?)element.Attribute("name") == "Plugin")
                .Elements("bin").Single(element => (string?)element.Attribute("name") == "audioComponent").Value;
            Check(Name(tracks[0]) == "My saved sound" && state == originalState && LoadedInstrument(tracks[1]) == "Short",
                "A saved preset must export with its original VST3 state alongside an Opus patch in a fresh template.");
        }
        finally { File.Delete(db); }
        Console.WriteLine("PASS: persistent VST3 catalog, repeat saves, independent instances and mixed export.");
    }

    private static void CheckRetrologuePackage(Template original, string directory)
    {
        var editor = new TemplateEditor(original);
        var trackId = editor.AddInstrumentTrack(new("Retrologue", new(RetrologueCatalog.Library, RetrologueCatalog.DefaultPreset)));
        var track = editor.Current.Tracks.Single(item => item.Id == trackId);
        var instance = editor.Current.Instances.Single(item => item.Id == track.InstanceId);
        Check(instance.PluginId == RetrologueCatalog.PluginId && CubaseSetupPackage.IsNeeded(editor.Current),
            "The Steinberg catalog entry must create a Retrologue instance and require a setup package.");
        var output = Path.Combine(directory, "retrologue-test.zip");
        try
        {
            CubaseSetupPackage.Export(editor.Current, OpusCatalogTests.Libraries(directory), output, CubaseTrackPalette.Default, german: true);
            VerifyPackage(hasArchive: true);
            var steinbergOnly = editor.Current with { Instances = [instance], Tracks = [track] };
            CubaseSetupPackage.Export(steinbergOnly, null, output, CubaseTrackPalette.Default, german: false);
            VerifyPackage(hasArchive: false);
        }
        finally { File.Delete(output); }
        Console.WriteLine("PASS: mixed EastWest/Steinberg template and Retrologue-only Cubase setup package.");

        void VerifyPackage(bool hasArchive)
        {
            using var zip = ZipFile.OpenRead(output);
            Check((zip.GetEntry("Tracks.xml") is not null) == hasArchive, "Only Opus belongs in the native archive.");
            using var instructions = new StreamReader(zip.GetEntry("Cubase-Setup.txt")!.Open());
            Check(instructions.ReadToEnd().Contains("Retrologue"), "The setup must list the Retrologue track.");
        }
    }

    private static void CheckLoadedInstruments(Template template, PluginAtlasInstrument discovered, string directory)
    {
        var editor = new TemplateEditor(template);
        editor.AddInstrumentTrack(new("Pad", new(RetrologueCatalog.Library, RetrologueCatalog.DefaultPreset)));
        editor.AddInstrumentTrack(new("Horns", new(KontaktCatalog.Nucleus, "Horns.nki")), 7);
        // Both Retrologue tracks use one instance, which a track archive cannot express.
        var pad = editor.Current.Tracks.Single(track => track.Name == "Pad");
        var shared = editor.Current with { Tracks = [.. editor.Current.Tracks, pad with { Id = "second-pad", MidiChannel = 2 }] };
        SavedVst3Preset Preset(InstrumentTrack track, string plugin, string classId) => new(track.Name, track.Patch, 1,
            new CapturedVst3State([], [3], [new("MIDI In", 16)], [], new byte[16], new byte[4]).CreateInstrument(plugin, classId));
        var missing = MissingInstruments.Find(shared);
        Check(missing.Length == 4, "Every exported track without an instrument state must be found.");
        var loaded = missing.ToDictionary(track => track.Id, track => track.Name switch
        {
            "Horns" => Preset(track, "Kontakt 8", KontaktCatalog.KontaktClassId),
            "Fixture Synth" => Preset(track, discovered.Name, discovered.ClassId),
            _ => Preset(track, "Retrologue", RetrologueCatalog.ClassId)
        });
        var complete = MissingInstruments.Apply(shared, loaded);
        var review = CubaseExportValidation.Review(complete, OpusCatalogTests.Libraries(directory), true, true, kontaktInstalled: true,
            atlasClasses: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { discovered.ClassId });
        Check(review.Issues.Count == 0 && !CubaseSetupPackage.IsNeeded(complete),
            "Loaded instruments must need neither a setup package nor manual steps.");
        Check(complete.Tracks.Single(track => track.Name == "Horns").MidiChannel == 1
            && complete.Tracks.Single(track => track.Id == "second-pad").MidiChannel == 2
            && complete.Tracks.Single(track => track.Name == discovered.Name).Color.Value == "#5E81EB",
            "Loading an instrument must keep color and channel. Only Nucleus uses the channel of its loaded patch.");
        var archive = Path.Combine(directory, "atlas-loaded.xml");
        try
        {
            CubaseArchiveExporter.Export(complete, OpusCatalogTests.Libraries(directory), archive, CubaseTrackPalette.Default);
            Check(CubaseArchiveImporter.Import(archive).Template.Tracks.Select(track => track.Name)
                .SequenceEqual(shared.Tracks.Select(track => track.Name)), "All tracks must be part of the track archive.");
        }
        finally { File.Delete(archive); }

        loaded.Remove(missing[0].Id);
        Check(MissingInstruments.Find(MissingInstruments.Apply(shared, loaded)).Single().Id == missing[0].Id,
            "An instrument that cannot be loaded must keep its open setup.");
    }

    private static void CheckStringsSetup(Template original, string directory)
    {
        var editor = new TemplateEditor(original);
        var ids = original.Tracks.Select(track => track.Id).ToArray();
        editor.ApplyRouting(ids, "CA Strings", new HallChoice.PerGroup(), TrackRouting.DefaultHallLevel);
        editor.SetTrackRouting(ids[0], new("CA Strings", SettingMode.Locked), new HallChoice.PerGroup(), new(0.12m, SettingMode.Individual));
        editor.ApplyRouting(ids, "CA Strings", new HallChoice.PerGroup(), 0.25m);
        Check(editor.Current.Tracks[0].Send?.Level.Value == 0.12m && editor.Current.Tracks[1].Send?.Level.Value == 0.25m
            && editor.Current.Tracks.All(track => TrackRouting.GroupName(track) == "CA Strings"
                && TrackRouting.ActiveHall(editor.Current, track)?.Name == "CA Strings Hall"),
            "Routing must preserve protected values and update inherited sends.");
        Check(editor.Undo() && editor.Current.Tracks[1].Send?.Level.Value == 0.20m && editor.Redo(),
            "Applying routing to a selection must be one undo step.");
        var mapPath = Path.Combine(directory, "test.expressionmap");
        var packagePath = Path.Combine(directory, "test.zip");
        var archivePath = Path.Combine(directory, "test-routing.xml");
        var templatePath = Path.Combine(directory, "test.ctemplate");
        try
        {
            File.WriteAllText(mapPath, """
                <InstrumentMap>
                  <string name="name" value="Test Strings"/>
                  <member name="slotvisuals"><list name="obj" type="obj">
                    <obj class="USlotVisuals" ID="501"><string name="description" value="Sustain"/>
                      <string name="techniqueID" value="pt.user.D&Atilde;&copy;tach&Atilde;&copy; &amp; more"/></obj>
                  </list></member>
                  <member name="slots"><list name="obj" type="obj">
                    <obj class="PSoundSlot" ID="502"><member name="sv"><list name="obj" type="obj">
                      <item value="501"/>
                    </list></member></obj>
                  </list></member>
                </InstrumentMap>
                """);
            var map = ExpressionMap.Read(mapPath);
            editor.SetArticulations(ids[0], new(map, "sustain\nPizzicato"));
            editor.SetArticulations(ids[1], new(map, "Sustain"));
            Check(editor.Current.Tracks[0].Articulations!.Missing().SequenceEqual(["Pizzicato"]),
                "Only absent required articulations must be reported.");
            TemplateFile.SaveAsync(templatePath, editor.Current).GetAwaiter().GetResult();
            var reopened = TemplateFile.LoadAsync(templatePath).GetAwaiter().GetResult();
            Check(reopened.Tracks.SequenceEqual(editor.Current.Tracks), "Routing and map assignments must survive re-opening.");

            Check(!CubaseSetupPackage.IsNeeded(reopened), "Routing, sends and maps must not need a setup package.");
            CubaseArchiveExporter.Export(reopened, OpusCatalogTests.Libraries(directory), archivePath, CubaseTrackPalette.Default);
            var archive = XDocument.Load(archivePath);
            var tracks = archive.Root!.Elements("list").Single(element => (string?)element.Attribute("name") == "track")
                .Elements("obj").ToArray();
            Check(tracks.Select(Name).SequenceEqual(["Short & tight", "Long", "CA Strings", "CA Strings Hall"]),
                "The route must add a single native group and hall return after the instrument tracks.");
            int groupBus = InputBus(tracks[2]), hallBus = InputBus(tracks[3]);
            foreach (var track in tracks.Take(2))
            {
                var outputs = track.Descendants("member")
                    .Where(node => (string?)node.Attribute("name") == "OutputBusValue").ToArray();
                Check(outputs.Length == 2 && outputs.All(node => (int?)node.Element("int")?.Attribute("value") == groupBus),
                    "Both representations of each output must address the strings group.");
                var sends = track.Descendants("member").Where(node => (string?)node.Attribute("name") == "SendFolder")
                    .Select(node => node.Element("list")!.Element("item")!).ToArray();
                Check(sends.Length == 2 && sends.All(send =>
                    (int?)send.Elements("member").Single(node => (string?)node.Attribute("name") == "Output")
                        .Element("int")?.Attribute("value") == hallBus
                    && send.Elements("int").Count(node => (string?)node.Attribute("name") == "On" && (int?)node.Attribute("value") == 1) == 1),
                    "Both send slots must be active and address the hall return.");
                var level = track == tracks[0] ? 0.12 : 0.25;
                Check(sends.All(send => Math.Abs(Volume(send, "Value") - CubaseSendLevel.FaderValue(level)) < 0.001
                    && Math.Abs(Volume(send, "AnchorValue") - 20 * Math.Log10(level)) < 0.001),
                    "Both send slots must carry the level of their track.");
                var device = track.Elements("obj").Single(node => (string?)node.Attribute("name") == "Track Device");
                Check((int?)device.Elements("int").Single(node => (string?)node.Attribute("name") == "IMapState").Attribute("value") == 1
                    && (string?)device.Elements("string").Single(node => (string?)node.Attribute("name") == "IMapName").Attribute("value") == "Test Strings"
                    && device.Elements("obj").Single(node => (string?)node.Attribute("class") == "PInstrumentMap")
                        .Descendants("obj").Any(node => (string?)node.Attribute("class") == "USlotVisuals"),
                    "Each track must contain its assigned expression map.");
                var visuals = device.Descendants("obj").Single(node => (string?)node.Attribute("class") == "USlotVisuals");
                Check((string?)device.Descendants("member").Single(node => (string?)node.Attribute("name") == "sv")
                        .Descendants("item").Single().Attribute("value") == (string?)visuals.Attribute("ID")
                    && visuals.Elements("string").Any(node => (string?)node.Attribute("value") == "pt.user.D\u00c3\u00a9tach\u00c3\u00a9 & more"),
                    "Map slots must keep their articulations and special characters.");
            }
            Check(tracks[3].Descendants("string").Any(node => (string?)node.Attribute("name") == "Plugin Name"
                && (string?)node.Attribute("value") == "REVerence"), "The hall return must contain its reverb.");
            var defined = archive.Descendants("obj").Where(node => node.Attribute("class") is not null && node.Attribute("ID") is not null)
                .Select(node => (string)node.Attribute("ID")!).Where(id => id != "0").ToArray();
            Check(defined.Distinct().Count() == defined.Length && archive.Descendants("obj").Where(node => node.Attribute("class") is null)
                .All(node => (string?)node.Attribute("ID") is "0" || defined.Contains((string?)node.Attribute("ID"))),
                "Object IDs must be unique and every reference must resolve.");
            Check(!archive.Descendants().Any(node => node.IsEmpty && node.Attribute("value") is null
                && (node.Name != "obj" || node.Attribute("class") is not null)),
                "Cubase rejects empty objects and states in the short form.");

            // Fader values and levels exported by Cubase Pro 15.
            foreach (var (db, value) in new[] { (0.0, 25856.0), (-1, 24296.97265625), (-3, 21669.111328125), (-6, 18705.01953125),
                         (-10, 14862.01953125), (-14, 11805.3212890625), (-20, 8357.52734375), (-30, 4699.783203125),
                         (-40, 2642.88232421875), (-60, 835.752746582) })
                Check(Math.Abs(CubaseSendLevel.FaderValue(Math.Pow(10, db / 20)) - value) < 0.01, $"Send level {db} dB differs from Cubase.");

            var first = reopened.Tracks[0];
            var other = reopened with { Tracks = [first with { Send = first.Send! with { TargetId = "other" } }, .. reopened.Tracks.Skip(1)] };
            CubaseSetupPackage.Export(other, OpusCatalogTests.Libraries(directory), packagePath, CubaseTrackPalette.Default, german: true);
            using var zip = ZipFile.OpenRead(packagePath);
            using var reader = new StreamReader(zip.GetEntry("Cubase-Setup.txt")!.Open());
            var setup = reader.ReadToEnd();
            Check(CubaseSetupPackage.IsNeeded(other) && zip.Entries.Count == 2 && setup.Contains("other")
                && !setup.Contains("Expression Map") && !setup.Contains("CA Strings Hall"),
                "The setup must only list what the archive does not contain.");
            Console.WriteLine("PASS: strings routing, protected sends and expression maps in the track archive.");
        }
        finally
        {
            File.Delete(mapPath);
            File.Delete(packagePath);
            File.Delete(archivePath);
            File.Delete(templatePath);
        }
    }

    private static void WritePatch(string path, string name)
    {
        using var file = File.Create(path);
        file.Write(new byte[20]);
        using var gzip = new GZipStream(file, CompressionMode.Compress);
        gzip.Write(Encoding.UTF8.GetBytes($$"""{"class":"Instrument","name":"{{name}}","locator":"//com.eastwest.8010/{{name}}.oit"}"""));
    }

    private static double Volume(XElement send, string name) => (double)send.Elements("member")
        .Single(element => (string?)element.Attribute("name") == "Volume").Elements("float")
        .Single(element => (string?)element.Attribute("name") == name).Attribute("value")!;

    // A channel receives on the higher one of its two buses.
    internal static int InputBus(XElement channel) => channel.Descendants("int")
        .Where(node => (string?)node.Attribute("name") == "Bus UID").Max(node => (int)node.Attribute("value")!);

    internal static string? Name(XElement track) => (string?)track.Elements("obj")
        .Single(element => (string?)element.Attribute("name") == "Node").Elements("string")
        .Single(element => (string?)element.Attribute("name") == "Name").Attribute("value");

    private static int Channel(XElement track) => (int)track.Elements("obj")
        .Single(element => (string?)element.Attribute("class") == "MInstrumentTrack").Elements("int")
        .Single(element => (string?)element.Attribute("name") == "MidiChannel").Attribute("value")!;

    private static int? ColorAttribute(XElement track, string name) => (int?)track.Elements("member")
        .Single(element => (string?)element.Attribute("name") == "Additional Attributes").Elements("int")
        .SingleOrDefault(element => (string?)element.Attribute("name") == name)?.Attribute("value");

    private static string? LoadedInstrument(XElement track)
    {
        var component = track.Descendants("member").Single(element => (string?)element.Attribute("name") == "Synth Slot")
            .Elements("member").Single(element => (string?)element.Attribute("name") == "Plugin")
            .Elements("bin").Single(element => (string?)element.Attribute("name") == "audioComponent");
        var bytes = Convert.FromHexString(string.Concat(component.Value.Where(character => !char.IsWhiteSpace(character))));
        var end = bytes.AsSpan(20).IndexOf("{\"bounds\":"u8);
        using var payload = new MemoryStream(bytes, 20, end);
        using var gzip = new GZipStream(payload, CompressionMode.Decompress);
        return JsonNode.Parse(gzip)?["zones"]?[0]?["instrument"]?["name"]?.GetValue<string>();
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
