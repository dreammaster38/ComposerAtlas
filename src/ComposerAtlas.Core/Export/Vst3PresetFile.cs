// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Text;

namespace ComposerAtlas.Core.Export;

/// <summary>The preset format of the VST3 SDK: a header, the component and controller state, and a list of both.</summary>
internal static class Vst3PresetFile
{
    private const int HeaderSize = 48;

    internal static byte[] Create(string classId, byte[] component, byte[] controller)
    {
        if (!Guid.TryParseExact(classId, "N", out _))
            throw new InvalidDataException("Invalid VST3 class identifier.");
        (string Id, byte[] Data)[] chunks = controller.Length == 0 ? [("Comp", component)] : [("Comp", component), ("Cont", controller)];
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write("VST3"u8);
        writer.Write(1);
        writer.Write(Encoding.ASCII.GetBytes(classId.ToUpperInvariant()));
        writer.Write(HeaderSize + chunks.Sum(chunk => (long)chunk.Data.Length));
        foreach (var chunk in chunks)
            writer.Write(chunk.Data);
        writer.Write("List"u8);
        writer.Write(chunks.Length);
        long offset = HeaderSize;
        foreach (var chunk in chunks)
        {
            writer.Write(Encoding.ASCII.GetBytes(chunk.Id));
            writer.Write(offset);
            writer.Write((long)chunk.Data.Length);
            offset += chunk.Data.Length;
        }
        return stream.ToArray();
    }
}
