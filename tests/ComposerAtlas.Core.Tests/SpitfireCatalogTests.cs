// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Text;
using ComposerAtlas.Core;
using ComposerAtlas.Core.Export;

namespace ComposerAtlas.Core.Tests;

internal static class SpitfireCatalogTests
{
    public static void Run()
    {
        var directory = Directory.CreateTempSubdirectory("composer-atlas-spitfire-");
        try
        {
            var bbc = SpitfireCatalog.Plugins.Single(plugin => plugin.Name == "BBC Symphony Orchestra");
            var choir = SpitfireCatalog.Plugins.Single(plugin => plugin.Name == "Originals - Epic Choir");
            var roots = new Dictionary<LibraryReference, string>
            {
                [bbc.Library] = directory.CreateSubdirectory("BBC").FullName,
                [choir.Library] = directory.CreateSubdirectory("Choir").FullName
            };
            var horns = State("Brass", "Discover - Horns a4");
            AddPreset(bbc, "Brass/Horns.nksf", "Sant", horns);
            AddPreset(bbc, "Other plug-in.nksf", "Epch", horns);
            AddPreset(bbc, "No title.nksf", "Sant", "VC2!"u8.ToArray());
            File.WriteAllText(Path.Combine(roots[bbc.Library], "Broken.nksf"), "RIFF");
            File.WriteAllBytes(Path.Combine(roots[bbc.Library], "Cut.nksf"), Preset("Sant", horns)[..^20]);
            File.WriteAllText(Path.Combine(roots[bbc.Library], "Horns.zpreset"), "");
            AddPreset(choir, "Women.nksf", "Epch", State("Sopranos &amp; Altos", "Long Ahh"));
            AddPreset(choir, "Men.nksf", "Epch", State("Tenors &amp; Basses", "Long Ahh"));
            AddPreset(choir, "Short.nksf", "Epch", State("Tenors &amp; Basses", "Short"));

            var presets = SpitfireCatalog.Read(roots);
            Check(presets.Select(preset => preset.Name).Order(StringComparer.Ordinal).SequenceEqual(
                    ["Discover - Horns a4", "Short", "Sopranos & Altos: Long Ahh", "Tenors & Basses: Long Ahh"]),
                "Presets must keep their names. Only repeated names need their section, and unreadable files must be left out.");

            var preset = presets.Single(entry => entry.Name == "Discover - Horns a4");
            Check(preset.Reference == new PatchReference(bbc.Library, "Brass/Horns.nksf")
                && PickerEntry.FromPatch(preset, new Dictionary<string, string>())
                    is { Kind: PickerKind.Spitfire, Vendor: "Spitfire Audio", Library: "BBC Symphony Orchestra" },
                "The picker must show the vendor and library of a Spitfire preset.");
            Check(SpitfireCatalog.ReadState(SpitfireCatalog.ResolvePatch(roots, preset.Reference), bbc).SequenceEqual(horns),
                "The plug-in must get its state without the version number of the NKS file.");
            Check(OpusCatalogStore.ExpectedClass(preset.Reference) == bbc.ClassId, "Only a track with the same plug-in may be assigned.");

            CheckFails<InvalidDataException>(() => SpitfireCatalog.ResolvePatch(roots, preset.Reference with { RelativePath = "../Horns.nksf" }));
            CheckFails<InvalidDataException>(() => SpitfireCatalog.ResolvePatch(roots, preset.Reference with { RelativePath = "Horns.zpreset" }));
            CheckFails<FileNotFoundException>(() => SpitfireCatalog.ResolvePatch(roots, preset.Reference with { RelativePath = "Missing.nksf" }));
            CheckFails<DirectoryNotFoundException>(() => SpitfireCatalog.ResolvePatch(new Dictionary<LibraryReference, string>(), preset.Reference));

            var editor = new TemplateEditor(new Template("Spitfire", [], []));
            editor.AddInstrumentTrack(new(preset.Name, preset.Reference));
            var track = editor.Current.Tracks.Single();
            Check(editor.Current.Instances.Single().PluginId == $"vst3:{bbc.ClassId}" && MissingInstruments.Find(editor.Current).Single().Id == track.Id,
                "The export must load a Spitfire preset with its own plug-in.");
            var issues = CubaseExportValidation.Review(editor.Current, null, opusInstalled: false, retrologueInstalled: false,
                atlasClasses: new HashSet<string> { bbc.ClassId }).Issues;
            Check(issues.Any(issue => issue.Kind == CubaseExportIssueKind.AtlasSetupRequired)
                && !issues.Any(issue => issue.Kind is CubaseExportIssueKind.UnsupportedPatch or CubaseExportIssueKind.InvalidInstance
                    or CubaseExportIssueKind.UnverifiedVst3), "A preset that was not loaded needs a setup step but no other instrument.");
        }
        finally { directory.Delete(recursive: true); }
        Console.WriteLine("PASS: Spitfire NKS presets, names, plug-in states, references and export checks.");

        void AddPreset(SpitfirePlugin plugin, string path, string magic, byte[] state)
        {
            var file = Path.Combine(directory.FullName, plugin.Name.StartsWith("BBC", StringComparison.Ordinal) ? "BBC" : "Choir", path);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllBytes(file, Preset(magic, state));
        }
    }

    private static byte[] State(string family, string name) =>
        Encoding.UTF8.GetBytes($"VC2!\u0001\0\0\0<?xml version=\"1.0\"?> <SPITFIRE><META family=\"{family}\" name=\"{name}\" version=\"1\"/></SPITFIRE>\0");

    internal static byte[] Preset(string magic, byte[] state)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write("RIFF"u8);
        writer.Write(0);
        writer.Write("NIKS"u8);
        Chunk("PLID"u8, [1, 0, 0, 0, 0x81, .. Encoding.ASCII.GetBytes(magic)]);
        Chunk("PCHK"u8, [1, 0, 0, 0, .. state]);
        return stream.ToArray();

        void Chunk(ReadOnlySpan<byte> id, byte[] data)
        {
            writer.Write(id);
            writer.Write(data.Length);
            writer.Write(data);
            if (data.Length % 2 != 0)
                writer.Write((byte)0);
        }
    }

    private static void CheckFails<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Expected {typeof(T).Name}.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
