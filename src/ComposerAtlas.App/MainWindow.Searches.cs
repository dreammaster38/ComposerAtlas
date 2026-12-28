// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using ComposerAtlas.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace ComposerAtlas.App;

/// <summary>Suggestion of the source box: a fixed source, a search kept by the user, or the offer to keep the typed text.</summary>
public sealed partial class SourceItem(int source, string? search, string text, string title, string glyph, string kind, string removeLabel)
{
    public int Source { get; } = source;
    public string? Search { get; } = search;
    /// <summary>Shown in the box when the arrow keys reach this suggestion.</summary>
    public string Text { get; } = text;
    public string Title { get; } = title;
    public string Glyph { get; } = glyph;
    public string Kind { get; } = kind;
    public string RemoveLabel { get; } = removeLabel;
    /// <summary>Choosing this suggestion keeps its text as a search.</summary>
    public bool Keeps { get; init; }
    public Visibility RemoveVisibility => RemoveLabel.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

    // Read by screen readers.
    public override string ToString() => Kind.Length == 0 ? Title : $"{Title}, {Kind}";
}

public sealed partial class MainWindow
{
    private const int AllInstrumentsSourceIndex = 0;
    private const int NativePresetSourceIndex = 1;
    private const int PluginAtlasSourceIndex = 2;
    private const string SearchPreference = "searches";
    private readonly SavedSearches searches = new(Preference.Load(SearchPreference));
    private int source;
    // A kept search covers all instruments.
    private string? savedSearch;

    private bool ShowsAllInstruments => source == AllInstrumentsSourceIndex;
    private string SourceName => savedSearch ?? FixedSources()[source];

    private static string[] FixedSources() => [Text("AllInstruments"), Text("NativePresetSource"), "Plugin Atlas · VST3"];

    private void SetSourceLabels()
    {
        AutomationProperties.SetName(SourceBox, Text("Library"));
        SourceBox.PlaceholderText = Text("SourceHint");
        ShowSourceName();
    }

    private void ShowSourceName() => SourceBox.Text = SourceName;

    // The clear button of the box looks like the one that removes a search, but would only empty the text.
    private void SourceLoaded(object sender, RoutedEventArgs args)
    {
        if (Find<Button>(SourceBox, "DeleteButton") is { } clear)
            clear.MaxWidth = 0;
    }

    private void SelectSource(int index, string? search)
    {
        source = index;
        savedSearch = search;
        ShowSourceName();
        FavoritesBox.IsEnabled = ShowsAllInstruments;
        UpdateReferenceButton();
        vendor = null;
        Browse();
    }

    /// <summary>Lists the sources that contain the typed text. A new text can be kept.</summary>
    private void SuggestSources(string typed)
    {
        typed = typed.Trim();
        string[] glyphs = ["\uE8F1", "\uE74E", "\uEA86"];
        var items = FixedSources().Select((name, index) => new SourceItem(index, null, name, name, glyphs[index], "", ""))
            .Concat(searches.Terms.Select(term => new SourceItem(AllInstrumentsSourceIndex, term, term, term, "\uE718",
                Text("CustomSearch"), Format("RemoveSearchNamed", term)))).ToArray();
        var matches = items.Where(item => item.Title.Contains(typed, StringComparison.CurrentCultureIgnoreCase));
        SourceBox.ItemsSource = typed.Length == 0 || items.Any(item => item.Title.Equals(typed, StringComparison.CurrentCultureIgnoreCase))
            ? matches.ToArray()
            : matches.Append(new SourceItem(AllInstrumentsSourceIndex, null, typed, Format("SaveSearchNamed", typed), "\uE710", "", "")
                { Keeps = true }).ToArray();
    }

    private void OpenSources()
    {
        // The current source is only the starting point, so all sources are offered.
        SuggestSources("");
        SourceBox.IsSuggestionListOpen = true;
        Find<TextBox>(SourceBox)?.SelectAll();
    }

    private static T? Find<T>(DependencyObject parent, string? name = null) where T : FrameworkElement
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T match && (name is null || match.Name == name))
                return match;
            if (Find<T>(child, name) is { } found)
                return found;
        }
        return null;
    }

    private void SourceTapped(object sender, TappedRoutedEventArgs args)
    {
        if (SourceBox.Text == SourceName && !SourceBox.IsSuggestionListOpen)
            OpenSources();
    }

    private void SourceKeyDown(object sender, KeyRoutedEventArgs args)
    {
        // As in browsers. The arrow keys put the highlighted search into the box.
        if (args.Key is Windows.System.VirtualKey.Delete && searches.Contains(SourceBox.Text)
            && Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.Shift)
                .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down))
        {
            RemoveAndReopen(searches.Add(SourceBox.Text)!);
            args.Handled = true;
            return;
        }
        if (args.Key is not (Windows.System.VirtualKey.Down or Windows.System.VirtualKey.F4) || SourceBox.IsSuggestionListOpen)
            return;
        OpenSources();
        args.Handled = true;
    }

    private void SourceTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
            SuggestSources(sender.Text);
    }

    // Text that was neither chosen nor kept is discarded.
    private void SourceLostFocus(object sender, RoutedEventArgs args) => ShowSourceName();

    private void SourceSubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        var typed = args.QueryText.Trim();
        if (args.ChosenSuggestion is SourceItem { Keeps: false } chosen)
            SelectSource(chosen.Source, chosen.Search);
        else if (args.ChosenSuggestion is SourceItem keep)
            KeepSearch(keep.Text);
        else if (typed.Length == 0 || typed == SourceName)
            // The box closes its list after this event.
            DispatcherQueue.TryEnqueue(OpenSources);
        else if (Array.FindIndex(FixedSources(), name => name.Equals(typed, StringComparison.CurrentCultureIgnoreCase)) is >= 0 and var index)
            SelectSource(index, null);
        else
            KeepSearch(typed);
    }

    private void KeepSearch(string text)
    {
        if (searches.Contains(text))
        {
            SelectSource(AllInstrumentsSourceIndex, searches.Add(text));
            return;
        }
        if (searches.Add(text) is not { } search)
            return;
        Preference.Save(SearchPreference, searches.ToString());
        SelectSource(AllInstrumentsSourceIndex, search);
        Status.Text = Format("SearchSaved", search);
    }

    private void RemoveSuggestionClicked(object sender, RoutedEventArgs args)
    {
        if ((sender as FrameworkElement)?.DataContext is SourceItem { Search: { } search })
            RemoveAndReopen(search);
    }

    private void RemoveAndReopen(string search)
    {
        RemoveSearch(search);
        ShowSourceName();
        SourceBox.Focus(FocusState.Programmatic);
        DispatcherQueue.TryEnqueue(OpenSources);
    }

    private void RemoveSearch(string search)
    {
        searches.Remove(search);
        Preference.Save(SearchPreference, searches.ToString());
        if (savedSearch == search)
            SelectSource(AllInstrumentsSourceIndex, null);
        Status.Text = Format("SearchRemoved", search);
    }
}
