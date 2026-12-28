// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Reflection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace ComposerAtlas.App;

public sealed partial class MainWindow
{
    private async void AboutClicked(object sender, RoutedEventArgs args) => await WithFileOperation(async () =>
    {
        var assembly = typeof(MainWindow).Assembly;
        // The build adds the commit after a plus sign.
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];
        // The icon file is no option here, because an image element would show its smallest size.
        var icon = new Image
        {
            Source = new BitmapImage(new Uri(Path.Combine(AppContext.BaseDirectory, "Assets", "ComposerAtlas.png"))), Width = 48, Height = 48
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAccessibilityView(icon, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        var linkPadding = new Thickness(0, 5, 0, 6);
        var license = new HyperlinkButton { Content = "Mozilla Public License 2.0", Padding = linkPadding };
        var thirdParty = new HyperlinkButton { Content = Text("ThirdPartyLicenses"), Padding = linkPadding };
        var sourceCode = new HyperlinkButton
        {
            Content = Text("SourceCode"), NavigateUri = new Uri("https://github.com/dreammaster38/ComposerAtlas"), Padding = linkPadding
        };
        var dialog = ProductionDialog(Text("About"), new ScrollViewer
        {
            Content = new StackPanel
            {
                Spacing = 16, MinWidth = 320,
                Children =
                {
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal, Spacing = 12,
                        Children =
                        {
                            icon,
                            new StackPanel
                            {
                                Children =
                                {
                                    new TextBlock { Text = "Composer Atlas", Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"] },
                                    // Selectable, so that it can be copied into a bug report.
                                    new TextBlock { Text = Format("AboutVersion", version), IsTextSelectionEnabled = true }
                                }
                            }
                        }
                    },
                    new TextBlock { Text = Text("AboutDescription"), TextWrapping = TextWrapping.Wrap },
                    new StackPanel
                    {
                        Children =
                        {
                            new TextBlock { Text = Text("License"), Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"] },
                            new TextBlock { Text = "© 2026 Thomas Guenther", Margin = new Thickness(0, 0, 0, 4) }, license, thirdParty, sourceCode
                        }
                    }
                }
            }
        }, "");
        dialog.CloseButtonText = Text("ExportReviewClose");
        // Only one dialog can be open at a time, so this one makes room for the license and comes back afterwards.
        (string Title, string FileName)? document = null;
        license.Click += (_, _) => { document = ((string)license.Content, "LICENSE.txt"); dialog.Hide(); };
        thirdParty.Click += (_, _) => { document = ((string)thirdParty.Content, "THIRD-PARTY-NOTICES.txt"); dialog.Hide(); };
        while (true)
        {
            document = null;
            await dialog.ShowAsync();
            if (document is not { } selected)
                break;
            await ShowLicenseAsync(selected.Title, selected.FileName);
        }
    });

    private async Task ShowLicenseAsync(string title, string fileName)
    {
        using var reader = new StreamReader(typeof(MainWindow).Assembly.GetManifestResourceStream(fileName)!);
        var dialog = ProductionDialog(title, new ScrollViewer
        {
            Content = new TextBlock { Text = await reader.ReadToEndAsync(), TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true }
        }, "");
        dialog.CloseButtonText = Text("ExportReviewClose");
        dialog.Resources["ContentDialogMaxWidth"] = 720d;
        await dialog.ShowAsync();
    }
}
