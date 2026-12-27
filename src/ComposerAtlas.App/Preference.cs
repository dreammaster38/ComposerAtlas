// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

namespace ComposerAtlas.App;

/// <summary>Remembers a choice between sessions. The choice is optional, so file errors never stop the app.</summary>
internal static class Preference
{
    private static string PathOf(string name) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ComposerAtlas", $"{name}.txt");

    public static string? Load(string name)
    {
        try { return File.ReadAllText(PathOf(name)).Trim(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return null; }
    }

    public static void Save(string name, string value)
    {
        try
        {
            var path = PathOf(name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, value);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
    }
}
