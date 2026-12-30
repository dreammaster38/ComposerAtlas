// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Xml.Linq;
using ComposerAtlas.Core.Export;

namespace ComposerAtlas.Core.Tests;

internal static class InstrumentPickerTests
{
    private const string ClassId = "ABCDEF01234567890011223344556677";

    public static void Run()
    {
        CheckGrouping();
        CheckVendors();
        CheckCapturedState();
        CheckSavedSearches();
        Console.WriteLine("PASS: instrument picker search, grouping, folder tracks and direct XML from captured VST3 states.");
    }

    private static void CheckSavedSearches()
    {
        var searches = new SavedSearches(null);
        Check(searches.Terms.Length == 0 && searches.Add("  ") is null, "An empty search must not be kept.");
        Check(searches.Add(" Stormdrum   3 ") == "Stormdrum 3" && searches.Add("audio imperia") == "audio imperia"
            && searches.Add("STORMDRUM 3") == "Stormdrum 3" && searches.Terms.SequenceEqual(["audio imperia", "Stormdrum 3"]),
            "Kept searches must be sorted and unique without regard to case and spaces.");
        Check(searches.Contains("stormdrum  3 ") && !searches.Contains("stormdrum"), "A kept search must be found by its whole text only.");
        Check(new SavedSearches(searches.ToString().Replace("\n", "\r\n")).Terms.SequenceEqual(searches.Terms), "Kept searches must survive a restart.");
        Check(searches.Remove("Stormdrum 3") && !searches.Remove("Stormdrum 3") && searches.Terms.SequenceEqual(["audio imperia"]),
            "Removing a search must keep the others.");

        var strings = new StoredPatch("Legato", new(new("eastwest", "strings"), "Violins/Legato.oib"), false, false, true, LibraryName: "Strings");
        var vendors = new Dictionary<string, string>();
        Check(InstrumentPicker.Matches(strings, ["EASTWEST", "violins"], vendors) && InstrumentPicker.Matches(strings, [], vendors)
            && !InstrumentPicker.Matches(strings, ["eastwest", "steinberg"], vendors), "All terms must match name, vendor or description.");
    }

    private static void CheckGrouping()
    {
        PickerEntry Entry(string name, PickerKind kind, string vendor, string library, string path, bool bound = false, bool? available = true) =>
            PickerEntry.FromPatch(new(name, new(new("test", kind.ToString()), path), false, false, available, HasBoundState: bound), kind, vendor, library);
        PickerEntry[] entries =
        [
            Entry("Zebra", PickerKind.Plugin, "Acme", "Zebra", "Zebra"), Entry("Alpha", PickerKind.Plugin, "acme", "Alpha", "Alpha"),
            Entry("Legato", PickerKind.Opus, "EastWest", "Strings", "1st Violins/Long/Legato.oib"),
            Entry("Spiccato", PickerKind.Opus, "EastWest", "Strings", "1st Violins/Short/Spiccato.oib", available: false),
            Entry("Horn", PickerKind.Kontakt, "Audio Imperia", "Nucleus", "Brass/Horn.nki"),
            Entry("Tuba", PickerKind.Kontakt, "Audio Imperia", "Nucleus", "Brass/Tuba.nki", bound: true)
        ];
        Check(InstrumentPicker.Filter(entries, "violins LEG").Single().Patch.Name == "Legato"
            && InstrumentPicker.Filter(entries, "nucleus").Length == 2, "All terms must match name, vendor, library or folder.");
        var presets = entries.Append(Entry("Init", PickerKind.Opus, "EastWest", "Strings", "Init.oib"))
            .Append(Entry("Mine", PickerKind.SavedPreset, "EastWest", "Opus", "id")).ToArray();
        Check(InstrumentPicker.Tree(presets, "") is [_, _, { Entries: [{ Patch.Name: "Mine" }] }]
            && InstrumentPicker.Tree(presets, "Zz saved") is [_, _, { Entries.Count: 0, Children: [{ Name: "Zz saved", Count: 1 }, { Name: "Strings" }] }],
            "Saved presets must form their own group before the libraries.");
        var tree = InstrumentPicker.Tree(presets.SkipLast(1), "Saved");
        Check(tree.Select(node => node.Name).SequenceEqual(["Acme", "Audio Imperia", "EastWest"]) && tree[0].Children.Count == 0
            && tree[0].Entries.Select(entry => entry.Patch.Name).SequenceEqual(["Alpha", "Zebra"]), "Plug-ins must follow directly below their vendor.");
        Check(tree[1].Children.Single() is { Name: "Nucleus", Count: 2 } nucleus && nucleus.Children.Single() is { Name: "Brass", Key: "/Audio Imperia/Nucleus/Brass" }
            && tree[2] is { Count: 3, Entries.Count: 0 } && tree[2].Children.Single() is { Name: "Strings", Children.Count: 2 } strings
            && strings.Entries.Single().Patch.Name == "Init", "Patches must be listed by vendor, library and folder.");
        Check(entries[2].Patch.ToString() == "Legato, 1st Violins/Long/Legato.oib"
            && new InstrumentTrack("1", "Solo", "a", 1, entries[2].Patch.Reference, new("#000000", SettingMode.Inherited)).ToString()
                == "Solo, 1st Violins/Long/Legato.oib"
            && new InsertEffect("Studio EQ", ClassId).ToString() == "Studio EQ", "Screen readers must read the names of list entries.");
        Check(InstrumentPicker.Vendors(entries).SequenceEqual(["Acme", "Audio Imperia", "EastWest"])
            && InstrumentPicker.Filter(entries, "", "Acme").Length == 2, "Every vendor is one category.");
        var library = InstrumentPicker.Group(entries, PickerGrouping.Library);
        Check(library.Select(group => group.Name).SequenceEqual(
                ["Acme", "Audio Imperia · Nucleus · Brass", "EastWest · Strings · 1st Violins/Long", "EastWest · Strings · 1st Violins/Short"])
            && library[0].Entries[0].Patch.Name == "Alpha", "Library groups must keep folders apart and sort their entries.");
        Check(InstrumentPicker.Group(entries, PickerGrouping.Vendor).Length == 3
            && InstrumentPicker.Group(entries, PickerGrouping.Type).Select(group => group.Type).SequenceEqual([PickerType.Plugin, PickerType.Patch]),
            "Entries must group by vendor and type.");
        Check(entries.Where(entry => !entry.Selectable).Single().Patch.Name == "Spiccato", "Only missing patches are unavailable.");

        var selection = new PickerSelectionSet();
        selection.Toggle(entries[4]);
        selection.ToggleGroup("Nucleus · Brass", [entries[4], entries[5]]);
        selection.ToggleGroup("Violins", [entries[2], entries[3]]);
        selection.Toggle(entries[0]);
        selection.Toggle(entries[3]);
        Check(selection.Count == 4 && selection.Folder(entries[4]) == "Brass" && selection.Folder(entries[5]) == "Brass"
            && selection.Folder(entries[2]) is null && selection.Folder(entries[0]) is null && !selection.Contains(entries[3]),
            "Only a group with several available entries becomes a folder.");
        selection.Toggle(entries[5]);
        selection.ToggleGroup("Nucleus · Brass", [entries[4], entries[5]]);
        selection.ToggleGroup("Nucleus · Brass", [entries[4], entries[5]]);
        Check(selection.Count == 2, "A second click on a complete group must clear it.");
        selection.ToggleGroup("Plug-ins", [entries[0], entries[1], entries[2]]);
        Check(selection.Folder(entries[1]) == "Plug-ins", "A mixed group must keep its title.");

        var vendor = InstrumentPicker.Tree([.. presets, Entry("Staccato", PickerKind.Opus, "EastWest", "Strings", "1st Violins/Long/Staccato.oib"),
            Entry("Cello", PickerKind.Opus, "EastWest", "Strings", "Celli/Cello.oib"), Entry("Bass", PickerKind.Opus, "EastWest", "Strings", "Celli/Bass.oib")],
            "Saved").Single(node => node.Name == "EastWest");
        var all = vendor.AllEntries().ToArray();
        Check(all.Length == vendor.Count && all.Length == 7, "A vendor must contain the entries of all its libraries.");
        selection.Clear();
        selection.Toggle(all.Single(entry => entry.Patch.Name == "Cello"));
        selection.ToggleLibraries(all);
        Check(selection.Count == 6 && !selection.Contains(entries[3])
            && all.Where(entry => entry.Folder == "Celli").All(entry => selection.Folder(entry) == "Celli")
            && all.Where(entry => entry.Folder == "1st Violins/Long").All(entry => selection.Folder(entry) == "1st Violins/Long"),
            "Ticking a vendor must complete the selection and keep a folder per library folder.");
        selection.ToggleLibraries(all);
        Check(selection.Count == 0, "A second click on a complete vendor must clear it.");
    }

    private static void CheckVendors()
    {
        var vendors = InstrumentPicker.PluginVendors(
            [new(ClassId.ToLowerInvariant(), "Synth", "Acme", "1", ""), new(OpusCatalog.OpusClassId, "Opus", "East West", "1", "")]);
        string VendorOf(LibraryReference library, string? plugin = null) =>
            InstrumentPicker.VendorOf(new("X", new(library, "X"), false, false, null, NativePluginName: plugin), vendors);
        Check(VendorOf(new("plugin-atlas", ClassId)) == "Acme" && VendorOf(OpusCatalog.Library) == "EastWest"
            && VendorOf(new("plugin-atlas", OpusCatalog.OpusClassId)) == "EastWest" && VendorOf(KontaktCatalog.Nucleus) == "Audio Imperia"
            && VendorOf(RetrologueCatalog.Library) == "Steinberg Media Technologies", "Plug-ins and their patches must share one vendor.");
        PickerEntry Entry(LibraryReference library, string path) =>
            PickerEntry.FromPatch(new("X", new(library, path), false, false, null), vendors);
        Check(Entry(OpusCatalog.Library, "1st Violins/Long/X.oib") is { Kind: PickerKind.Opus, Folder: "1st Violins/Long" }
            && Entry(KontaktCatalog.Nucleus, "01 Multi/01 Solo/X.nki") is { Kind: PickerKind.Kontakt, Folder: "01 Multi/01 Solo" }
            && Entry(RetrologueCatalog.Library, "X").Kind == PickerKind.Retrologue
            && Entry(new("plugin-atlas", ClassId), "X").Kind == PickerKind.Plugin
            && Entry(new("vst3", ClassId), "X").Kind == PickerKind.SavedPreset, "The library determines the kind and folder.");
        Check(VendorOf(new("vst3", ClassId), "Synth") == "Acme" && VendorOf(new("vst3", "unknown"), "Lost Synth") == "Lost Synth",
            "Saved presets use the plug-in vendor or, without Plugin Atlas, the plug-in name.");
    }

    private static void CheckPatchStates(NativeInstrumentSource source)
    {
        var database = Path.Combine(Path.GetTempPath(), $"composer-atlas-{Guid.NewGuid():N}.sqlite3");
        try
        {
            var patch = new PatchReference(KontaktCatalog.Nucleus, "Choir/Ä.nki");
            using (var store = new OpusCatalogStore(database))
            {
                store.SavePatchState(patch, "1", source with { ArchiveEntry = "old" });
                store.SavePatchState(patch, "2", source);
            }
            using var reopened = new OpusCatalogStore(database);
            Check(reopened.ReadPatchState(patch, "2") == source, "A loaded patch must survive reopening unchanged.");
            Check(reopened.ReadPatchState(patch, "1") is null && reopened.ReadPatchState(patch with { RelativePath = "B.nki" }, "2") is null,
                "A changed or different patch file must be loaded again.");
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(database);
        }
    }

    private static void CheckFolders(NativeInstrumentSource source, string output)
    {
        var editor = new TemplateEditor(new("Folders", [], []));
        var reference = new PatchReference(new("plugin-atlas", ClassId), "Synth");
        foreach (var name in new[] { "A", "B", "C", "D", "E" })
            editor.AddSavedVst3Preset(new(name, reference, 1, source));
        var folders = new[] { "Brass & Co", null, "Strings", "Brass & Co", "Strings" };
        var template = editor.Current with { Tracks = [.. editor.Current.Tracks.Select((track, index) => track with { Folder = folders[index] })] };
        CubaseArchiveExporter.Export(template, null, output);

        var archive = XDocument.Load(output);
        var list = archive.Root!.Elements("list").Single();
        Check(list.Elements().Select(element => (string?)element.Attribute("class") ?? element.Name.LocalName).SequenceEqual(
            ["MFolderTrack", "item", "item", "MInstrumentTrackEvent", "MFolderTrack", "item", "item"]), "Folders must take the place of their first track.");
        var folder = list.Elements("obj").First();
        Check(folder.Descendants("list").First().Elements("obj").Attributes("ID").Select(id => id.Value)
            .SequenceEqual(folder.ElementsAfterSelf().Take(2).Attributes("value").Select(value => value.Value)), "Folder members must be listed by ID.");
        var ids = archive.Descendants("obj").Where(element => element.Attribute("class") is not null).Attributes("ID").Select(id => id.Value).ToArray();
        Check(ids.Length == ids.Distinct().Count(), "Folder IDs must be unique.");
        var imported = CubaseArchiveImporter.Import(output);
        Check(imported.SkippedTracks.Count == 0 && imported.Template.Tracks.Select(track => $"{track.Folder}/{track.Name}")
            .SequenceEqual(["Brass & Co/A", "Brass & Co/D", "/B", "Strings/C", "Strings/E"]), "Folders must survive a round trip.");
    }

    private static void CheckColors(NativeInstrumentSource source, string output)
    {
        var editor = new TemplateEditor(new("Colors", [], []));
        foreach (var path in new[] { "Brass/A", "Brass/B", "Harp/C", "Harp/D", "Synth" })
            editor.AddSavedVst3Preset(new(path, new(new("vendor", "library"), path), 1, source));
        var palette = CubaseTrackPalette.Default.Colors;
        InstrumentTrack[] plain = [.. editor.Current.Tracks.Select((track, index) => track with { Folder = index < 2 ? "Brass" : null })];
        static string Vendor(InstrumentTrack track) => "V";
        var colored = TrackColors.Assign(plain, [], palette, Vendor);
        Check(colored.All(track => track.Color.Mode == SettingMode.Individual && palette.Contains(track.Color.Value))
            && colored[0].Color == colored[1].Color && colored[2].Color == colored[3].Color
            && colored.Select(track => track.Color.Value).Distinct().Count() == 3, "Each group must get its own color.");

        var manual = colored[2] with { Color = new("#123456", SettingMode.Locked) };
        var continued = TrackColors.Assign(plain, [colored[0], manual], palette, Vendor);
        Check(continued[0].Color == colored[0].Color && continued[2].Color.Value == "#123456"
            && continued[4].Color.Value != colored[0].Color.Value, "Added tracks must continue the colors of their group.");
        var many = TrackColors.Assign([.. Enumerable.Range(0, 16).Select(index => plain[4] with { Folder = $"{index}" })],
            [], palette, Vendor);
        Check(many.Select(track => track.Color.Value).Distinct().Count() == 16, "The whole palette must be used before a color repeats.");

        Check(TrackColors.Assign([plain[4]], [colored[4]], palette, Vendor)[0].Color == colored[4].Color
            && TrackColors.Assign([plain[4]], [colored[4]], palette, track => track.Id == plain[4].Id && track.Color.Mode == SettingMode.Inherited ? "W" : "V")[0].Color
                != colored[4].Color, "Plug-ins added one by one must share the color of their vendor.");

        // One differing track must not change the folder color. Inherited colors leave the folder uncolored.
        colored[1] = colored[1] with { Folder = "Mixed" };
        colored[2] = colored[2] with { Folder = "Mixed", Color = new("#E53636", SettingMode.Individual) };
        colored[3] = colored[3] with { Folder = "Mixed", Color = new("#E53636", SettingMode.Individual) };
        colored[4] = colored[4] with { Folder = "Plain", Color = new("#4E79A7", SettingMode.Inherited) };
        CubaseArchiveExporter.Export(editor.Current with { Tracks = colored }, null, output);
        var folders = XDocument.Load(output).Descendants("obj").Where(element => (string?)element.Attribute("class") == "MFolderTrack")
            .Select(element => (int?)element.Elements("member").Single().Elements("int")
                .FirstOrDefault(field => (string?)field.Attribute("name") == "Farb")?.Attribute("value")).ToArray();
        Check(folders.SequenceEqual([palette.ToList().IndexOf(colored[0].Color.Value), 0, null]), "A folder must take the common color of its tracks.");
        Check(CubaseArchiveImporter.Import(output).Template.Tracks.Select(track => track.Color).SequenceEqual(colored.Select(track => track.Color)),
            "Track colors must survive a round trip.");
    }

    private static void CheckCapturedState()
    {
        var captured = CapturedVst3State.Parse(
            ["plug-in chatter", "audio-in 3", "audio-out 3", "audio-out 524288", "event-in 16 MIDI Input", "READY"], [1, 2, 0xAB], [0xCD]);
        var source = captured.CreateInstrument("Synth & Co", ClassId.ToLowerInvariant());
        Check(source.ClassId == ClassId && source.PluginName == "Synth & Co", "The captured track must carry the plug-in identity.");

        var directory = Directory.CreateTempSubdirectory("composer-atlas-picker-");
        var output = Path.Combine(directory.FullName, "direct.xml");
        var database = Path.Combine(directory.FullName, "states.sqlite3");
        try
        {
            using (var store = new OpusCatalogStore(database))
            {
                store.SaveDefaultState(source with { PluginName = "Old" }, "0.9");
                store.SaveDefaultState(source, "1.0");
            }
            using (var store = new OpusCatalogStore(database))
                Check(store.ReadDefaultState(ClassId, "1.0") == source && store.ReadDefaultState(ClassId, "0.9") is null
                    && store.SearchNativePresets("").Length == 0, "Only the current version is cached, apart from the user's presets.");

            var editor = new TemplateEditor(new("Picker", [], []));
            var reference = new PatchReference(new("plugin-atlas", ClassId), "Synth & Co");
            editor.AddSavedVst3Preset(new("Lead", reference, 1, source));
            editor.AddSavedVst3Preset(new("Bass", reference, 1, source));
            Check(!CubaseSetupPackage.IsNeeded(editor.Current),
                "Captured instruments must export as plain XML without the Opus library.");
            CubaseArchiveExporter.Export(editor.Current, null, output);

            var archive = XDocument.Load(output);
            Check(!archive.Descendants().Any(element => element.Name.LocalName is "item" or "list" && element.IsEmpty && !element.Attributes("value").Any()),
                "Cubase rejects self-closing items and empty lists.");
            var tracks = archive.Root!.Elements("list").Single();
            Check(tracks.Descendants("obj").Count(element => (string?)element.Attribute("class") == "QCDestinationValue") == 16
                && tracks.Descendants("int").Where(element => (string?)element.Attribute("name") == "ParameterTag")
                    .All(tag => (int)tag.Attribute("value")! == -1), "Quick controls must be present but unassigned.");
            var ids = archive.Descendants("obj").Where(element => element.Attribute("class") is not null)
                .Attributes("ID").Select(id => id.Value).Where(id => id != "0").ToArray();
            Check(ids.Length == ids.Distinct().Count() && archive.Descendants("obj").Where(element => element.Attribute("class") is null)
                .Attributes("ID").All(id => id.Value == "0" || ids.Contains(id.Value)), "Object references must stay valid.");
            Check(!archive.Descendants("string").Attributes("value").Any(value => value.Value.Contains("Opus")
                || value.Value.Contains(OpusCatalog.OpusClassId)), "No Opus settings may leak into another plug-in.");
            var slot = archive.Descendants("member").First(element => (string?)element.Attribute("name") == "Synth Slot");
            XElement Named(string name) => slot.Descendants().First(element => (string?)element.Attribute("name") == name);
            Check(Named("audioComponent").Value.Trim() == "0102AB" && Named("editController").Value.Trim() == "CD"
                && (int)Named("Audio Input Count").Attribute("value")! == 1 && (int)Named("Audio Output Count").Attribute("value")! == 2
                && (int)Named("Event Output Count").Attribute("value")! == 0 && Named("Output Channels").Elements("item").Count() == 2,
                "State and bus layout must match the plug-in.");
            Check((int)Named("Editor Size Count").Attribute("value")! == 0
                && !slot.Descendants("int").Any(element => (string?)element.Attribute("name") == "Editor Width"),
                "The editor size of the reference instrument must not be reused.");
            Check(Named("Audio Output Arrangement").Elements("item").Last().Descendants("item").Single().Attribute("value")!.Value == "524288",
                "A mono output must keep its speaker.");

            var imported = CubaseArchiveImporter.Import(output).Template.Tracks;
            Check(imported.Select(track => track.Name).SequenceEqual(["Lead", "Bass"])
                && imported.All(track => track.NativeSource?.ClassId == ClassId), "The generated archive must import again.");
            CheckFolders(source, output);
            CheckColors(source, output);
            CheckPatchStates(source);
        }
        finally
        {
            File.Delete(output);
            File.Delete(database);
            directory.Delete();
        }
        try
        {
            CapturedVst3State.Parse(["audio-out 3", "READY"], [], []);
            throw new InvalidOperationException("An effect without event input must be rejected.");
        }
        catch (InvalidDataException) { }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
