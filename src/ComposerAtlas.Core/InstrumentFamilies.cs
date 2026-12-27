// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Text.RegularExpressions;

namespace ComposerAtlas.Core;

public enum InstrumentFamily { Strings, Woodwinds, Brass, Percussion, Choir, Keys, Guitars, Synths }

/// <summary>Recognizes the family of a track by the words in its name, folder, patch and plug-in.</summary>
public static partial class InstrumentFamilies
{
    public static string GroupName(InstrumentFamily family) => $"CA {family}";

    public static InstrumentFamily? Detect(InstrumentTrack track)
    {
        // The track name is the most specific text. Patch folders follow from the inside out.
        var path = track.Patch.RelativePath.Split('/', '\\').Reverse();
        return new[] { track.Name }.Concat(path).Append(track.Folder ?? "").Append(track.NativeSource?.PluginName ?? "")
            .Append(track.Patch.Library.LibraryId).Select(Detect).FirstOrDefault(family => family is not null)
            // Basses also sing in choirs, so the word alone only counts when nothing else names a family.
            ?? (Basses().IsMatch(track.Name) ? InstrumentFamily.Strings : null);
    }

    private static InstrumentFamily? Detect(string text)
    {
        // Rules for longer terms come first: a bass trombone is brass, a bass drum percussion and an english horn a woodwind.
        if (SynthWords().IsMatch(text)) return InstrumentFamily.Synths;
        if (ChoirWords().IsMatch(text)) return InstrumentFamily.Choir;
        if (PercussionWords().IsMatch(text)) return InstrumentFamily.Percussion;
        if (EnglishHorn().IsMatch(text)) return InstrumentFamily.Woodwinds;
        if (BrassWords().IsMatch(text)) return InstrumentFamily.Brass;
        if (WoodwindWords().IsMatch(text)) return InstrumentFamily.Woodwinds;
        if (GuitarWords().IsMatch(text)) return InstrumentFamily.Guitars;
        if (KeyWords().IsMatch(text)) return InstrumentFamily.Keys;
        return StringWords().IsMatch(text) ? InstrumentFamily.Strings : null;
    }

    // Word limits also apply next to underscores and digits, as in "Vln_1" or "18V".
    private const string Start = @"(?<![\p{L}])(?:";
    private const string End = @")(?![\p{L}])";
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    [GeneratedRegex(Start + "synths?|synthesizers?|synthmaster|usynth|analog lab|retrologue|padshop|serum|omnisphere|massive|diva|sylenth1?|pigments" + End, Options)]
    private static partial Regex SynthWords();

    [GeneratedRegex(Start + "choirs?|chor|chöre|chorus|voices?|vocals?|stimmen|sopranos|altos|tenors" + End, Options)]
    private static partial Regex ChoirWords();

    [GeneratedRegex(Start + @"percussion|perc|groove agent|playbeat|schlagwerk|schlagzeug|timpani|timps?|pauken?|(?:\p{L}+ ?)?drums?|drumkit|snares?|cymbals?|becken|gongs?|tam[ -]?tams?|toms?|taikos?|marimba|xylophone?|xylophon|vibraphone?|vibraphon|glockenspiel|crotales|chimes|tubular bells|bells|triangle|tambourine|shakers?|mallets" + End, Options)]
    private static partial Regex PercussionWords();

    [GeneratedRegex(Start + "english horns?|cor anglais|englischhorn" + End, Options)]
    private static partial Regex EnglishHorn();

    [GeneratedRegex(Start + "brass|blech|blechbläser|horns?|(?:wald)?hörner|waldhorn|trumpets?|trompeten?|trombones?|posaunen?|tubas?|cimbasso|cimbassi|euphoniums?|flugelhorns?|flügelhorn|hrns?|tpts?|tbns?" + End, Options)]
    private static partial Regex BrassWords();

    [GeneratedRegex(Start + @"woodwinds?|winds|holz|holzbläser|flutes?|(?:alt|quer)?flöten?|piccolos?|piccs?|oboes?|oboen?|clarinets?|(?:bass)?klarinetten?|bassoons?|contrabassoons?|(?:kontra)?fagotte?|recorders?|saxophones?|sax|fls?|obs?|cls?|bsns?" + End, Options)]
    private static partial Regex WoodwindWords();

    [GeneratedRegex(Start + "guitars?|gitarren?|gtrs?|banjos?|mandolins?|ukuleles?|electric bass|e-?bass" + End, Options)]
    private static partial Regex GuitarWords();

    [GeneratedRegex(Start + "pianos?|pianist|the grand|klavier|flügel|celestas?|celeste|harpsichords?|cembalo|organs?|orgel|keys|keyboards?|rhodes|wurlitzer|harps?|harfen?" + End, Options)]
    private static partial Regex KeyWords();

    [GeneratedRegex(Start + @"strings?|streicher|violins?|violinen?|geigen?|violas?|bratschen?|(?:violon)?cell[oi]s?|(?:double|contra|string) ?bass(?:es)?|kontrabässe|kontrabass|vlns?|vlas?|vcs?|vlcs?|cbs?|\d+ ?v" + End, Options)]
    private static partial Regex StringWords();

    [GeneratedRegex(Start + "basses|bässe" + End, Options)]
    private static partial Regex Basses();
}
