// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Diagnostics;
using System.Text;
using ComposerAtlas.Core.Export;

namespace ComposerAtlas.App;

/// <summary>Reads the state of an installed VST3 plug-in in a separate process.</summary>
internal static class Vst3StateCapture
{
    public static Task<CapturedVst3State> CaptureAsync(string module, string classId, string? preset, CancellationToken cancellation) =>
        CaptureAsync(module, classId, preset is null ? "default" : "preset", preset ?? "", TimeSpan.FromSeconds(60), cancellation);

    public static Task<CapturedVst3State> CaptureEffectAsync(string module, string classId, CancellationToken cancellation) =>
        CaptureAsync(module, classId, "default", "", TimeSpan.FromSeconds(60), cancellation, effect: true);

    /// <summary>Loads a patch file that the plug-in only accepts by drag and drop, in an editor outside the desktop.</summary>
    public static Task<CapturedVst3State> CapturePatchAsync(string module, string classId, string patchFile, CancellationToken cancellation) =>
        CaptureAsync(module, classId, "drop", patchFile, TimeSpan.FromMinutes(4), cancellation);

    private static async Task<CapturedVst3State> CaptureAsync(string module, string classId, string mode, string input, TimeSpan limit,
        CancellationToken cancellation, bool effect = false)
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
                var report = await process.StandardOutput.ReadToEndAsync(timeout.Token);
                await process.WaitForExitAsync(timeout.Token);
                var lines = report.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (!lines.Contains("READY"))
                    throw new InvalidOperationException((await errors).Trim());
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
