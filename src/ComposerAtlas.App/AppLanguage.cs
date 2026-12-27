// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Globalization;
using System.Resources;
using Microsoft.Windows.Globalization;

namespace ComposerAtlas.App;

internal enum LanguageChoice { System, German, English }

/// <summary>Holds the display language and its texts. Numbers and dates keep the regional format of Windows.</summary>
internal static class AppLanguage
{
    private static readonly ResourceManager Strings = new("ComposerAtlas.App.Strings", typeof(AppLanguage).Assembly);
    // Read before the first override, which could change the culture of the process.
    private static readonly bool SystemIsGerman = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de";
    private static CultureInfo culture = CultureInfo.InvariantCulture;

    public static LanguageChoice Choice { get; private set; }
    public static bool IsGerman { get; private set; }

    /// <summary>Has to run before the first XAML element exists, so that built-in controls use the same language.</summary>
    public static void Load() => Apply(Preference.Load("language") switch
    {
        "de" => LanguageChoice.German,
        "en" => LanguageChoice.English,
        _ => LanguageChoice.System
    });

    public static void Choose(LanguageChoice choice)
    {
        Apply(choice);
        Preference.Save("language", choice switch
        {
            LanguageChoice.German => "de",
            LanguageChoice.English => "en",
            _ => "System"
        });
    }

    private static void Apply(LanguageChoice choice)
    {
        Choice = choice;
        IsGerman = choice == LanguageChoice.German || choice == LanguageChoice.System && SystemIsGerman;
        culture = CultureInfo.GetCultureInfo(IsGerman ? "de" : "en");
        ApplicationLanguages.PrimaryLanguageOverride = IsGerman ? "de-DE" : "en-US";
    }

    public static string Text(string key) => Strings.GetString(key, culture) ?? key;
    public static string Format(string key, params object?[] values) => string.Format(CultureInfo.CurrentCulture, Text(key), values);
}
