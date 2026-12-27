using Microsoft.UI.Xaml;

namespace ComposerAtlas.App;

public sealed partial class MainWindow
{
    private readonly AppUpdate update = new();
    private string? updateVersion;

    private async Task OfferUpdateAsync()
    {
        updateVersion = await update.DownloadAsync();
        if (updateVersion is null)
            return;
        SetUpdateLabels();
        UpdateBar.Visibility = Visibility.Visible;
    }

    private void SetUpdateLabels()
    {
        UpdateBar.Message = Format("UpdateReady", updateVersion);
        UpdateButton.Content = Text("UpdateRestart");
    }

    private async void UpdateClicked(object sender, RoutedEventArgs args) => await WithFileOperation(async () =>
    {
        if (viewModel.IsDirty && !await ConfirmDiscardAsync())
            return;
        update.InstallAfterExit();
        allowClose = true;
        Close();
    });
}
