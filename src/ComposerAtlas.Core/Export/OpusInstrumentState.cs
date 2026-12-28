// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;

namespace ComposerAtlas.Core.Export;

internal sealed class OpusInstrumentState
{
    private const int HeaderSize = 20;
    private static ReadOnlySpan<byte> GzipSignature => [0x1f, 0x8b, 0x08];
    private readonly byte[] header;
    private readonly byte[] trailer;
    private readonly JsonObject performance;

    public OpusInstrumentState(string hex)
    {
        var state = Decode(hex);
        // The bundled archive stores the editor JSON immediately after the gzip performance.
        var editorOffset = state.AsSpan(HeaderSize).IndexOf("{\"bounds\":"u8);
        if (editorOffset < 0)
            throw new InvalidDataException("The Opus reference editor state is missing.");

        header = state[..HeaderSize];
        trailer = state[(HeaderSize + editorOffset)..];
        performance = ReadPerformance(state, editorOffset);
    }

    public static string ReadPatchLocator(string hex)
    {
        var state = Decode(hex);
        var editorOffset = state.AsSpan(HeaderSize).IndexOf("{\"bounds\":"u8);
        var performance = ReadPerformance(state, editorOffset < 0 ? state.Length - HeaderSize : editorOffset);
        if (performance["zones"]![0]?["instrument"] is not JsonObject instrument
            || instrument["class"]?.GetValue<string>() != "Instrument"
            || instrument["locator"]?.GetValue<string>() is not { Length: > 0 } locator)
            throw new InvalidDataException("Opus does not contain a supported library patch.");
        return locator;
    }

    /// <summary>Opus leaves out the path of a patch that was loaded by drag and drop. Without it the patch cannot be identified later.</summary>
    public static byte[] CompleteLocator(byte[] state, string relativePath)
    {
        CheckHeader(state);
        var editorOffset = state.AsSpan(HeaderSize).IndexOf("{\"bounds\":"u8);
        var length = editorOffset < 0 ? state.Length - HeaderSize : editorOffset;
        var performance = ReadPerformance(state, length);
        if (performance["zones"]![0]?["instrument"] is not JsonObject instrument
            || instrument["locator"]?.GetValue<string>() is not { Length: > 0 } locator)
            throw new InvalidDataException("Opus does not contain a supported library patch.");
        if (!locator.EndsWith("//", StringComparison.Ordinal))
            return state;
        instrument["locator"] = locator[..^1] + relativePath;
        return Pack(state.AsSpan(0, HeaderSize), performance, state.AsSpan(HeaderSize + length));
    }

    private static byte[] Pack(ReadOnlySpan<byte> header, JsonObject performance, ReadOnlySpan<byte> trailer)
    {
        using var buffer = new MemoryStream();
        buffer.Write(header);
        using (var gzip = new GZipStream(buffer, CompressionLevel.Optimal, leaveOpen: true))
        {
            using var writer = new System.Text.Json.Utf8JsonWriter(gzip);
            performance.WriteTo(writer);
        }
        buffer.Write(trailer);
        return buffer.ToArray();
    }

    private static JsonObject ReadPerformance(byte[] state, int gzipLength)
    {
        var performance = Inflate(state, gzipLength);
        if (performance["class"]?.GetValue<string>() != "Performance"
            || performance["zones"] is not JsonArray { Count: 1 })
            throw new InvalidDataException("The Opus state must contain exactly one instrument zone.");
        return performance;
    }

    private static byte[] Decode(string hex)
    {
        var bytes = Convert.FromHexString(string.Concat(hex.Where(character => !char.IsWhiteSpace(character))));
        CheckHeader(bytes);
        return bytes;
    }

    public string InsertPatch(string file)
    {
        var state = File.ReadAllBytes(file);
        CheckHeader(state);
        var instrument = Inflate(state, state.Length - HeaderSize);
        if (instrument["class"]?.GetValue<string>() != "Instrument"
            || instrument["name"] is null || instrument["locator"] is null)
            throw new InvalidDataException($"Unsupported Opus instrument state: {file}");

        var replacement = (JsonObject)performance.DeepClone();
        replacement["zones"]![0]!["instrument"] = instrument;
        var hex = Convert.ToHexString(Pack(header, replacement, trailer));
        var lines = new StringBuilder(hex.Length + hex.Length / 64 + 2).Append('\n');
        for (var index = 0; index < hex.Length; index += 64)
            lines.Append(hex.AsSpan(index, Math.Min(64, hex.Length - index))).Append('\n');
        return lines.ToString();
    }

    private static void CheckHeader(byte[] state)
    {
        if (state.Length < HeaderSize + GzipSignature.Length
            || !state.AsSpan(HeaderSize, GzipSignature.Length).SequenceEqual(GzipSignature))
            throw new InvalidDataException("Unsupported Opus instrument state header.");
    }

    private static JsonObject Inflate(byte[] data, int length)
    {
        using var buffer = new MemoryStream(data, HeaderSize, length);
        using var gzip = new GZipStream(buffer, CompressionMode.Decompress);
        return JsonNode.Parse(gzip) as JsonObject
            ?? throw new InvalidDataException("Expected a JSON object in the Opus state.");
    }
}
