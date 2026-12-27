// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace ComposerAtlas.Core.Tests;

/// <summary>Checks the resource files of the app against each other and against the messages in the source code.</summary>
internal static partial class TranslationTests
{
    public static void Run([CallerFilePath] string source = "")
    {
        var root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, "..", ".."));
        var app = Path.Combine(root, "src", "ComposerAtlas.App");
        var english = Read(Path.Combine(app, "Strings.resx"));
        var german = Read(Path.Combine(app, "Strings.de.resx"));
        CheckNone(english.Keys.Except(german.Keys), "Texts without a German translation");
        CheckNone(german.Keys.Except(english.Keys), "German texts without an English text");
        CheckNone(english.Keys.Where(key => Values(english[key]) != Values(german[key])), "Texts with different placeholders");

        var errors = Read(Path.Combine(app, "Errors.de.resx"));
        CheckNone(errors.Where(entry => Values(entry.Key) != Values(entry.Value)).Select(entry => entry.Key),
            "Error messages with different placeholders");
        var code = new[] { "ComposerAtlas.Core", "ComposerAtlas.App" }
            .SelectMany(project => SourceFiles(Path.Combine(root, "src", project))).Append(Path.Combine(root, "native", "Preview.cpp"))
            .Select(File.ReadAllText).ToArray();
        var messages = code.SelectMany(text => Message().Matches(text)).Select(match =>
        {
            var index = 0;
            return match.Groups[1].Length == 0 ? match.Groups[2].Value
                : Interpolation().Replace(match.Groups[2].Value, _ => $"{{{index++}}}");
        }).ToHashSet();
        CheckNone(messages.Except(errors.Keys), "Error messages without a German translation");
        CheckNone(errors.Keys.Except(messages), "Translations of error messages that no longer exist");
        CheckNone(Directory.EnumerateFiles(app, "*.cs").Select(File.ReadAllText).SelectMany(text => TextKey().Matches(text)).Select(match => match.Groups[1].Value).Distinct().Except(english.Keys),
            "Text keys without a text");
        Console.WriteLine($"PASS: German and English versions of {english.Count} texts and {messages.Count} error messages.");
    }

    // Old builds can hold thousands of files, so their folders are not searched at all.
    private static IEnumerable<string> SourceFiles(string folder) => Directory.EnumerateFiles(folder, "*.cs").Concat(
        Directory.EnumerateDirectories(folder).Where(child => Path.GetFileName(child) is not ("bin" or "obj")).SelectMany(SourceFiles));

    private static Dictionary<string, string> Read(string path) => XDocument.Load(path).Root!.Elements("data")
        .ToDictionary(entry => (string)entry.Attribute("name")!, entry => (string)entry.Element("value")!);

    private static string Values(string text) =>
        string.Join(' ', Placeholder().Matches(text).Select(match => match.Value).Distinct().Order(StringComparer.Ordinal));

    private static void CheckNone(IEnumerable<string> found, string problem)
    {
        var items = found.ToArray();
        if (items.Length != 0)
            throw new InvalidOperationException($"{problem}: {string.Join(" | ", items)}");
    }

    [GeneratedRegex(@"(?:Exception|runtime_error)\(\s*(\$?)""((?:[^""\\]|\\.)*)""")]
    private static partial Regex Message();

    [GeneratedRegex(@"\b(?:Text|Format)\(""(\w+)""")]
    private static partial Regex TextKey();

    [GeneratedRegex(@"\{[^}]*\}")]
    private static partial Regex Interpolation();

    [GeneratedRegex(@"\{\d[^}]*\}")]
    private static partial Regex Placeholder();
}
