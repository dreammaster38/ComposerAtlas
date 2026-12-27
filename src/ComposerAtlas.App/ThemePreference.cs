// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using Microsoft.UI.Xaml;

namespace ComposerAtlas.App;

internal static class ThemePreference
{
    public static ElementTheme Load() => Preference.Load("theme") switch
    {
        "Light" => ElementTheme.Light,
        "System" => ElementTheme.Default,
        _ => ElementTheme.Dark
    };

    public static void Save(ElementTheme theme) => Preference.Save("theme", theme switch
    {
        ElementTheme.Light => "Light",
        ElementTheme.Default => "System",
        _ => "Dark"
    });
}
