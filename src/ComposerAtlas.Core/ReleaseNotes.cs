// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

namespace ComposerAtlas.Core;

/// <summary>The entries of one version in CHANGELOG.md. The lines keep their Markdown.</summary>
public sealed record ReleaseNotes(Version Version, IReadOnlyList<string> Lines)
{
    /// <summary>Reads the sections that start with "## 1.2.3".</summary>
    public static ReleaseNotes[] Read(string changelog)
    {
        var notes = new List<ReleaseNotes>();
        List<string>? lines = null;
        foreach (var line in changelog.Split('\n').Select(line => line.Trim()))
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                lines = null;
                if (Version.TryParse(line[3..], out var version))
                    notes.Add(new(Short(version), lines = []));
            }
            else if (line.Length != 0)
                lines?.Add(line);
        return [.. notes];
    }

    /// <summary>The versions installed since the last start, newest first. If the last version is unknown, only the current one.
    /// Nothing is returned if the current version has no entry, as in builds from the source folder.</summary>
    public static ReleaseNotes[] Since(IEnumerable<ReleaseNotes> notes, Version? last, Version current)
    {
        current = Short(current);
        var known = notes.Where(note => note.Version <= current).OrderByDescending(note => note.Version).ToArray();
        return known.Length == 0 || known[0].Version != current ? []
            : last is null ? known[..1] : known.Where(note => note.Version > Short(last)).ToArray();
    }

    // Assembly versions have a fourth part that release versions do not have.
    private static Version Short(Version version) => new(version.Major, version.Minor, Math.Max(version.Build, 0));
}
