using Microsoft.UI.Xaml;

namespace ComposerAtlas.App;

/// <summary>Remembers the chosen theme between sessions. The choice is optional, so file errors never stop the app.</summary>
internal static class ThemePreference
{
    private static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ComposerAtlas", "theme.txt");

    public static ElementTheme Load()
    {
        try
        {
            return File.ReadAllText(FilePath).Trim() switch
            {
                "Light" => ElementTheme.Light,
                "System" => ElementTheme.Default,
                _ => ElementTheme.Dark
            };
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return ElementTheme.Dark;
        }
    }

    public static void Save(ElementTheme theme)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, theme switch
            {
                ElementTheme.Light => "Light",
                ElementTheme.Default => "System",
                _ => "Dark"
            });
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
    }
}
