// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Diagnostics;
using System.Text;
using ComposerAtlas.Core;
using ComposerAtlas.Core.Export;

namespace ComposerAtlas.App;

/// <summary>Reads the state of an installed VST3 plug-in in a separate process.</summary>
internal static class Vst3StateCapture
{
    private static readonly TimeSpan UnloadLimit = TimeSpan.FromSeconds(10);
    // Opus instances that start or end at the same time fight over their settings files. They crash, hang or lose settings.
    private static readonly SemaphoreSlim opusAccess = new(1);

    public static Task<CapturedVst3State> CaptureAsync(string module, string classId, string? preset, CancellationToken cancellation) =>
        CaptureAsync(module, classId, preset is null ? "default" : "preset", preset ?? "", TimeSpan.FromSeconds(60), cancellation);

    public static Task<CapturedVst3State> CaptureEffectAsync(string module, string classId, CancellationToken cancellation) =>
        CaptureAsync(module, classId, "default", "", TimeSpan.FromSeconds(60), cancellation, effect: true);

    /// <summary>Loads a patch file that the plug-in only accepts by drag and drop, in an editor outside the desktop.</summary>
    public static Task<CapturedVst3State> CapturePatchAsync(string module, string classId, string patchFile, CancellationToken cancellation) =>
        CaptureAsync(module, classId, "drop", patchFile, TimeSpan.FromMinutes(4), cancellation);

    /// <summary>Restores a stored component state and reads what the plug-in makes of it.</summary>
    public static async Task<CapturedVst3State> CaptureStateAsync(string module, string classId, byte[] state, CancellationToken cancellation)
    {
        var input = Path.GetTempFileName();
        try
        {
            await File.WriteAllBytesAsync(input, state, cancellation);
            return await CaptureAsync(module, classId, "component", input, TimeSpan.FromSeconds(60), cancellation);
        }
        finally { File.Delete(input); }
    }

    private static async Task<CapturedVst3State> CaptureAsync(string module, string classId, string mode, string input, TimeSpan limit,
        CancellationToken cancellation, bool effect = false)
    {
        if (!classId.Equals(OpusCatalog.OpusClassId, StringComparison.OrdinalIgnoreCase))
            return await RunAsync(module, classId, mode, input, limit, cancellation, effect);
        await opusAccess.WaitAsync(cancellation);
        try { return await RunAsync(module, classId, mode, input, limit, cancellation, effect); }
        finally { opusAccess.Release(); }
    }

    private static async Task<CapturedVst3State> RunAsync(string module, string classId, string mode, string input, TimeSpan limit,
        CancellationToken cancellation, bool effect)
    {
        var executable = Path.Combine(AppContext.BaseDirectory, "ComposerAtlas.Preview.exe");
        if (!File.Exists(executable) || !Path.Exists(module))
            throw new FileNotFoundException("The VST3 host or instrument module was not found.");
        var folder = Directory.CreateTempSubdirectory("composer-atlas-state-");
        try
        {
            var target = Path.Combine(folder.FullName, "state");
            var info = new ProcessStartInfo(executable)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8
            };
            foreach (var argument in new[] { module, classId.ToUpperInvariant(), mode, input, "--capture", target })
                info.ArgumentList.Add(argument);
            using var process = Process.Start(info) ?? throw new InvalidOperationException("The VST3 host did not start.");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            timeout.CancelAfter(limit);
            try
            {
                var errors = process.StandardError.ReadToEndAsync(timeout.Token);
                var lines = new List<string>();
                while (!lines.Contains("READY") && await process.StandardOutput.ReadLineAsync(timeout.Token) is { } line)
                    lines.Add(line.Trim());
                if (!lines.Contains("READY"))
                    throw new InvalidOperationException((await errors).Trim());
                // The state is complete. Some plug-ins hang while they are unloaded.
                using var unloading = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);
                unloading.CancelAfter(UnloadLimit);
                try { await process.WaitForExitAsync(unloading.Token); }
                catch (OperationCanceledException) when (!timeout.IsCancellationRequested) { }
                return CapturedVst3State.Parse(lines, await File.ReadAllBytesAsync(target + ".component", cancellation),
                    await File.ReadAllBytesAsync(target + ".controller", cancellation), effect);
            }
            catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
            {
                throw new InvalidOperationException("The VST3 instrument did not respond in time.");
            }
            finally
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                    await process.WaitForExitAsync(CancellationToken.None);
                }
            }
        }
        finally
        {
            foreach (var file in folder.GetFiles("state.*"))
                file.Delete();
            folder.Delete();
        }
    }
}
