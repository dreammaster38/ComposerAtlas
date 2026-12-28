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

internal static class InsertTests
{
    private const string EqClass = "ED57BD725C60467EA64DD2F400758B6F";
    private const string RoomClass = "5653544E6924517261756D0000000000";
    private static readonly Dictionary<string, Setting<InsertChain>> NoTracks = [];
    private static readonly Dictionary<string, InsertChain> NoChannels = [];

    public static async Task RunAsync()
    {
        var eq = CapturedVst3State.Parse(["audio-in 3", "audio-in 3", "audio-out 3", "bypass 1073741824", "READY"], [1, 2], [3], effect: true)
            .CreateInsert("EQ & Co", EqClass.ToLowerInvariant());
        var room = CapturedVst3State.Parse(["audio-in 3", "audio-out 3", "event-in 1 Event Input", "READY"], [0xAB], [], effect: true)
            .CreateInsert("Room", RoomClass);
        CheckCapture(eq, room);
        CheckEditing(eq, room);
        CheckVariants(eq);
        var directory = Directory.CreateTempSubdirectory("composer-atlas-inserts-");
        try
        {
            CheckInventory(directory.FullName, eq);
            await CheckModules(directory.FullName, eq, room);
            await CheckExport(directory.FullName, eq, room);
        }
        finally { directory.Delete(recursive: true); }
        Console.WriteLine("PASS: insert effects on tracks, groups and halls, locks, modules, variants, old files, export and import.");
    }

    private static void CheckCapture(InsertEffect eq, InsertEffect room)
    {
        var slot = XElement.Parse(eq.State!);
        Check(eq.ClassId == EqClass && Field(slot, "BypassTag") == 1073746025 && Field(slot, "Audio Input Count") == 2
            && Field(slot, "Event Input Count") == 0 && Named(slot, "audioComponent").Value.Trim() == "0102"
            && Named(slot, "editController").Value.Trim() == "03" && Field(slot, "State") == 1, "The slot must carry the state and buses of the effect.");
        slot = XElement.Parse(room.State!);
        Check(!slot.Descendants().Any(node => (string?)node.Attribute("name") == "BypassTag") && Field(slot, "Event Input Count") == 1
            && !room.State!.Contains("REVerence"), "An effect without a bypass parameter must not name one.");
        Throws(() => CapturedVst3State.Parse(["audio-out 3", "READY"], [], [], effect: true));
    }

    private static void CheckEditing(InsertEffect eq, InsertEffect room)
    {
        Check(new InsertChain([eq, room]) == new InsertChain([eq, room]) && new InsertChain([eq, room]) != new InsertChain([room, eq]),
            "Chains must compare by their effects and order.");
        var editor = Editor("Violins", "Trumpets");
        editor.ApplyRouting(["0", "1"], null, new HallChoice.PerGroup(), 0.2m);
        var hall = TrackRouting.Halls(editor.Current)[0];
        var before = editor.Current;
        editor.SetInserts(Chains("0", Own(eq)), Named("CA Strings", eq, room), Named(hall.Id, eq));
        Check(editor.Current.Tracks[0].Inserts == Own(eq) && editor.Current.Tracks[1] == before.Tracks[1]
            && TrackRouting.GroupInserts(editor.Current, "CA Strings").Effects.Count == 2 && editor.Current.Halls![0].Inserts!.Effects.Single() == eq,
            "Track, group and hall must take their own chain.");
        var changed = editor.Current;
        editor.SetInserts(Chains("0", Own(eq)), Named("CA Strings", eq, room), Named(hall.Id, eq));
        Check(ReferenceEquals(changed, editor.Current), "An unchanged chain must not add an undo step.");
        Check(editor.Undo() && ReferenceEquals(editor.Current, before) && editor.Redo(), "All channels must change in one undo step.");

        editor.SetInserts(Chains("0", new(new([eq]), SettingMode.Locked)), NoChannels, NoChannels);
        Throws(() => editor.SetInserts(Chains("0", Own(room)), NoChannels, NoChannels));
        Check(editor.Current.Tracks[0].Inserts!.Value.Effects.Single() == eq, "A locked chain must stay.");
        editor.UnlockInserts("0");
        Check(editor.Current.Tracks[0].Inserts == Own(eq), "Unlocking must keep the chain.");
        editor.SetInserts(NoTracks, Named("CA Strings"), Named(hall.Id));
        Check(editor.Current.Groups is null && editor.Current.Halls![0].Inserts is null, "An empty chain must leave no channel settings.");

        var many = Enumerable.Repeat(eq, InsertChain.MaxEffects).ToArray();
        editor.SetInserts(Chains("0", Own(many)), NoChannels, NoChannels);
        Throws(() => editor.SetInserts(Chains("0", Own([.. many, eq])), NoChannels, NoChannels));
        Throws(() => editor.SetInserts(NoTracks, NoChannels, Named(hall.Id, many)));
        Throws(() => editor.SetInserts(NoTracks, NoChannels, Named("missing", eq)));
        Throws(() => editor.SetInserts(Chains("0", Own(eq with { ClassId = "x" })), NoChannels, NoChannels));
    }

    private static void CheckVariants(InsertEffect eq)
    {
        var editor = Editor("Violins");
        editor.SaveProductionCheckpoint("dry");
        var plan = editor.Current.Production!;
        editor.SetInserts(Chains("0", new(new([eq]), SettingMode.Locked)), NoChannels, NoChannels);
        var difference = ProductionComparison.Compare(plan.Variants[0].Revisions[0], editor.WorkingRevision()).Single();
        Check(difference.Field == ProductionField.Inserts && difference.Left is null, "The comparison must name the changed effects.");
        Throws(() => editor.RestoreProductionRevision(plan.ActiveVariantId, plan.Variants[0].Revisions[0].Id));
        editor.UnlockInserts("0");
        editor.RestoreProductionRevision(plan.ActiveVariantId, plan.Variants[0].Revisions[0].Id);
        Check(editor.Current.Tracks[0].Inserts is null, "Restoring a version must restore its effects.");
    }

    private static void CheckInventory(string directory, InsertEffect eq)
    {
        var path = Path.Combine(directory, "inventory.json");
        var module = Path.Combine(directory, "EQ.vst3");
        File.WriteAllText(module, "");
        var effect = new { classId = EqClass, name = "EQ & Co", vendor = "Vendor", version = "1", modulePath = module };
        var synth = effect with { classId = RoomClass, name = "Synth" };
        File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(new
        {
            protocolVersion = 1, folders = new object[] { new { root = "a", instruments = new[] { synth } }, new { root = "b", instruments = new[] { synth }, effects = new[] { effect } } }
        }));
        Check(PluginAtlasInventory.Read(path).Single().Name == "Synth" && PluginAtlasInventory.ReadEffects(path).Single().ClassId == EqClass,
            "Effects must be listed apart from instruments. Folders written by an older version have none.");
        Check(PluginAtlasInventory.ReadEffects(Path.Combine(directory, "none.json")).Length == 0, "Effects must be optional without Plugin Atlas.");

        var database = Path.Combine(directory, "effects.sqlite3");
        using (var store = new OpusCatalogStore(database))
            store.SaveEffectState(eq, "1.0");
        using (var store = new OpusCatalogStore(database))
            Check(store.ReadEffectState(EqClass, "1.0") == eq && store.ReadEffectState(EqClass, "1.1") is null
                && store.ReadDefaultState(EqClass, "1.0") is null, "The state of an effect must be kept per version.");
    }

    private static async Task CheckModules(string directory, InsertEffect eq, InsertEffect room)
    {
        var author = Editor("Violins", "Violas", "Cellos");
        author.ApplyRouting(["0", "1", "2"], null, new HallChoice.None(), 0.2m);
        var first = author.CaptureModule("Strings", ["0", "1", "2"]);
        var target = new TemplateEditor(new("Target", [], []));
        target.InsertModule(first);
        var ids = target.Current.Tracks.Select(track => track.Id).ToArray();
        target.SetInserts(new Dictionary<string, Setting<InsertChain>>
        {
            [ids[1]] = Own(room), [ids[2]] = new(new([room]), SettingMode.Locked)
        }, NoChannels, NoChannels);

        author.SetInserts(new[] { "0", "1", "2" }.ToDictionary(id => id, _ => new Setting<InsertChain>(new([eq]), SettingMode.Inherited)),
            Named("CA Strings", eq), NoChannels);
        var path = Path.Combine(directory, "strings.cmodule");
        await TemplateModuleFile.SaveAsync(path, author.CaptureModule("Strings", ["0", "1", "2"], first));
        var second = await TemplateModuleFile.LoadAsync(path);
        var before = target.Current;
        var preview = target.PreviewModuleUpdate(ids[0], second);
        Check(ReferenceEquals(target.Current, before) && preview.Changes.All(change => change.Field == ModuleField.Inserts)
            && preview.Changes.Select(change => change.Mode).SequenceEqual([ModuleChangeMode.Inherited, ModuleChangeMode.Individual, ModuleChangeMode.Locked]),
            "A preview must leave the template alone and tell inherited, individual and locked effects apart.");
        target.ApplyModuleUpdate(preview, preview.Changes.Where(change => change.Mode == ModuleChangeMode.Locked));
        Check(target.Current.Tracks.Select(track => track.Inserts!.Value.Effects.Single()).SequenceEqual([eq, room, room]),
            "Only the inherited chain may change without a choice.");
        Check(target.Current.Groups is null, "A module must not change the effects of a group in use.");
        preview = target.PreviewModuleUpdate(ids[0], second);
        target.ApplyModuleUpdate(preview, preview.Changes);
        Check(target.Current.Tracks.Select(track => track.Inserts!.Value.Effects.Single()).SequenceEqual([eq, eq, room]),
            "A chosen change must replace the individual chain, but never a locked one.");

        var fresh = new TemplateEditor(new("Fresh", [], []));
        fresh.InsertModule(second);
        Check(TrackRouting.GroupInserts(fresh.Current, "CA Strings").Effects.Single() == eq, "A new group must bring its effects.");
    }

    private static async Task CheckExport(string directory, InsertEffect eq, InsertEffect room)
    {
        var instruments = Directory.CreateDirectory(Path.Combine(directory, OpusCatalog.InstrumentFolder)).FullName;
        using (var file = File.Create(Path.Combine(instruments, "Short.oib")))
        {
            file.Write(new byte[20]);
            using var gzip = new GZipStream(file, CompressionMode.Compress);
            gzip.Write(Encoding.UTF8.GetBytes("""{"class":"Instrument","name":"Short","locator":"//com.eastwest.8010/Short.oit"}"""));
        }
        var editor = Editor("Violins", "Trumpets", "Violas");
        editor.ApplyRouting(["0", "1"], null, new HallChoice.PerGroup(), 0.2m);
        var hall = TrackRouting.Halls(editor.Current)[0];
        var open = new InsertEffect("Open", "ABCDEF01234567890011223344556677");
        editor.SetInserts(Chains("0", Own(eq, open, room, eq)), Named("CA Strings", room), Named(hall.Id, eq with { State = null }));

        Check(MissingEffects.Find(editor.Current).Select(effect => effect.PluginName).SequenceEqual(["Open", "EQ & Co"]),
            "Each effect without a state must be found once.");
        var template = MissingEffects.Apply(editor.Current, new Dictionary<string, InsertEffect> { [EqClass] = eq });
        Check(template.Halls![0].Inserts!.Effects.Single() == eq && MissingEffects.Find(template).Single() == open, "Loaded states must reach every channel.");
        Check(editor.Current.Halls![0].Inserts!.Effects.Single().State is null, "The open template must stay unchanged.");
        var review = CubaseExportValidation.Review(template, OpusCatalogTests.Libraries(directory), true, true, effectClasses: new HashSet<string> { EqClass });
        Check(review.ReadyTemplate.Tracks.Count == 3 && review.Issues.Select(issue => (issue.TrackName, issue.Kind, issue.Detail)).SequenceEqual(
            [("Violins", CubaseExportIssueKind.MissingEffect, "Open"), ("Violins", CubaseExportIssueKind.UnverifiedEffect, "Room"),
                ("CA Strings", CubaseExportIssueKind.UnverifiedEffect, "Room")]), "The review must name the channel and the effect without blocking tracks.");

        var saved = Path.Combine(directory, "inserts.ctemplate");
        await TemplateFile.SaveAsync(saved, template);
        var reopened = await TemplateFile.LoadAsync(saved);
        Check(reopened.Tracks.SequenceEqual(template.Tracks) && reopened.Groups!.SequenceEqual(template.Groups!)
            && reopened.Halls!.SequenceEqual(template.Halls), "Effects and their states must survive reopening.");

        var output = Path.Combine(directory, "inserts.xml");
        CubaseArchiveExporter.Export(reopened, OpusCatalogTests.Libraries(directory), output);
        var archive = XDocument.Load(output);
        var tracks = archive.Root!.Elements("list").Single(node => (string?)node.Attribute("name") == "track").Elements("obj").ToArray();
        var folders = tracks.Select(track => track.Descendants("member").Where(node => (string?)node.Attribute("name") == "InsertFolder")
            .Select(Effects).ToArray()).ToArray();
        Check(folders[0].Length == 2 && folders[0].All(chain => chain.SequenceEqual(["EQ & Co", "Room", "EQ & Co", .. new string?[13]])),
            "An instrument track must list its chain at the channel and at the output, without the effect that could not be loaded.");
        Check(folders[1].Concat(folders[2]).All(chain => chain.All(name => name is null)), "Other tracks must stay without effects.");
        Check(tracks.Skip(3).Zip(folders.Skip(3)).ToDictionary(item => CubaseArchiveTests.Name(item.First)!, item => string.Join(",", item.Second.Single().OfType<string>()))
            is var returns && returns["CA Strings"] == "Room" && returns["CA Brass"] == "" && returns["CA Strings Hall"] == "REVerence,EQ & Co"
            && returns["CA Brass Hall"] == "REVerence", "Group effects start in the first slot, hall effects follow the reverb.");
        Check(!archive.Descendants().Any(node => node.Name.LocalName is "item" or "list" or "bin" && node.IsEmpty && node.Attribute("value") is null),
            "Cubase rejects self-closing items and states.");
        var runtime = tracks.Select(track => track.Descendants("int").Where(node => (string?)node.Attribute("name") == "RuntimeID")
            .Select(node => (string)node.Attribute("value")!).ToHashSet()).ToArray();
        Check(runtime.SelectMany(ids => ids).GroupBy(id => id).All(uses => uses.Count() == 1), "Channels must not share runtime IDs.");
        var slots = tracks[0].Descendants("member").First(node => (string?)node.Attribute("name") == "InsertFolder").Descendants("int")
            .Where(node => (string?)node.Attribute("name") == "RuntimeID").Select(node => (string)node.Attribute("value")!).ToArray();
        Check(slots.Distinct().Count() == slots.Length, "Each slot needs its own runtime IDs, also for a repeated effect.");

        var imported = CubaseArchiveImporter.Import(output);
        Check(imported.Template.Tracks[0].Inserts == Own(eq, room, eq) && imported.Template.Tracks[1].Inserts is null && imported.UnreadInserts.Count == 0,
            "Import must read the effects with their states.");
        await CheckNative(directory, output, eq, room);

        archive.Descendants("bin").First(node => (string?)node.Parent!.Elements("string").FirstOrDefault(name =>
            (string?)name.Attribute("name") == "Plugin Name")?.Attribute("value") == "Room").Remove();
        archive.Save(output);
        Check(CubaseArchiveImporter.Import(output) is { UnreadInserts: ["Violins"], Template.Tracks.Count: 3 }, "Effects that cannot be read must be reported.");
        var broken = template with { Tracks = [template.Tracks[0] with { Inserts = Own(eq with { ClassId = RoomClass }) }] };
        Throws(() => CubaseArchiveExporter.Export(broken, OpusCatalogTests.Libraries(directory), output));
    }

    private static async Task CheckNative(string directory, string archive, InsertEffect eq, InsertEffect room)
    {
        // Stored Cubase tracks contain their inserts. The chain of the template decides which ones are exported.
        var native = CubaseArchiveImporter.Import(archive, preferNativeStates: true).Template;
        Check(native.Tracks[0] is { NativeSource: not null } && native.Tracks[0].Inserts == Own(eq, room, eq), "A native track must show its effects.");
        var editor = new TemplateEditor(new("Native", [], []));
        editor.AddSavedVst3Preset(new("Preset", native.Tracks[0].Patch, 1, native.Tracks[0].NativeSource!));
        Check(editor.Current.Tracks[0].Inserts == Own(eq, room, eq), "A saved instrument must bring its effects.");

        var old = Path.Combine(directory, "old.ctemplate");
        editor = new TemplateEditor(native with { Tracks = native.Tracks.Select(track => track with { Inserts = null }).ToArray() });
        editor.SaveProductionCheckpoint("old");
        await TemplateFile.SaveAsync(old, editor.Current);
        var json = JsonNode.Parse(await File.ReadAllTextAsync(old))!;
        json["formatVersion"] = 2;
        await File.WriteAllTextAsync(old, json.ToJsonString());
        editor = new TemplateEditor(await TemplateFile.LoadAsync(old));
        Check(editor.Current.Tracks[0].Inserts == Own(eq, room, eq)
            && editor.Current.Production!.Variants[0].Revisions[0].Tracks.SequenceEqual(editor.Current.Tracks), "An old file must show the effects of its native tracks.");

        var id = editor.Current.Tracks[0].Id;
        var output = Path.Combine(directory, "native.xml");
        foreach (var chain in new[] { Own(room), Own() })
        {
            editor.SetInserts(Chains(id, chain), NoChannels, NoChannels);
            CubaseArchiveExporter.Export(editor.Current, null, output);
            Check(XDocument.Load(output).Root!.Elements("list").Single(node => (string?)node.Attribute("name") == "track").Elements("obj").First()
                .Descendants("member").Where(node => (string?)node.Attribute("name") == "InsertFolder").All(folder =>
                    Effects(folder).OfType<string>().SequenceEqual(chain.Value.Effects.Select(effect => effect.PluginName))),
                "Removed effects must not return from the stored track.");
        }
    }

    private static string?[] Effects(XElement folder) => folder.Elements("list").Single().Elements("item").Select(slot =>
        (string?)slot.Elements("member").FirstOrDefault(node => (string?)node.Attribute("name") == "Plugin")?.Elements("string")
            .Single(node => (string?)node.Attribute("name") == "Plugin Name").Attribute("value")).ToArray();

    private static Setting<InsertChain> Own(params InsertEffect[] effects) => new(new(effects), SettingMode.Individual);

    private static Dictionary<string, Setting<InsertChain>> Chains(string id, Setting<InsertChain> chain) => new() { [id] = chain };

    private static Dictionary<string, InsertChain> Named(string channel, params InsertEffect[] effects) => new() { [channel] = new(effects) };

    private static XElement Named(XElement slot, string name) => slot.Descendants().Single(node => (string?)node.Attribute("name") == name);

    private static long Field(XElement slot, string name) => (long)Named(slot, name).Attribute("value")!;

    private static TemplateEditor Editor(params string[] names) => new(new("Inserts",
        names.Select((_, index) => new InstrumentInstance($"i{index}", "eastwest.opus")).ToArray(),
        names.Select((name, index) => new InstrumentTrack(index.ToString(), name, $"i{index}", 1, new(OpusCatalog.Library, "Short.oib"),
            new("#4E79A7", SettingMode.Inherited))).ToArray()));

    private static void Throws(Action action)
    {
        try { action(); }
        catch (Exception error) when (error is InvalidOperationException or InvalidDataException) { return; }
        throw new InvalidOperationException("The change must be refused.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
