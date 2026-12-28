// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

namespace ComposerAtlas.Core;

/// <summary>Search terms the user keeps in the source list of the patch library.</summary>
public sealed class SavedSearches
{
    private readonly SortedSet<string> terms = new(StringComparer.CurrentCultureIgnoreCase);

    /// <summary>Reads the stored form, one search per line.</summary>
    public SavedSearches(string? stored)
    {
        foreach (var line in (stored ?? "").Split('\n'))
            Add(line);
    }

    public string[] Terms => [.. terms];

    /// <summary>Returns the kept search, which can differ in case or spaces. Returns null for an empty search.</summary>
    public string? Add(string search)
    {
        var term = Normalize(search);
        if (term.Length == 0)
            return null;
        terms.Add(term);
        return terms.TryGetValue(term, out var kept) ? kept : term;
    }

    public bool Contains(string search) => terms.Contains(Normalize(search));

    private static string Normalize(string search) => string.Join(' ', search.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    public bool Remove(string term) => terms.Remove(term);

    public override string ToString() => string.Join('\n', terms);
}
