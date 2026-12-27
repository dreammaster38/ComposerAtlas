// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Buffers.Binary;
using System.Text;

namespace ComposerAtlas.Core.Export;

/// <summary>Factory programs of the Cubase reverb REVerence. They only differ in their impulse and room picture.</summary>
public static class CubaseHallPrograms
{
    public const string Default = "Bright Viennese Hall";
    private const string Content = @"vstsound:\\EDFE55748323416B9461F85C3E56DBC0\";

    // A state starts with the impulse, repeats it for the active program and continues with the program name,
    // the number of pictures, the picture and the parameters. All texts have a fixed length in UTF-16.
    private const int TextLength = 1024;
    private const int ImpulseCopy = 0x408;
    private const int ProgramName = ImpulseCopy + TextLength;
    private const int PictureCount = ProgramName + TextLength;
    private const int Picture = PictureCount + 4;

    private static readonly Program[] Programs =
    [
        new("Austrian Concert Hall", @".Large Hall\Austrian Concert Hall 1\2 Channel Stereo 1\Austrian Concert Hall.wav", @".Large Hall\Austrian Concert Hall 1\Austrian Concert Hall 1.jpg"),
        new("Dutch Concert Hall 1a", @".Large Hall\Dutch Concert Hall 1\2 Channel Stereo 1\Dutch Concert Hall 1a.wav", @".Large Hall\Dutch Concert Hall 1\Dutch Concert Hall 1.jpg"),
        new("Japanese Concert Hall", @".Large Hall\Japanese Concert Hall 1\2 Channel Stereo 1\Japanese Concert Hall.wav", @".Large Hall\Japanese Concert Hall 1\Japanese Concert Hall 1.jpg"),
        new("Large Viennese Hall 1", @".Large Hall\Large Viennese Hall 1\2 Channel Stereo 1\Large Viennese Hall 1.wav", @".Large Hall\Large Viennese Hall 1\Large Viennese Hall 1.jpg"),
        new("Medium Concert Hall", @".Large Hall\Medium Sized Concert Hall 1\2 Channel Stereo 1\Medium Concert Hall.wav", @".Large Hall\Medium Sized Concert Hall 1\Medium Sized Concert Hall 1.jpg"),
        new("Bright Viennese Hall", @".Small Hall\Bright Viennese Hall 1\2 Channel Stereo 1\Bright Viennese Hall.wav", @".Small Hall\Bright Viennese Hall 1\Bright Viennese Hall 1.jpg"),
        new("Music Academy", @".Small Hall\Music Academy 1\2 Channel Stereo 1\Music Academy.wav", @".Small Hall\Music Academy 1\Music Academy 1.jpg"),
        new("Small Hall", @".Small Hall\Small Hall 1\2 Channel Stereo 1\Small Hall.wav", @".Small Hall\Small Hall 1\Smal Hall 1.jpg"),
        new("Absorptive Stage", @".Large Room\Absorptive Stage 1\2 Channel Stereo 1\Absorptive Stage.wav", @".Large Room\Absorptive Stage 1\Absorptive Stage 1.jpg"),
        new("Ballroom", @".Large Room\Ballroom 1\2 Channel Stereo 1\Ballroom.wav", @".Large Room\Ballroom 1\Fotolia_2966042_X.jpg"),
        new("Grand NY Ballroom", @".Large Room\Grand NY Ballroom 1\2 Channel Stereo 1\Grand NY Ballroom.wav", @".Large Room\Grand NY Ballroom 1\Grand NY Ballroom 1.jpg"),
        new("Large Ambience Room", @".Large Room\Large Ambience Room 1\2 Channel Stereo 1\Large Ambience Room.wav", @".Large Room\Large Ambience Room 1\Large Ambience Room 1.jpg"),
        new("Large Live Stage", @".Large Room\Large Live Stage 1\2 Channel Stereo 1\Large Live Stage.wav", @".Large Room\Large Live Stage 1\Large Live Stage 1.jpg"),
        new("Old French Theatre", @".Large Room\Old French Theater 1\2 Channel Stereo 1\Old French Theatre.wav", @".Large Room\Old French Theater 1\Old French Theater 1.jpg"),
        new("LA Studio", @".Studio\LA Studio 1\2 Channel Stereo\LA Studio.wav", @".Studio\LA Studio 1\LA Studio 1.jpg"),
        new("Ny Studio A", @".Studio\NY Studio 1\2 Channel Stereo 1\NY Studio A.wav", @".Studio\NY Studio 1\NY Studio 1.jpg"),
        new("Tokyo Studio", @".Studio\Tokyo Studio 1\2 Channel Stereo 1\Tokyo Studio.wav", @".Studio\Tokyo Studio 1\Tokyo Studio 1.jpg"),
        new("English Chapel", @".Church\English Chapel 1\2 Channel Stereo 1\English Chapel.wav", @".Church\English Chapel 1\English Chapel 1.jpg"),
        new("French Stone Chapel", @".Church\French Stone Chapel 1\2 Channel Stereo\French Stone Chapel.wav", @".Church\French Stone Chapel 1\French Stone Chapel 1.jpg"),
        new("Live Wooden Church", @".Church\Live Wooden Church 1\2 Channel Stereo\Live Wooden Church.wav", @".Church\Live Wooden Church 1\Live Wooden Church 1.jpg"),
        new("New York City Church A", @".Church\New York City Church 1\2 Channel Stereo 1\New York City Church a.wav", @".Church\New York City Church 1\New York City Church 1.jpg"),
        new("Warm Wooden Church A", @".Church\Warm Wooden Church 1\2 Channel Stereo 1\Warm Wooden Church a.wav", @".Church\Warm Wooden Church 1\Warm Wooden Church 1.jpg"),
        new("Plate At 2sec", @".Special Machine\Plate 1\2 Channel Stereo 3\Plate at 2sec.wav", null),
        new("Plate At 3sec", @".Special Machine\Plate 1\2 Channel Stereo 2\Plate at 3sec.wav", null),
        new("Plate At 4sec", @".Special Machine\Plate 1\2 Channel Stereo 1\Plate at 4sec.wav", null)
    ];

    public static IReadOnlyList<string> Names { get; } = Programs.Select(program => program.Name).ToArray();

    internal static byte[] CreateState(byte[] reference, string name)
    {
        var program = Programs.SingleOrDefault(item => item.Name == name)
            ?? throw new InvalidDataException($"Unknown REVerence program: {name}");
        var state = reference.ToArray();
        Write(state, 0, Content + program.Impulse);
        Write(state, ImpulseCopy, Content + program.Impulse);
        Write(state, ProgramName, program.Name);
        if (program.Picture is { } picture)
        {
            Write(state, Picture, Content + picture);
            return state;
        }
        BinaryPrimitives.WriteInt32LittleEndian(state.AsSpan(PictureCount), 0);
        return [.. state.AsSpan(0, Picture), .. state.AsSpan(Picture + TextLength)];
    }

    private static void Write(byte[] state, int offset, string text)
    {
        var field = state.AsSpan(offset, TextLength);
        field.Clear();
        Encoding.Unicode.GetBytes(text, field[..^2]);
    }

    private sealed record Program(string Name, string Impulse, string? Picture);
}
