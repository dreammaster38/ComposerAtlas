// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Runtime.CompilerServices;

namespace ComposerAtlas.Core.Tests;

internal static class ReleaseNotesTests
{
    public static void Run([CallerFilePath] string source = "")
    {
        var notes = ReleaseNotes.Read("# Changelog\r\n\r\nIntro\r\n\r\n## 1.3.0\r\n\r\n### New\r\n\r\n- Three\r\n\r\n## Unreleased\r\n- Open\r\n## 1.2.0\n- Two\n## 1.1.0\n- One\n");
        Check(notes.Length == 3 && notes[0].Lines.SequenceEqual(["### New", "- Three"]) && notes[1].Lines.SequenceEqual(["- Two"]),
            "Each version must have its own lines.");
        string Since(string? last, string current) => string.Join(' ',
            ReleaseNotes.Since(notes, last is null ? null : Version.Parse(last), Version.Parse(current)).Select(note => note.Version));
        Check(Since("1.2.0", "1.3.0.0") == "1.3.0" && Since("1.1.0", "1.3.0") == "1.3.0 1.2.0", "All versions since the last start must be shown.");
        Check(Since(null, "1.2.0.0") == "1.2.0", "Without a known version, only the current one must be shown.");
        Check(Since("1.3.0", "1.3.0") == "" && Since("1.3.0", "1.2.0") == "" && Since(null, "1.0.0.0") == "" && Since("1.2.0", "1.4.0") == "",
            "The same or an older version, a build from source and a version without notes must show nothing.");

        var root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, "..", ".."));
        var changelog = ReleaseNotes.Read(File.ReadAllText(Path.Combine(root, "CHANGELOG.md")));
        Check(changelog.Length >= 5 && changelog.All(note => note.Lines.Count != 0 && note.Lines.All(line => line.StartsWith("- ") || line.StartsWith("### ")))
            && changelog.Select(note => note.Version).SequenceEqual(changelog.Select(note => note.Version).OrderDescending()),
            "CHANGELOG.md must list its versions from new to old, with headings and list items on one line each.");
        Console.WriteLine($"PASS: Release notes of {changelog.Length} versions.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
