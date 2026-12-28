// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Text.RegularExpressions;
using ComposerAtlas.Core;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;

namespace ComposerAtlas.App;

public sealed partial class MainWindow
{
    private const string VersionPreference = "version";

    /// <summary>Shows the changes once after an update. The dialog is always in English, like the changelog.</summary>
    private async Task ShowWhatsNewAsync(bool firstStart)
    {
        var current = typeof(MainWindow).Assembly.GetName().Version!;
        using var reader = new StreamReader(typeof(MainWindow).Assembly.GetManifestResourceStream("CHANGELOG.md")!);
        var notes = ReleaseNotes.Since(ReleaseNotes.Read(await reader.ReadToEndAsync()),
            Version.TryParse(Preference.Load(VersionPreference), out var last) ? last : null, current);
        if (notes.Length == 0)
            return;
        Preference.Save(VersionPreference, notes[0].Version.ToString());
        if (firstStart)
            return;
        await WithFileOperation(async () =>
        {
            var content = new StackPanel { Spacing = 8, Padding = new Thickness(0, 0, 16, 0) };
            foreach (var note in notes)
            {
                if (notes.Length > 1)
                    content.Children.Add(Line($"Version {note.Version}", "SubtitleTextBlockStyle"));
                foreach (var line in note.Lines)
                    content.Children.Add(line.StartsWith("### ", StringComparison.Ordinal) ? Line(line[4..], "BodyStrongTextBlockStyle")
                        : Line(line.StartsWith("- ", StringComparison.Ordinal) ? $"•  {line[2..]}" : line, "BodyTextBlockStyle"));
            }
            var dialog = ProductionDialog($"What's new in Composer Atlas {notes[0].Version}",
                new ScrollViewer { Content = content, MaxHeight = 440 }, "");
            dialog.CloseButtonText = "Close";
            dialog.Language = "en-US";
            await dialog.ShowAsync();
        });
    }

    private static TextBlock Line(string markdown, string style)
    {
        var block = new TextBlock { Style = (Style)Application.Current.Resources[style], TextWrapping = TextWrapping.Wrap };
        // Every second part is between two pairs of asterisks.
        foreach (var (index, part) in BoldMark().Split(markdown.Replace("`", "")).Index())
        {
            var run = new Run { Text = part };
            if (index % 2 == 1)
                run.FontWeight = FontWeights.SemiBold;
            block.Inlines.Add(run);
        }
        return block;
    }

    [GeneratedRegex(@"\*\*")]
    private static partial Regex BoldMark();
}
