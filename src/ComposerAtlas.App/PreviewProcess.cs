// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.Diagnostics;

namespace ComposerAtlas.App;

internal sealed class PreviewProcess : IDisposable
{
    private readonly Process process;
    private readonly Task<string> errors;

    public PreviewProcess(string module, string classId, string mode, string statePath)
    {
        var executable = Path.Combine(AppContext.BaseDirectory, "ComposerAtlas.Preview.exe");
        var info = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in new[] { module, classId, mode, statePath, "--play" })
            info.ArgumentList.Add(argument);
        process = Process.Start(info) ?? throw new InvalidOperationException("VST3 preview process could not start.");
        errors = process.StandardError.ReadToEndAsync();
    }

    public async Task WaitUntilReadyAsync(CancellationToken cancellation)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(45));
        try
        {
            while (await process.StandardOutput.ReadLineAsync(timeout.Token) is { } line)
            {
                if (line == "READY")
                {
                    _ = process.StandardOutput.ReadToEndAsync();
                    return;
                }
            }
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            throw new InvalidOperationException("VST3 preview timed out.");
        }
        throw new InvalidOperationException((await errors.WaitAsync(timeout.Token)).Trim());
    }

    public async Task<string> WaitForExitAsync(CancellationToken cancellation)
    {
        await process.WaitForExitAsync(cancellation);
        return (await errors.WaitAsync(cancellation)).Trim();
    }

    public void Send(string command)
    {
        try
        {
            if (!process.HasExited)
            {
                process.StandardInput.WriteLine(command);
                process.StandardInput.Flush();
            }
        }
        catch (IOException) { /* The host may have exited after the check. */ }
    }

    public void Dispose()
    {
        try
        {
            Send("quit");
            if (!process.WaitForExit(350))
                process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException) when (process.HasExited) { }
        finally { process.Dispose(); }
    }
}
