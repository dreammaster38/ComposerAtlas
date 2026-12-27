// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Diagnostics;
using System.Text.Json;

namespace ComposerAtlas.App;

internal sealed record ScannedInstrument(string ClassId, string Name, string? Version);

internal static class PluginAtlasScanner
{
    public static async Task<ScannedInstrument> ScanAsync(string modulePath, string classId)
    {
        var executable = Path.Combine(AppContext.BaseDirectory, "PluginAtlas.Scanner.Native.exe");
        if (!File.Exists(executable) || !Path.Exists(modulePath))
            throw new FileNotFoundException("Plugin Atlas scanner or VST3 module was not found.");
        var reportFile = Path.Combine(Path.GetTempPath(), $"composer-atlas-scan-{Guid.NewGuid():N}.json");
        try
        {
            var options = new ProcessStartInfo(executable)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
            };
            foreach (var argument in new[] { "--plugin", modulePath, "--output", reportFile })
                options.ArgumentList.Add(argument);
            using var process = Process.Start(options) ?? throw new InvalidOperationException("Plugin Atlas did not start.");
            var stdout = process.StandardOutput.BaseStream.CopyToAsync(Stream.Null);
            var stderr = process.StandardError.BaseStream.CopyToAsync(Stream.Null);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            try
            {
                await process.WaitForExitAsync(timeout.Token);
                await Task.WhenAll(stdout, stderr).WaitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
                throw new InvalidOperationException("Plugin Atlas scan timed out.");
            }
            if (process.ExitCode != 0 || !File.Exists(reportFile))
                throw new InvalidOperationException("Plugin Atlas could not scan the VST3 module.");
            using var stream = File.OpenRead(reportFile);
            var report = await JsonSerializer.DeserializeAsync<Report>(stream, JsonSerializerOptions.Web);
            if (report is not { ProtocolVersion: 1, Classes: { } classes, ModulePath: { } scannedPath }
                || !string.Equals(Path.GetFullPath(scannedPath), Path.GetFullPath(modulePath), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Unexpected Plugin Atlas report.");
            return classes.FirstOrDefault(entry => string.Equals(entry.ClassId, classId, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidDataException("Plugin Atlas did not find the expected instrument class.");
        }
        finally { File.Delete(reportFile); }
    }

    private sealed record Report(int ProtocolVersion, string? ModulePath, ScannedInstrument[]? Classes);
}
