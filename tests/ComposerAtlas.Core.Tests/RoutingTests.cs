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

internal static class RoutingTests
{
    public static async Task RunAsync()
    {
        CheckFamilies();
        CheckEditing();
        CheckModules();
        CheckAutomatic();
        var directory = Directory.CreateTempSubdirectory("composer-atlas-routing-");
        try
        {
            await CheckOldFiles(directory.FullName);
            CheckExport(directory.FullName);
        }
        finally { directory.Delete(recursive: true); }
        Console.WriteLine("PASS: instrument families, groups, hall channels, old files, modules and several returns in one archive.");
    }

    private static void CheckFamilies()
    {
        foreach (var (name, patch, plugin, family) in new (string, string, string?, InstrumentFamily?)[]
        {
            ("18V Marc Sus LITE", "x.oib", null, InstrumentFamily.Strings),
            ("Lead line", "1st Violins/02 Short/Stac.oib", null, InstrumentFamily.Strings),
            ("Double Bass", "x.oib", null, InstrumentFamily.Strings),
            ("Bass Trombone", "x.oib", null, InstrumentFamily.Brass),
            ("Bass Drum", "x.oib", null, InstrumentFamily.Percussion),
            ("Bass Clarinet", "x.oib", null, InstrumentFamily.Woodwinds),
            ("English Horn", "x.oib", null, InstrumentFamily.Woodwinds),
            ("4 Horns", "x.oib", null, InstrumentFamily.Brass),
            ("Flöte 1", "x.oib", null, InstrumentFamily.Woodwinds),
            ("Harfe", "x.oib", null, InstrumentFamily.Keys),
            ("Electric Bass", "x.oib", null, InstrumentFamily.Guitars),
            ("Vocals", "x.oib", null, InstrumentFamily.Choir),
            ("Sul Tasto Flautando", "x.oib", null, null),
            ("Warm Pad", "Warm Pad", "Retrologue", InstrumentFamily.Synths),
            ("Untitled", "x.oib", null, null),
            ("5 Basses", "06 Choir/5 Basses.nki", null, InstrumentFamily.Choir),
            ("5 Tenors", "x.nki", null, InstrumentFamily.Choir),
            ("Basses", "x.oib", null, InstrumentFamily.Strings),
            ("Groove Agent", "Groove Agent", "Groove Agent", InstrumentFamily.Percussion),
            ("The Grand 3", "The Grand 3", "The Grand 3", InstrumentFamily.Keys)
        })
        {
            var track = Track("t", name, patch) with { NativeSource = plugin is null ? null : new(plugin, "ABC", "") };
            Check(InstrumentFamilies.Detect(track) == family, $"{name} must be recognized as {family?.ToString() ?? "unknown"}.");
        }
    }

    private static void CheckEditing()
    {
        var editor = Editor("Violins", "Violas", "Trumpets", "Untitled", "Horns", "Trombones");
        editor.SetTrackRouting("1", new("My Violas", SettingMode.Individual), new HallChoice.None(), new(0, SettingMode.Inherited));
        editor.SetHalls([new("brass", "CA Brass Hall", CubaseHallPrograms.Default)]);
        editor.SetTrackRouting("4", new("", SettingMode.Locked), new HallChoice.Existing("brass"), new(0.1m, SettingMode.Locked));
        var unknown = editor.ApplyRouting(["0", "1", "2", "3", "4"], null, new HallChoice.PerGroup(), 0.2m);
        var tracks = editor.Current.Tracks;
        Check(unknown.Single().Id == "3" && tracks[3].Group is null && tracks[3].Send is null, "An unknown family must stay unchanged and be reported.");
        Check(tracks.Select(TrackRouting.GroupName).SequenceEqual(["CA Strings", "My Violas", "CA Brass", null, null, null]),
            "Inherited outputs follow the family. Individual and locked outputs and unselected tracks stay.");
        Check(tracks.Select(track => TrackRouting.ActiveHall(editor.Current, track)?.Name)
            .SequenceEqual(["CA Strings Hall", "My Violas Hall", "CA Brass Hall", null, "CA Brass Hall", null]), "Each group must use its own hall once.");
        Check(tracks[4].Send!.Level == new Setting<decimal>(0.1m, SettingMode.Locked), "A locked send must stay.");
        Throws(() => editor.SetTrackRouting("4", new("CA Brass", SettingMode.Individual), new HallChoice.None(), new(0, SettingMode.Inherited)));
        editor.UnlockRouting("4");
        Check(editor.Current.Tracks[4] is { Group.Mode: SettingMode.Individual, Send.Level.Mode: SettingMode.Individual }, "Unlocking must keep the values.");

        var halls = TrackRouting.Halls(editor.Current);
        editor.SetHalls([.. halls.Select(hall => hall.Name == "CA Strings Hall" ? hall with { Name = "Großer Saal", Program = "Large Viennese Hall 1" } : hall),
            new("spare", "Kirche", "English Chapel")]);
        editor.ApplyRouting(["0"], null, new HallChoice.PerGroup(), 0.3m);
        Check(TrackRouting.ActiveHall(editor.Current, editor.Current.Tracks[0]) is { Name: "Großer Saal", Program: "Large Viennese Hall 1" },
            "The strings must keep their renamed hall.");
        editor.ApplyRouting(["5"], "Low Brass", new HallChoice.Existing("spare"), 0.3m);
        Check(TrackRouting.GroupName(editor.Current.Tracks[5]) == "Low Brass" && editor.Current.Tracks[5].Send!.TargetId == "spare",
            "A chosen group and hall must apply to the selection.");
        Throws(() => editor.SetHalls(halls));
        Throws(() => editor.SetHalls([new("a", "Saal", "English Chapel"), new("b", "saal", "English Chapel")]));
        Throws(() => editor.SetHalls([new("a", " ", "English Chapel")]));
        Throws(() => editor.SetHalls([new("a", "Saal", "Unknown")]));
        Check(editor.Undo() && editor.Current.Tracks[5].Send is null && editor.Redo(), "Routing must be a single undo step.");

        editor = Editor("Violins");
        Check(TrackRouting.Halls(editor.Current).Count == 0, "A template without sends must not show a hall.");
        editor.ApplyRouting(["0"], null, new HallChoice.None(), 0.2m);
        Check(editor.Current.Tracks[0].Send is null && editor.Current.Halls is null, "Routing without a hall must not add one.");
        editor.ApplyRouting(["0"], null, new HallChoice.PerGroup(), 0.2m);
        editor.SaveProductionCheckpoint("with hall");
        editor.SetTrackRouting("0", new("", SettingMode.Individual), new HallChoice.None(), new(0, SettingMode.Inherited));
        Check(editor.IsHallUsed(TrackRouting.StringsHallId), "Saved versions must keep their hall channels.");
        Throws(() => editor.SetHalls([]));
    }

    private static void CheckModules()
    {
        var source = Editor("Trumpets");
        source.ApplyRouting(["0"], null, new HallChoice.PerGroup(), 0.2m);
        var module = source.CaptureModule("Brass", ["0"]);
        var target = Editor("Horns");
        target.ApplyRouting(["0"], null, new HallChoice.PerGroup(), 0.2m);
        target.InsertModule(module);
        target.InsertModule(module);
        Check(TrackRouting.Halls(target.Current).Select(hall => hall.Name).SequenceEqual(["CA Brass Hall", "CA Brass Hall 2"])
            && target.Current.Tracks.Skip(1).All(track => TrackRouting.ActiveHall(target.Current, track)?.Name == "CA Brass Hall 2"),
            "A module must bring its hall once. A different hall of the same name stays separate.");
    }

    private static void CheckAutomatic()
    {
        var selection = Editor("Violins", "Trumpets", "Untitled").Current;
        var (both, unrouted) = TrackRouting.RouteByFamily(selection, AutomaticRouting.GroupsAndHalls);
        Check(unrouted == 1 && both.Tracks.Select(TrackRouting.GroupName).SequenceEqual(["CA Strings", "CA Brass", null])
            && both.Halls!.Select(hall => hall.Name).SequenceEqual(["CA Strings Hall", "CA Brass Hall"]), "New tracks must be routed by family.");
        var groups = TrackRouting.RouteByFamily(selection, AutomaticRouting.Groups).Template;
        Check(TrackRouting.GroupName(groups.Tracks[1]) == "CA Brass" && groups.Tracks.All(track => track.Send is null), "Groups must work without halls.");
        Check(ReferenceEquals(TrackRouting.RouteByFamily(selection, AutomaticRouting.None).Template, selection), "Routing must be optional.");

        var target = Editor("Horns", "Cellos");
        target.ApplyRouting(["0", "1"], null, new HallChoice.PerGroup(), 0.2m);
        target.SetHalls(TrackRouting.Halls(target.Current).Select(hall => hall with { Program = "English Chapel" }).ToArray());
        var before = target.Current;
        target.AppendTracks(TrackRouting.RouteByFamily(selection with
        {
            Tracks = selection.Tracks.Select(track => track with { Id = "new" + track.Id, InstanceId = "new" + track.InstanceId }).ToArray(),
            Instances = selection.Instances.Select(instance => instance with { Id = "new" + instance.Id }).ToArray(),
            Halls = TrackRouting.Halls(target.Current)
        }, AutomaticRouting.GroupsAndHalls).Template);
        Check(target.Current.Halls!.SequenceEqual(before.Halls!) && TrackRouting.ActiveHall(target.Current, target.Current.Tracks[3])?.Name == "CA Brass Hall",
            "Added tracks must use the halls of the open template.");
        Check(target.Undo() && ReferenceEquals(target.Current, before), "Adding routed tracks must be one undo step.");
    }

    private static async Task CheckOldFiles(string directory)
    {
        var path = Path.Combine(directory, "old.ctemplate");
        var editor = Editor("Violins", "Violas");
        editor.ApplyRouting(["0", "1"], null, new HallChoice.PerGroup(), 0.2m);
        editor.SaveProductionCheckpoint("old");
        await TemplateFile.SaveAsync(path, editor.Current);
        Check((await TemplateFile.LoadAsync(path)).Halls!.SequenceEqual(editor.Current.Halls!), "Hall channels must survive reopening.");

        var json = JsonNode.Parse(await File.ReadAllTextAsync(path))!;
        json["formatVersion"] = 1;
        json["template"]!.AsObject().Remove("halls");
        var revision = json["template"]!["production"]!["variants"]![0]!["revisions"]![0]!["tracks"]!.AsArray();
        foreach (var track in json["template"]!["tracks"]!.AsArray().Concat(revision))
        {
            track!.AsObject().Remove("group");
            track["stringsGroup"] = new JsonObject { ["value"] = (string?)track["id"] == "0", ["mode"] = "locked" };
        }
        await File.WriteAllTextAsync(path, json.ToJsonString());
        var old = await TemplateFile.LoadAsync(path);
        Check(old.Tracks[0].Group == new Setting<string>("CA Strings", SettingMode.Locked) && old.Tracks[1].Group == new Setting<string>("", SettingMode.Locked)
            && old.Production!.Variants[0].Revisions[0].Tracks.SequenceEqual(old.Tracks)
            && TrackRouting.ActiveHall(old, old.Tracks[0])?.Name == "CA Strings Hall", "Format 1 must keep the strings routing, also in saved versions.");

        json["formatVersion"] = 4;
        await File.WriteAllTextAsync(path, json.ToJsonString());
        await ThrowsAsync(() => TemplateFile.LoadAsync(path));

        var modulePath = Path.Combine(directory, "old.cmodule");
        await TemplateModuleFile.SaveAsync(modulePath, editor.CaptureModule("Old", ["0"]));
        json = JsonNode.Parse(await File.ReadAllTextAsync(modulePath))!;
        json["formatVersion"] = 1;
        json["module"]!.AsObject().Remove("halls");
        json["module"]!["tracks"]![0]!.AsObject().Remove("group");
        json["module"]!["tracks"]![0]!["stringsGroup"] = new JsonObject { ["value"] = true, ["mode"] = "inherited" };
        await File.WriteAllTextAsync(modulePath, json.ToJsonString());
        var target = new TemplateEditor(new("Target", [], []));
        target.InsertModule(await TemplateModuleFile.LoadAsync(modulePath));
        Check(TrackRouting.GroupName(target.Current.Tracks[0]) == "CA Strings"
            && TrackRouting.ActiveHall(target.Current, target.Current.Tracks[0])?.Id == TrackRouting.StringsHallId, "An old module must keep its routing.");
    }

    private static void CheckExport(string directory)
    {
        var instruments = Directory.CreateDirectory(Path.Combine(directory, OpusCatalog.InstrumentFolder)).FullName;
        using (var file = File.Create(Path.Combine(instruments, "Short.oib")))
        {
            file.Write(new byte[20]);
            using var gzip = new GZipStream(file, CompressionMode.Compress);
            gzip.Write(Encoding.UTF8.GetBytes("""{"class":"Instrument","name":"Short","locator":"//com.eastwest.8010/Short.oit"}"""));
        }
        var editor = Editor("Violins", "Trumpets", "Flutes", "Horns", "Untitled");
        editor.SetHalls([new("room", "Raum", "Tokyo Studio"), new("plate", "Platte", "Plate At 2sec"), new("unused", "Leer", "Small Hall")]);
        editor.ApplyRouting(["0", "1", "3"], null, new HallChoice.Existing("room"), 0.5m);
        editor.ApplyRouting(["2"], null, new HallChoice.Existing("plate"), 0.25m);
        var path = Path.Combine(directory, "routing.xml");
        var template = editor.Current with { Tracks = editor.Current.Tracks.Select(track => track with { Patch = new(OpusCatalog.Library, "Short.oib") }).ToArray() };
        Check(InstrumentFamilies.Detect(template.Tracks[4]) == InstrumentFamily.Strings, "The library name must help to find the family.");
        Check(!CubaseSetupPackage.IsNeeded(template), "Own groups and halls must not need a setup package.");
        CubaseArchiveExporter.Export(template, OpusCatalogTests.Libraries(directory), path);
        var archive = XDocument.Load(path);
        var tracks = archive.Root!.Elements("list").Single(node => (string?)node.Attribute("name") == "track").Elements("obj").ToArray();
        Check(tracks.Skip(5).Select(CubaseArchiveTests.Name).SequenceEqual(["CA Strings", "CA Brass", "CA Woodwinds", "Raum", "Platte"]),
            "Each used group and hall must appear once. An unused hall must be left out.");
        var buses = tracks.Skip(5).ToDictionary(track => CubaseArchiveTests.Name(track)!, CubaseArchiveTests.InputBus);
        Check(archive.Descendants("int").Where(node => (string?)node.Attribute("name") == "Bus UID").Select(node => (string?)node.Attribute("value"))
            .GroupBy(value => value).All(uses => uses.Count() == 1 || int.Parse(uses.Key!) < 100_000), "Every return needs its own buses.");
        foreach (var (index, group, hall) in new[] { (0, "CA Strings", "Raum"), (1, "CA Brass", "Raum"), (2, "CA Woodwinds", "Platte"), (3, "CA Brass", "Raum") })
            Check(Values(tracks[index], "OutputBusValue").All(value => value == buses[group])
                && tracks[index].Descendants("member").Where(node => (string?)node.Attribute("name") == "SendFolder")
                    .Select(node => Values(node.Element("list")!.Element("item")!, "Output").Single()).All(value => value == buses[hall]),
                "Outputs and sends must address the chosen channels.");
        Check(Values(tracks[4], "OutputBusValue").All(value => !buses.ContainsValue(value)), "An unrouted track must stay on the stereo output.");
        var ids = archive.Descendants("obj").Where(node => node.Attribute("class") is not null).Attributes("ID").Select(id => id.Value).Where(id => id != "0").ToArray();
        Check(ids.Distinct().Count() == ids.Length, "Repeated channels need unique object IDs.");

        var room = State(tracks[8]);
        var plate = State(tracks[9]);
        Check(Text(room, 0).EndsWith(@"\Tokyo Studio.wav") && Text(room, 0x408) == Text(room, 0) && Text(room, 0x808) == "Tokyo Studio"
            && Text(room, 0xC0C).EndsWith(".jpg") && BitConverter.ToInt32(room, 0x100C) == 38, "The reverb must load the chosen program.");
        Check(plate.Length == room.Length - 1024 && Text(plate, 0x808) == "Plate At 2sec" && BitConverter.ToInt32(plate, 0xC08) == 0
            && BitConverter.ToInt32(plate, 0xC0C) == 38, "A program without a picture must leave out its field.");
        Check(CubaseHallPrograms.Names.Count == 25 && CubaseHallPrograms.Names.Contains(CubaseHallPrograms.Default), "All programs must be offered.");
    }

    private static byte[] State(XElement channel) => Convert.FromHexString(channel.Descendants("member")
        .Single(node => node.Elements("string").Any(name => (string?)name.Attribute("value") == "REVerence"))
        .Elements("bin").Single(node => (string?)node.Attribute("name") == "audioComponent").Value);

    private static string Text(byte[] state, int offset) => Encoding.Unicode.GetString(state, offset, 1024).Split('\0')[0];

    private static int[] Values(XElement node, string name) => node.Descendants("member").Where(member => (string?)member.Attribute("name") == name)
        .Select(member => (int)member.Elements("int").Single(value => (string?)value.Attribute("name") == "Value").Attribute("value")!).ToArray();

    private static TemplateEditor Editor(params string[] names) => new(new("Routing",
        names.Select((_, index) => new InstrumentInstance($"i{index}", "eastwest.opus")).ToArray(),
        names.Select((name, index) => Track(index.ToString(), name, "Short.oib") with { InstanceId = $"i{index}" }).ToArray()));

    private static InstrumentTrack Track(string id, string name, string patch) =>
        new(id, name, "i", 1, new(new("eastwest", "test"), patch), new("#4E79A7", SettingMode.Inherited));

    private static void Throws(Action action) => ThrowsAsync(() => { action(); return Task.CompletedTask; }).GetAwaiter().GetResult();

    private static async Task ThrowsAsync(Func<Task> action)
    {
        try { await action(); }
        catch (Exception error) when (error is InvalidOperationException or InvalidDataException or NotSupportedException) { return; }
        throw new InvalidOperationException("The change must be refused.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
