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
