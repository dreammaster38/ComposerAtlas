using Microsoft.UI.Xaml;

namespace ComposerAtlas.App;

public partial class App : Application
{
    private Window? window;

    public App()
    {
        AppLanguage.Load();
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        window = new MainWindow();
        window.Activate();
    }
}
