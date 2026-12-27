// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;

namespace ComposerAtlas.App;

/// <summary>
/// Translates error messages for display. The core, the scanner and the VST3 host report errors in English.
/// Errors.de.resx uses these English messages as keys, with {0} for inserted values.
/// </summary>
internal static partial class ErrorText
{
    private static readonly Lazy<(Regex Pattern, string German)[]> Messages = new(() =>
        new ResourceManager("ComposerAtlas.App.Errors", typeof(ErrorText).Assembly)
            .GetResourceSet(CultureInfo.GetCultureInfo("de"), createIfNotExists: true, tryParents: false)!
            .Cast<DictionaryEntry>()
            .Select(entry => (new Regex($"^{Placeholder().Replace(Regex.Escape((string)entry.Key), "(.*)")}$",
                RegexOptions.Singleline | RegexOptions.CultureInvariant), (string)entry.Value!))
            .ToArray());

    public static string Describe(Exception error)
    {
        var message = ParameterSuffix().Replace(error.Message, "");
        if (Find(message) is { } known)
            return AppLanguage.IsGerman ? known : message;
        // .NET reports its own errors in English only.
        return error switch
        {
            FileNotFoundException missing => AppLanguage.Format("ErrorNotFound", missing.FileName).TrimEnd(),
            DirectoryNotFoundException => AppLanguage.Format("ErrorNotFound", "").TrimEnd(),
            UnauthorizedAccessException => AppLanguage.Text("ErrorAccess"),
            IOException when (error.HResult & 0xFFFF) is 32 or 33 => AppLanguage.Text("ErrorInUse"),
            IOException when (error.HResult & 0xFFFF) is 39 or 112 => AppLanguage.Text("ErrorDiskFull"),
            System.Text.Json.JsonException or System.Xml.XmlException => AppLanguage.Text("ErrorFormat"),
            Microsoft.Data.Sqlite.SqliteException => AppLanguage.Text("ErrorCatalog"),
            _ => Translate(message)
        };
    }

    /// <summary>Translates known messages. A plug-in may add lines of its own, which stay unchanged.</summary>
    public static string Translate(string message) => !AppLanguage.IsGerman ? message
        : Find(message) ?? string.Join('\n', message.Split('\n').Select(line => Find(line.TrimEnd('\r')) ?? line));

    private static string? Find(string message)
    {
        foreach (var (pattern, german) in Messages.Value)
            if (pattern.Match(message) is { Success: true } match)
                return string.Format(CultureInfo.InvariantCulture, german,
                    match.Groups.Values.Skip(1).Select(group => (object)(Find(group.Value) ?? group.Value)).ToArray());
        return null;
    }

    [GeneratedRegex(@"\\\{\d\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@" \(Parameter '[^']*'\)$")]
    private static partial Regex ParameterSuffix();
}
