// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

using System.ComponentModel;
using ComposerAtlas.Core;
using ComposerAtlas.Core.Export;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.Devices.Enumeration;
using Windows.Devices.Midi;

namespace ComposerAtlas.App;

public sealed partial class MainWindow
{
    private void SetPreviewLabels()
    {
        SetItems(CatalogSource, ["EastWest · Opus", "Steinberg · Retrologue", Text("NativePresetSource"),
            "Audio Imperia · Nucleus", Text("AllInstruments"), "Plugin Atlas · VST3"]);
        CatalogSource.SelectedIndex = Math.Max(CatalogSource.SelectedIndex, 0);
        AutomationProperties.SetName(CatalogSource, Text("Library"));
        PreviewButton.Content = Text("Preview");
    }

    private async void CatalogSourceChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!ready)
            return;
        FavoritesBox.IsEnabled = CatalogSource.SelectedIndex == 0;
        UpdateReferenceButton();
        PreviewButton.Visibility = CatalogSource.SelectedIndex == NucleusSourceIndex ? Visibility.Collapsed : Visibility.Visible;
        vendor = null;
        Browse();
        await ScanCatalogSourceAsync(refresh: false);
    }

    private async void PreviewClicked(object sender, RoutedEventArgs args) => await WithFileOperation(async () =>
    {
        if (Patches.SelectedItem is not StoredPatch patch)
            return;

        using var closing = new CancellationTokenSource();
        PreviewProcess? host = null;
        MidiInPort? input = null;
        string? temporaryState = null;
        bool suppressKeyEvents = false;
        bool initialized = false;
        var status = ComparisonText(Text("PreviewLoading"));
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
        const int velocity = 88;
        var level = new Slider { Header = Text("PreviewVolume"), Minimum = 0, Maximum = 100, Value = 25 };
        var picker = new ComboBox { Header = Text("PreviewMidi"), HorizontalAlignment = HorizontalAlignment.Stretch };
        var devices = new List<PreviewDevice> { new(Text("PreviewNoMidi"), null) };
        picker.DisplayMemberPath = nameof(PreviewDevice.Name);
        picker.ItemsSource = devices.ToArray();
        picker.SelectedIndex = 0;
        var panic = new Button { Content = Text("PreviewPanic"), IsEnabled = false };
        var piano = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3 };
        var names = new[] { "C", "D", "E", "F", "G", "A", "B", "C" };
        var offsets = new[] { 0, 2, 4, 5, 7, 9, 11, 12 };
        for (var index = 0; index < names.Length; index++)
        {
            var note = 60 + offsets[index];
            var key = new ToggleButton { Content = names[index], MinWidth = 28, Padding = new Thickness(5), IsEnabled = false };
            AutomationProperties.SetName(key, $"{names[index]}{(index == 7 ? 5 : 4)}");
            key.Checked += (_, _) => { if (!suppressKeyEvents) host?.Send(FormattableString.Invariant($"on {note} {velocity}")); };
            key.Unchecked += (_, _) => { if (!suppressKeyEvents) host?.Send(FormattableString.Invariant($"off {note}")); };
            piano.Children.Add(key);
        }
        void SetPlayable(bool playable)
        {
            initialized = panic.IsEnabled = playable;
            foreach (var key in piano.Children.OfType<ToggleButton>())
                key.IsEnabled = playable;
        }
        void ClearNotes()
        {
            host?.Send("panic");
            suppressKeyEvents = true;
            foreach (var key in piano.Children.OfType<ToggleButton>())
                key.IsChecked = false;
            suppressKeyEvents = false;
        }
        panic.Click += (_, _) => ClearNotes();
        level.ValueChanged += (_, _) => host?.Send(FormattableString.Invariant($"gain {(int)level.Value}"));

        var midiStatus = ComparisonText("");
        var fields = new StackPanel
        {
            Spacing = 9,
            Children = { status, picker, midiStatus, level, ComparisonText(Text("PreviewKeys")), piano, panic }
        };
        var dialog = ProductionDialog($"{Text("PreviewTitle")} · {patch.Name}", fields, "");
        dialog.CloseButtonText = Text("PreviewClose");
        var generation = 0;

        picker.SelectionChanged += async (_, _) =>
        {
            var selection = ++generation;
            ClearNotes();
            input?.Dispose();
            input = null;
            midiStatus.Text = "";
            if (picker.SelectedItem is not PreviewDevice { Id: { } id })
                return;
            try
            {
                var port = await MidiInPort.FromIdAsync(id);
                if (closing.IsCancellationRequested || generation != selection)
                {
                    port?.Dispose();
                    return;
                }
                input = port;
                if (port is null)
                {
                    midiStatus.Text = Text("PreviewMidiUnavailable");
                    return;
                }
                port.MessageReceived += (source, message) =>
                {
                    var command = MidiCommand(message.Message);
                    if (command is null)
                        return;
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        if (!closing.IsCancellationRequested && ReferenceEquals(input, source) && initialized)
                            host?.Send(command);
                    });
                };
            }
            catch (Exception error) when (error is UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
            {
                if (!closing.IsCancellationRequested && generation == selection)
                    midiStatus.Text = Text("PreviewMidiUnavailable");
            }
        };

        dialog.Opened += async (_, _) =>
        {
            try
            {
                var retrologue = patch.Reference.Library == RetrologueCatalog.Library;
                var module = retrologue ? RetrologueCatalog.ModulePath :
                    OpusCatalog.FindInstallation()?.ModulePath ?? throw new InvalidOperationException(Text("PreviewOpusMissing"));
                var classId = retrologue ? RetrologueCatalog.ClassId : OpusCatalog.OpusClassId;
                if (!retrologue)
                    await viewModel.EnsureOpusLibrariesAsync();
                string? state;
                if (retrologue)
                    state = RetrologueCatalog.ResolvePreset(patch.Reference.RelativePath);
                else if (OpusCatalog.IsPlayPatch(patch.Reference))
                    state = OpusCatalog.ResolvePatch(viewModel.OpusLibraries(), patch.Reference);
                else
                {
                    temporaryState = Path.Combine(Path.GetTempPath(), $"ComposerAtlas-{Guid.NewGuid():N}.state");
                    var data = await Task.Run(() => CubaseArchiveExporter.CreateOpusPreviewState(
                        viewModel.OpusLibraries(), patch.Reference), closing.Token);
                    closing.Token.ThrowIfCancellationRequested();
                    File.WriteAllBytes(temporaryState, data);
                    state = temporaryState;
                }
                closing.Token.ThrowIfCancellationRequested();
                host = new PreviewProcess(module, classId, state is null ? "default" : retrologue ? "preset" : temporaryState is null ? "drop" : "component", state ?? "");
                await host.WaitUntilReadyAsync(closing.Token);
                closing.Token.ThrowIfCancellationRequested();
                SetPlayable(true);
                host.Send(FormattableString.Invariant($"gain {(int)level.Value}"));
                status.Text = Text("PreviewReady");
                _ = ReadMidiDevicesAsync();
                var error = await host.WaitForExitAsync(closing.Token);
                SetPlayable(false);
                if (!closing.IsCancellationRequested)
                    status.Text = Format("PreviewFailed", ErrorText.Translate(error));
            }
            catch (OperationCanceledException) when (closing.IsCancellationRequested) { }
            catch (Exception error) when (error is IOException or InvalidOperationException or UnauthorizedAccessException
                or Win32Exception or InvalidDataException)
            {
                if (!closing.IsCancellationRequested)
                    status.Text = Format("PreviewFailed", ErrorText.Describe(error));
            }
        };

        async Task ReadMidiDevicesAsync()
        {
            try
            {
                var found = await DeviceInformation.FindAllAsync(MidiInPort.GetDeviceSelector());
                if (closing.IsCancellationRequested)
                    return;
                devices.AddRange(found.Select(device => new PreviewDevice(device.Name, device.Id)));
                picker.ItemsSource = devices.ToArray();
                picker.SelectedIndex = 0;
            }
            catch (Exception error) when (error is UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
            {
                if (!closing.IsCancellationRequested)
                    midiStatus.Text = Text("PreviewMidiUnavailable");
            }
        }

        try { await dialog.ShowAsync(); }
        finally
        {
            closing.Cancel();
            input?.Dispose();
            host?.Dispose();
            if (temporaryState is not null)
                File.Delete(temporaryState);
        }
    });

    private static string? MidiCommand(IMidiMessage message) => message switch
    {
        MidiNoteOnMessage { Velocity: > 0 } note => FormattableString.Invariant($"on {note.Note} {note.Velocity}"),
        MidiNoteOnMessage note => FormattableString.Invariant($"off {note.Note}"),
        MidiNoteOffMessage note => FormattableString.Invariant($"off {note.Note}"),
        MidiControlChangeMessage { Controller: 64 } control => control.ControlValue >= 64 ? "sustain 1" : "sustain 0",
        MidiControlChangeMessage { Controller: 120 or 123 } => "panic",
        _ => null
    };

    private sealed record PreviewDevice(string Name, string? Id)
    {
        public override string ToString() => Name;
    }
}
