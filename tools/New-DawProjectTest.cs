#:project ../src/ComposerAtlas.Core/ComposerAtlas.Core.csproj
#:property PublishAot=false
// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

// Prototype: writes a small DAWproject file to find out what Cubase imports from it.
// dotnet run tools/New-DawProjectTest.cs -- <output.dawproject> [Project.xsd]

using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using System.Xml.Schema;
using ComposerAtlas.Core;
using ComposerAtlas.Core.Export;

if (args.Length is < 1 or > 2)
{
    Console.Error.WriteLine("Usage: <output.dawproject> [Project.xsd]");
    return 1;
}

const string OpusPatch = "1st Violins/01 Long/1st Violins Detache.oib";
var output = Path.GetFullPath(args[0]);
var host = Path.GetFullPath("native/build/Release/ComposerAtlas.Preview.exe");
var vst3 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles), "VST3");
var states = new Dictionary<string, byte[]>();
var nextId = 0;

var opusState = CubaseArchiveExporter.CreateOpusPreviewState(OpusCatalog.Open().LibraryRoot, OpusPatch);
// The Cubase archives that were tested with Opus have no controller state either.
var opus = Plugin("Opus", "East West", OpusCatalog.OpusClassId, "instrument", new(opusState, []));
var retrologue = Plugin("Retrologue", "Steinberg Media Technologies", "CC3695D88FE74881B46E6CCFFB291CFF", "instrument",
    Capture(Path.Combine(vst3, "Steinberg", "Retrologue.vst3"), "CC3695D88FE74881B46E6CCFFB291CFF"));
var equalizer = Plugin("Pro-Q 4", "FabFilter", "ED57BD725C60467EA64DD2F400758B6F", "audioFX",
    Capture(Path.Combine(vst3, "FabFilter Pro-Q 4.vst3"), "ED57BD725C60467EA64DD2F400758B6F"));
// The effects supplied with Cubase cannot be loaded in another host, so this one is only named and has no state.
var reverb = Plugin("RoomWorks SE", "Steinberg Media Technologies", "56535452655642726F6F6D776F726B73", "audioFX", null);

// Every value differs from the Cubase default, so a lost setting is visible after the import.
var project = new XDocument(new XElement("Project", new XAttribute("version", "1.0"),
    new XElement("Application", new XAttribute("name", "Composer Atlas"), new XAttribute("version", "0.1")),
    new XElement("Transport",
        new XElement("Tempo", Id(), new XAttribute("unit", "bpm"), new XAttribute("value", "96"), new XAttribute("min", "20"), new XAttribute("max", "666")),
        new XElement("TimeSignature", Id(), new XAttribute("numerator", "4"), new XAttribute("denominator", "4"))),
    new XElement("Structure",
        new XElement("Track", new XAttribute("id", "folder"), new XAttribute("name", "CA Test Folder"),
            new XAttribute("color", "#4a90d9ff"), new XAttribute("contentType", "tracks"), new XAttribute("loaded", "true"),
            Track("opus", "CA Opus Detache", "#d94a4aff", "notes", Channel("regular", "group-a", [opus, equalizer], pan: "0.5", volume: "1", send: "0.5")),
            Track("retrologue", "CA Retrologue", "#4ad97aff", "notes", Channel("regular", "group-b", [retrologue], pan: "0.25", volume: "0.707946"))),
        // Groups and the master must be channels without a track. As a track with the content type "audio" Cubase adds
        // an audio track next to them, and it leaves out a group whose track has no content type.
        Named(Channel("submix", "master", [], pan: "0.5", volume: "0.891251", id: "group-a"), "CA Group A", "#d9b84aff"),
        Named(Channel("submix", "master", [], pan: "0.5", volume: "0.794328", id: "group-b"), "CA Group B", "#d98a4aff"),
        Track("hall-track", "CA Test Hall", "#9a4ad9ff", "audio", Channel("effect", "master", [reverb], pan: "0.5", volume: "1", id: "hall")),
        Named(Channel("master", null, [], pan: "0.5", volume: "1", id: "master"), "Stereo Out", "#737373ff")),
    new XElement("Arrangement", Id(),
        new XElement("Lanes", Id(), new XAttribute("timeUnit", "beats"),
            // One bar each, so both instruments can be heard on their own.
            Notes("opus", "CA Opus Part", 0, 67, 71, 74, 79), Notes("retrologue", "CA Retrologue Part", 8, 48, 55, 60, 64)))));

if (args.Length == 2)
{
    var schemas = new XmlSchemaSet();
    schemas.Add(null, Path.GetFullPath(args[1]));
    project.Validate(schemas, null);
    Console.WriteLine("Project.xsd: valid");
}

var pending = output + ".tmp";
using (var zip = new ZipArchive(new FileStream(pending, FileMode.Create), ZipArchiveMode.Create))
{
    Write(zip, "project.xml", Utf8(project));
    Write(zip, "metadata.xml", Utf8(new XDocument(new XElement("MetaData", new XElement("Title", "Composer Atlas DAWproject Test")))));
    foreach (var (path, data) in states)
        Write(zip, path, data);
}
File.Move(pending, output, overwrite: true);
Console.WriteLine($"{output} ({new FileInfo(output).Length:N0} bytes)");
return 0;

XAttribute Id() => new("id", $"id{nextId++}");

XElement Parameter(string name, string unit, string value, string max) => new(name, Id(), new XAttribute("name", name),
    new XAttribute("unit", unit), new XAttribute("value", value), new XAttribute("min", "0"), new XAttribute("max", max));

XElement Track(string id, string name, string color, string content, XElement channel) => new("Track", new XAttribute("id", id),
    new XAttribute("name", name), new XAttribute("color", color), new XAttribute("contentType", content), new XAttribute("loaded", "true"), channel);

XElement Named(XElement channel, string name, string color)
{
    channel.Add(new XAttribute("name", name), new XAttribute("color", color));
    return channel;
}

XElement Channel(string role, string? destination, XElement[] devices, string pan, string volume, string? id = null, string? send = null) =>
    new("Channel", id is null ? Id() : new XAttribute("id", id), new XAttribute("role", role), new XAttribute("audioChannels", "2"),
        destination is null ? null : new XAttribute("destination", destination),
        new XElement("Devices", devices),
        new XElement("Mute", Id(), new XAttribute("name", "Mute"), new XAttribute("value", "false")),
        Parameter("Pan", "normalized", pan, "1"),
        send is null ? null : new XElement("Sends", new XElement("Send", Id(), new XAttribute("destination", "hall"), new XAttribute("type", "post"),
            new XElement("Enable", Id(), new XAttribute("name", "Enable"), new XAttribute("value", "true")), Parameter("Volume", "linear", send, "2"))),
        Parameter("Volume", "linear", volume, "2"));

XElement Plugin(string name, string vendor, string classId, string role, State? state)
{
    var path = $"plugins/{Guid.NewGuid().ToString().ToUpperInvariant()}.vstpreset";
    if (state is not null)
        states.Add(path, Preset(classId, state));
    Console.WriteLine($"{name}: component {state?.Component.Length:N0}, controller {state?.Controller.Length:N0} bytes");
    return new("Vst3Plugin", Id(), new XAttribute("name", name), new XAttribute("deviceName", name), new XAttribute("deviceVendor", vendor),
        new XAttribute("deviceID", classId), new XAttribute("deviceRole", role), new XAttribute("loaded", "true"),
        new XElement("Enabled", Id(), new XAttribute("name", "Enabled"), new XAttribute("value", "true")),
        state is null ? null : new XElement("State", new XAttribute("path", path), new XAttribute("external", "false")));
}

XElement Notes(string track, string name, int start, params int[] keys) => new("Lanes", Id(), new XAttribute("track", track),
    new XElement("Clips", Id(), new XElement("Clip", new XAttribute("name", name), new XAttribute("time", start), new XAttribute("duration", "4"), new XAttribute("playStart", "0"),
        new XElement("Notes", Id(), keys.Select((key, index) => new XElement("Note", new XAttribute("time", index), new XAttribute("duration", "0.9"),
            new XAttribute("channel", "0"), new XAttribute("key", key), new XAttribute("vel", "0.8"), new XAttribute("rel", "0.5")))))));

// The VST3 preset format: header, chunks, chunk list.
static byte[] Preset(string classId, State state)
{
    using var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream, Encoding.ASCII);
    (string Id, byte[] Data)[] chunks = state.Controller.Length == 0
        ? [("Comp", state.Component)] : [("Comp", state.Component), ("Cont", state.Controller)];
    writer.Write("VST3"u8);
    writer.Write(1);
    writer.Write(Encoding.ASCII.GetBytes(classId));
    writer.Write(48L + chunks.Sum(chunk => (long)chunk.Data.Length));
    foreach (var chunk in chunks)
        writer.Write(chunk.Data);
    writer.Write("List"u8);
    writer.Write(chunks.Length);
    var offset = 48L;
    foreach (var chunk in chunks)
    {
        writer.Write(Encoding.ASCII.GetBytes(chunk.Id));
        writer.Write(offset);
        writer.Write((long)chunk.Data.Length);
        offset += chunk.Data.Length;
    }
    return stream.ToArray();
}

State Capture(string module, string classId)
{
    var folder = Directory.CreateTempSubdirectory("composer-atlas-dawproject-");
    try
    {
        var target = Path.Combine(folder.FullName, "state");
        using var process = Process.Start(new ProcessStartInfo(host, [module, classId, "default", "", "--capture", target])
            { UseShellExecute = false, CreateNoWindow = true })!;
        if (!process.WaitForExit(TimeSpan.FromSeconds(30)))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"{module} did not respond in time.");
        }
        return new(File.ReadAllBytes(target + ".component"), File.ReadAllBytes(target + ".controller"));
    }
    finally { folder.Delete(recursive: true); }
}

static byte[] Utf8(XDocument document)
{
    using var stream = new MemoryStream();
    document.Declaration = new("1.0", "UTF-8", null);
    using (var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true))
        document.Save(writer);
    return stream.ToArray();
}

static void Write(ZipArchive zip, string path, byte[] data)
{
    using var entry = zip.CreateEntry(path).Open();
    entry.Write(data);
}

internal sealed record State(byte[] Component, byte[] Controller);
