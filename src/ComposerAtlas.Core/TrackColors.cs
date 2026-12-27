// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

namespace ComposerAtlas.Core;

/// <summary>Gives new tracks one color per group. Existing tracks keep their colors.</summary>
public static class TrackColors
{
    /// <param name="vendor">Groups tracks that have neither a folder nor a library path.</param>
    public static InstrumentTrack[] Assign(IReadOnlyList<InstrumentTrack> added, IReadOnlyList<InstrumentTrack> existing,
        IReadOnlyList<string> colors, Func<InstrumentTrack, string> vendor)
    {
        if (colors.Count == 0)
            return [.. added];
        var groups = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var uses = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var track in existing.Where(track => track.Color.Mode != SettingMode.Inherited))
        {
            uses[track.Color.Value] = uses.GetValueOrDefault(track.Color.Value) + 1;
            groups.TryAdd(Group(track, vendor), track.Color.Value);
        }

        var order = Spread(colors);
        return added.Select(track =>
        {
            var group = Group(track, vendor);
            if (!groups.TryGetValue(group, out var color))
            {
                groups[group] = color = order.MinBy(value => uses.GetValueOrDefault(value))!;
                uses[color] = uses.GetValueOrDefault(color) + 1;
            }
            return track with { Color = new(color, SettingMode.Individual) };
        }).ToArray();
    }

    private static string Group(InstrumentTrack track, Func<InstrumentTrack, string> vendor)
    {
        if (!string.IsNullOrWhiteSpace(track.Folder))
            return $"folder:{track.Folder}";
        var path = track.Patch.RelativePath.Replace('\\', '/');
        var end = path.LastIndexOf('/');
        return end < 0 ? $"vendor:{vendor(track)}" : $"path:{track.Patch.Library.ManufacturerId}/{track.Patch.Library.LibraryId}/{path[..end]}";
    }

    // Neighbors in the Cubase palette look alike, so consecutive groups skip about a third of it.
    private static string[] Spread(IReadOnlyList<string> colors)
    {
        var step = Math.Max(1, colors.Count / 3);
        while (Gcd(step, colors.Count) != 1)
            step++;
        return Enumerable.Range(0, colors.Count).Select(index => colors[index * step % colors.Count]).ToArray();
    }

    private static int Gcd(int first, int second) => second == 0 ? first : Gcd(second, first % second);
}
