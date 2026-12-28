// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.


using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Text;
using System.Xml.Linq;
using System.Xml.Schema;
using ComposerAtlas.Core.Export;

namespace ComposerAtlas.Core.Tests;

/// <summary>Checks the export for Cubase Artist and that the export for Cubase Pro does not change with it.</summary>
internal static class DawProjectTests
{
    private const string SynthClass = "CC3695D88FE74881B46E6CCFFB291CFF";
    private const string EqClass = "ED57BD725C60467EA64DD2F400758B6F";

    public static void Run([CallerFilePath] string source = "")
    {
        var schemas = Path.Combine(Path.GetDirectoryName(source)!, "DawProject");
        var directory = Directory.CreateTempSubdirectory("composer-atlas-dawproject-");
        try
        {
            var template = CreateTemplate(directory.FullName);
            CheckProject(template, directory.FullName, schemas);
            CheckReview(template, directory.FullName);
        }
        finally { directory.Delete(recursive: true); }
        Console.WriteLine("PASS: DAWproject for Cubase Artist with folders, groups, halls, sends, inserts and plug-in states. Cubase Pro keeps REVerence.");
    }

    /// <summary>Three tracks. The first and the last share a folder, the synthesizer has its own state.</summary>
    private static Template CreateTemplate(string directory)
    {
        var instruments = Directory.CreateDirectory(Path.Combine(directory, OpusCatalog.InstrumentFolder)).FullName;
        using (var file = File.Create(Path.Combine(instruments, "Short.oib")))
        {
            file.Write(new byte[20]);
            using var gzip = new GZipStream(file, CompressionMode.Compress);
            gzip.Write(Encoding.UTF8.GetBytes("""{"class":"Instrument","name":"Short","locator":"//com.eastwest.8010/Short.oit"}"""));
        }
        var synth = CapturedVst3State.Parse(["audio-out 3", "event-in 16 MIDI", "READY"], [1, 2, 3], [4, 5]).CreateInstrument("Synth", SynthClass);
        var eq = CapturedVst3State.Parse(["audio-in 3", "audio-out 3", "READY"], [6], [], effect: true).CreateInsert("EQ & Co", EqClass);
        var patch = new PatchReference(OpusCatalog.Library, "Short.oib");
        var red = new Setting<string>("#D94A4A", SettingMode.Individual);
        var chain = new InsertChain([new("Open", "ABCDEF01234567890011223344556677"), eq]);
        return new("Artist <Test>", [new("a", "eastwest.opus"), new("b", $"vst3:{SynthClass}"), new("c", "eastwest.opus")],
        [
            new("1", "Violins", "a", 1, patch, red, new("hall", new(0.5m, SettingMode.Individual)), Group: new("Strings", SettingMode.Individual),
                Folder: "Orchestra", Inserts: new(chain, SettingMode.Individual)),
            new("2", "Synth", "b", 3, patch, new("#000000", SettingMode.Inherited), new("quiet", new(0m, SettingMode.Individual)), NativeSource: synth),
            new("3", "Violas", "c", 1, patch, red, Group: new("Strings", SettingMode.Individual), Folder: "Orchestra")
        ], Halls: [new("hall", "Strings Hall", CubaseHallPrograms.Default, new([eq])), new("quiet", "Unused Hall", CubaseHallPrograms.Default)],
            Groups: [new("Strings", new([eq]))]);
    }

    private static void CheckProject(Template template, string directory, string schemas)
    {
        var output = Path.Combine(directory, "artist.dawproject");
        File.WriteAllText(output, "previous");
        CubaseDawProjectExporter.Export(template, OpusCatalogTests.Libraries(directory), output);
        using var zip = ZipFile.OpenRead(output);
        var project = Load(zip, "project.xml", Path.Combine(schemas, "Project.xsd"));
        Check((string?)Load(zip, "metadata.xml", Path.Combine(schemas, "MetaData.xsd")).Element("Title") == "Artist <Test>", "The title must be stored.");

        var structure = project.Element("Structure")!.Elements().ToArray();
        Check(structure.Select(node => $"{node.Name} {node.Attribute("name")!.Value}").SequenceEqual(
            ["Track Orchestra", "Track Synth", "Channel Strings", "Track Strings Hall", "Channel Stereo Out"]),
            "Groups and the master must be channels without a track. A hall without an audible send must be left out.");
        Check((string?)structure[0].Attribute("contentType") == "tracks" && (string?)structure[0].Attribute("color") == "#D94A4Aff"
            && structure[0].Elements("Track").Select(track => (string)track.Attribute("name")!).SequenceEqual(["Violins", "Violas"]),
            "A folder must hold all of its tracks and take their color.");
        var (violins, violas, synth) = (structure[0].Elements("Track").First(), structure[0].Elements("Track").Last(), structure[1]);
        var (group, hall, master) = (structure[2], structure[3].Element("Channel")!, structure[4]);
        Check(synth.Attribute("color") is null && (string?)violins.Attribute("color") == "#D94A4Aff", "An inherited color must stay open.");
        Check(Destination(violins.Element("Channel")!) == Identifier(group) && Destination(violas.Element("Channel")!) == Identifier(group)
            && new[] { synth.Element("Channel")!, group, hall }.All(channel => Destination(channel) == Identifier(master)), "Outputs must follow the routing.");
        Check(((string?)group.Attribute("role"), (string?)hall.Attribute("role"), (string?)master.Attribute("role")) == ("submix", "effect", "master"),
            "Channels need their role.");
        var send = project.Descendants("Send").Single();
        Check(send.Ancestors("Track").First() == violins && Destination(send) == Identifier(hall) && (string?)send.Attribute("type") == "post"
            && (string?)send.Element("Volume")!.Attribute("value") == "0.5", "Only an audible send must be written, with its level.");

        Check(Devices(violins.Element("Channel")!).SequenceEqual(["Opus", "EQ & Co"]) && Devices(group).SequenceEqual(["EQ & Co"])
            && Devices(hall).SequenceEqual(["RoomWorks SE", "EQ & Co"]) && Devices(master).Length == 0,
            "RoomWorks SE must replace REVerence and come before the hall effects. Effects without a state are left out.");
        Check(!project.ToString().Contains("REVerence"), "Cubase Artist has no REVerence.");
        var reverb = hall.Descendants("Vst3Plugin").First();
        Check(reverb.Element("State") is null && (string?)reverb.Attribute("deviceID") == "56535452655642726F6F6D776F726B73", "The reverb is only named.");
        var preset = Read(zip, (string)synth.Descendants("State").Single().Attribute("path")!);
        Check(preset.SequenceEqual((byte[])[.. "VST3"u8, 1, 0, 0, 0, .. Encoding.ASCII.GetBytes(SynthClass), 53, 0, 0, 0, 0, 0, 0, 0, 1, 2, 3, 4, 5,
            .. "List"u8, 2, 0, 0, 0, .. "Comp"u8, 48, 0, 0, 0, 0, 0, 0, 0, 3, 0, 0, 0, 0, 0, 0, 0,
            .. "Cont"u8, 51, 0, 0, 0, 0, 0, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0]), "The preset must hold both states of the plug-in.");
        Check(zip.Entries.Count == 2 + project.Descendants("State").Count() && project.Descendants("State").All(state => zip.GetEntry((string)state.Attribute("path")!) is not null),
            "Each state must be stored once.");
        Check(Directory.GetFiles(directory, "*.tmp").Length == 0, "No temporary file may stay.");

        var archive = Path.Combine(directory, "pro.xml");
        CubaseArchiveExporter.Export(template, OpusCatalogTests.Libraries(directory), archive);
        var pro = File.ReadAllText(archive);
        Check(pro.Contains("REVerence") && !pro.Contains("RoomWorks"), "Cubase Pro must keep REVerence.");

        Throws(() => CubaseDawProjectExporter.Export(template with { Tracks = [template.Tracks[0] with { MidiChannel = 17 }] }, OpusCatalogTests.Libraries(directory), output));
        Throws(() => CubaseDawProjectExporter.Export(template, null, output));
        Throws(() => CubaseDawProjectExporter.Export(template with { Tracks = [] }, OpusCatalogTests.Libraries(directory), output));
    }

    private static void CheckReview(Template template, string directory)
    {
        var map = new ExpressionMap("Broken map", "not a map");
        var waiting = new InstrumentTrack("4", "Waiting", "d", 1, new(new("plugin-atlas", EqClass), "Piano"), new("#000000", SettingMode.Inherited));
        var full = template with
        {
            Instances = [.. template.Instances, new("d", $"vst3:{EqClass}")],
            Tracks = [template.Tracks[0] with { Articulations = new(map, "Legato") }, template.Tracks[1], template.Tracks[2], waiting]
        };
        var artist = Review(full, CubaseExportTarget.Artist);
        Check(artist.ReadyTemplate.Tracks.Select(track => track.Name).SequenceEqual(["Violins", "Synth", "Violas"])
            && Has(artist, "Violins", CubaseExportIssueKind.ExpressionMapOmitted, "Broken map") && Has(artist, "Synth", CubaseExportIssueKind.MidiChannelOmitted, "3")
            && Has(artist, "Waiting", CubaseExportIssueKind.InstrumentNotLoaded, "Piano")
            && Has(artist, "Strings Hall", CubaseExportIssueKind.ReverbReplaced, CubaseHallPrograms.Default)
            && !artist.Issues.Any(issue => issue.TrackName == "Unused Hall" || issue.Kind is CubaseExportIssueKind.AtlasSetupRequired),
            "The review for Artist must name what is left out and block instruments without a state.");
        var pro = Review(full, CubaseExportTarget.Pro);
        Check(pro.ReadyTemplate.Tracks.Select(track => track.Name).SequenceEqual(["Synth", "Violas", "Waiting"])
            && pro.Issues.All(issue => issue.Kind < CubaseExportIssueKind.InstrumentNotLoaded), "The review for Pro must stay as it was.");

        var many = Enumerable.Range(0, 33).ToArray();
        Template Groups(int count) => new("Many", many.Take(count).Select(index => new InstrumentInstance($"{index}", "eastwest.opus")).ToArray(),
            many.Take(count).Select(index => template.Tracks[2] with { Id = $"{index}", InstanceId = $"{index}", Group = new($"Group {index}", SettingMode.Individual) }).ToArray());
        var over = Review(Groups(25), CubaseExportTarget.Elements);
        Check(Has(over, "Many", CubaseExportIssueKind.TooManyGroups, "25", 16) && Has(over, "Many", CubaseExportIssueKind.TooManyTracks, "25", 24)
            && over.ReadyTemplate.Tracks.Count == 25, "Limits of Elements must be reported for the whole template, without blocking single tracks.");
        Check(!Review(Groups(24), CubaseExportTarget.Elements).Issues.Any(issue => issue.Kind == CubaseExportIssueKind.TooManyTracks)
            && !Limits(Groups(16)) && !Limits(template), "Elements takes 24 tracks and 16 groups.");
        Check(!Review(Groups(25), CubaseExportTarget.Pro).Issues.Any(issue => issue.Kind >= CubaseExportIssueKind.TooManyTracks), "Pro has no such limits.");

        var eq = template.Groups![0].Inserts!.Effects[0];
        Template Chains(int count) => Groups(1) with
        {
            Tracks = [Groups(1).Tracks[0] with { Inserts = new(new(Enumerable.Repeat(eq, count).ToArray()), SettingMode.Individual), Send = new("hall", new(0.5m, SettingMode.Individual)) }],
            Groups = [new("Group 0", new(Enumerable.Repeat(eq, count).ToArray()))],
            Halls = [new("hall", "Hall", CubaseHallPrograms.Default, new(Enumerable.Repeat(eq, count - 1).ToArray()))]
        };
        Check(!Limits(Chains(8)) && Review(Chains(9), CubaseExportTarget.Elements).Issues.Where(issue => issue.Kind == CubaseExportIssueKind.TooManyInserts)
            .Select(issue => (issue.TrackName, issue.Detail)).SequenceEqual([("Violas", "9"), ("Group 0", "9"), ("Hall", "9")]),
            "Elements takes 8 effects per channel. The reverb counts as one of them.");
        Template Halls(int count) => Groups(count) with
        {
            Tracks = Groups(count).Tracks.Select(track => track with { Send = new(track.Id, new(0.5m, SettingMode.Individual)) }).ToArray(),
            Halls = many.Take(count).Select(index => new HallChannel($"{index}", $"Hall {index}", CubaseHallPrograms.Default)).ToArray()
        };
        Check(!Limits(Halls(8)) && Has(Review(Halls(9), CubaseExportTarget.Elements), "Many", CubaseExportIssueKind.TooManyHalls, "9", 8), "Elements takes 8 FX channels.");
        CheckLimitedEditor(Groups, Halls);

        Check(!Limits(Groups(32), CubaseExportTarget.Artist) && !Limits(Halls(9), CubaseExportTarget.Artist) && !Limits(Chains(9), CubaseExportTarget.Artist)
            && Review(Groups(33), CubaseExportTarget.Artist).Issues.Where(issue => issue.Kind >= CubaseExportIssueKind.TooManyTracks)
                .SequenceEqual([new("Many", CubaseExportIssueKind.TooManyGroups, "33", 32)]), "Artist is only limited to 32 groups.");
        Check(Review(full, CubaseExportTarget.Elements).Issues.SequenceEqual(artist.Issues), "Below its limits Elements must be reviewed like Artist.");

        var (limits, usage) = (CubaseLimits.For(CubaseExportTarget.Elements), CubaseChannelUsage.Of(Chains(9)));
        Check((usage.Tracks, usage.Groups, usage.Halls) == (1, 1, 1) && usage.Exceeded(limits, "").Count == 3
            && CubaseChannelUsage.Of(Chains(8)).Exceeded(limits, "").Count == 0 && usage.Exceeded(CubaseLimits.For(CubaseExportTarget.Pro), "").Count == 0,
            "The editor must count the same channels as the review.");
        Check(CubaseChannelUsage.Of(template).Halls == 1, "A hall without an audible send takes up no channel.");
        var deferred = Groups(25) with { Tracks = Groups(25).Tracks.Select((track, index) => track with { Deferred = index > 15 }).ToArray() };
        Check(CubaseChannelUsage.Of(deferred) is { Tracks: 16, Groups: 16 } && !Limits(deferred), "Deferred tracks do not count towards the limits.");

        Check(!artist.Issues.Single(issue => issue.Kind == CubaseExportIssueKind.ReverbReplaced).NeedsConfirmation
            && !artist.Issues.Single(issue => issue.Kind == CubaseExportIssueKind.ExpressionMapOmitted).NeedsConfirmation
            && artist.Issues.Single(issue => issue.Kind == CubaseExportIssueKind.MidiChannelOmitted).NeedsConfirmation
            && artist.Issues.Where(issue => issue.BlocksExport).All(issue => issue.NeedsConfirmation)
            && over.Issues.Where(issue => issue.Kind >= CubaseExportIssueKind.TooManyTracks).All(issue => issue.NeedsConfirmation),
            "Only consequences that the editor already shows may pass without a question.");

        bool Limits(Template value, CubaseExportTarget target = CubaseExportTarget.Elements) =>
            Review(value, target).Issues.Any(issue => issue.Kind >= CubaseExportIssueKind.TooManyTracks);

        CubaseExportReview Review(Template value, CubaseExportTarget target) => CubaseExportValidation.Review(value, OpusCatalogTests.Libraries(directory), true, true, target: target);
        static bool Has(CubaseExportReview review, string name, CubaseExportIssueKind kind, string detail, int? limit = null) =>
            review.Issues.Contains(new(name, kind, detail, limit));
    }

    /// <summary>The editor rejects changes above the limits and stays usable for templates that are already above them.</summary>
    private static void CheckLimitedEditor(Func<int, Template> groups, Func<int, Template> halls)
    {
        TemplateEditor Editor(Template template, CubaseExportTarget target) => new(template)
            { BeforeChange = (current, next) => CubaseChannelUsage.CheckChange(current, next, CubaseLimits.For(target)) };
        var patch = new CatalogPatch("Short", new(OpusCatalog.Library, "Short.oib"));

        var full = groups(24) with { Tracks = groups(24).Tracks.Select(track => track with { Group = null }).ToArray() };
        var editor = Editor(full, CubaseExportTarget.Elements);
        Rejected(() => editor.AddInstrumentTrack(patch), CubaseExportIssueKind.TooManyTracks);
        Check(ReferenceEquals(editor.Current, full) && !editor.CanUndo, "A rejected change must leave template and history alone.");
        editor.SetInstanceDeferred(["0"], true);
        editor.AddInstrumentTrack(patch);
        Rejected(() => editor.SetInstanceDeferred(["0"], false), CubaseExportIssueKind.TooManyTracks);
        Check(editor.Current.Tracks.Count == 25, "A deferred track must make room for another one.");
        foreach (var target in new[] { CubaseExportTarget.Artist, CubaseExportTarget.Pro })
            Editor(full, target).AddInstrumentTrack(patch);

        var above = Editor(groups(25), CubaseExportTarget.Elements);
        above.UpdateTrack("0", "Renamed", 1, above.Current.Tracks[0].Color);
        Rejected(() => above.AddInstrumentTrack(patch), CubaseExportIssueKind.TooManyTracks);
        above.RemoveTracks(["1"]);
        Check(above.Current.Tracks.Count == 24, "A template above the limits must stay editable and reducible.");

        var sixteen = Editor(groups(16), CubaseExportTarget.Elements);
        sixteen.AddInstrumentTrack(patch);
        Rejected(() => sixteen.SetTrackRouting(sixteen.Current.Tracks[^1].Id, new("Another", SettingMode.Individual), new HallChoice.None(), new(0m, SettingMode.Individual)),
            CubaseExportIssueKind.TooManyGroups);
        var eight = Editor(halls(8), CubaseExportTarget.Elements);
        eight.AddInstrumentTrack(patch);
        Rejected(() => eight.SetTrackRouting(eight.Current.Tracks[^1].Id, new("Group 0", SettingMode.Individual), new HallChoice.PerGroup(), new(0.5m, SettingMode.Individual)),
            CubaseExportIssueKind.TooManyHalls);
        var many = groups(33);
        Rejected(() => Editor(new("Artist", [], []), CubaseExportTarget.Artist).AppendTracks(many), CubaseExportIssueKind.TooManyGroups);
        Editor(new("Pro", [], []), CubaseExportTarget.Pro).AppendTracks(many);

        static void Rejected(Action change, CubaseExportIssueKind kind)
        {
            try { change(); }
            catch (CubaseLimitException error) when (error.Issues.Single().Kind == kind) { return; }
            throw new InvalidOperationException($"The change must be rejected: {kind}.");
        }
    }

    private static XElement Load(ZipArchive zip, string name, string schema)
    {
        var document = XDocument.Load(new MemoryStream(Read(zip, name)));
        var schemas = new XmlSchemaSet();
        schemas.Add(null, schema);
        document.Validate(schemas, null);
        return document.Root!;
    }

    private static byte[] Read(ZipArchive zip, string name)
    {
        using var stream = zip.GetEntry(name)!.Open();
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    private static string? Identifier(XElement element) => (string?)element.Attribute("id");

    private static string? Destination(XElement element) => (string?)element.Attribute("destination");

    private static string[] Devices(XElement channel) => channel.Element("Devices")!.Elements().Select(device => (string)device.Attribute("deviceName")!).ToArray();

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static void Throws(Action action)
    {
        try { action(); }
        catch (InvalidDataException) { return; }
        throw new InvalidOperationException("Invalid data must be rejected.");
    }
}
