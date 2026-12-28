// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

#include "pluginterfaces/gui/iplugview.h"
#include "pluginterfaces/vst/ivstaudioprocessor.h"
#include "pluginterfaces/vst/ivsteditcontroller.h"
#include "pluginterfaces/vst/ivstprocesscontext.h"
#include "public.sdk/source/common/memorystream.h"
#include "public.sdk/source/vst/hosting/eventlist.h"
#include "public.sdk/source/vst/hosting/hostclasses.h"
#include "public.sdk/source/vst/hosting/plugprovider.h"
#include "public.sdk/source/vst/vstpresetfile.h"

#include <windows.h>
#include <mmsystem.h>
#include <objbase.h>
#include <ole2.h>
#include <shellapi.h>
#include <shlobj.h>
#include <algorithm>
#include <array>
#include <cmath>
#include <filesystem>
#include <fstream>
#include <iostream>
#include <sstream>
#include <string_view>
#include <stdexcept>
#include <thread>
#include <vector>

namespace {
using namespace Steinberg;
using namespace Steinberg::Vst;
constexpr int blockSize = 512;
constexpr int sampleRate = 48000;

struct AudioOutput {
    struct Block {
        std::array<short, blockSize * 2> samples {};
        WAVEHDR header {};
    };
    HWAVEOUT device {};
    HANDLE reusable {};
    std::array<Block, 4> blocks {};

    void open()
    {
        const WAVEFORMATEX format {WAVE_FORMAT_PCM, 2, sampleRate, sampleRate * 4, 4, 16, 0};
        reusable = CreateEventW(nullptr, TRUE, FALSE, nullptr);
        if (!reusable || waveOutOpen(&device, WAVE_MAPPER, &format, reinterpret_cast<DWORD_PTR>(reusable),
                                    0, CALLBACK_EVENT) != MMSYSERR_NOERROR)
            throw std::runtime_error("Default Windows audio output is unavailable.");
        for (auto& block : blocks) {
            block.header.lpData = reinterpret_cast<char*>(block.samples.data());
            block.header.dwBufferLength = static_cast<DWORD>(sizeof(block.samples));
            if (waveOutPrepareHeader(device, &block.header, sizeof(WAVEHDR)) != MMSYSERR_NOERROR)
                throw std::runtime_error("Windows audio buffer could not be prepared.");
        }
    }

    ~AudioOutput()
    {
        if (device) {
            waveOutReset(device);
            for (auto& block : blocks)
                if (block.header.dwFlags & WHDR_PREPARED)
                    waveOutUnprepareHeader(device, &block.header, sizeof(WAVEHDR));
            waveOutClose(device);
        }
        if (reusable)
            CloseHandle(reusable);
    }
};

struct Notes {
    EventList events {1024};
    std::array<bool, 128> active {};
    std::array<bool, 128> held {};
    bool sustain {};
    bool muted {true};

    void stop(int pitch)
    {
        if (!active[pitch])
            return;
        Event event {};
        event.type = Event::kNoteOffEvent;
        event.noteOff.pitch = static_cast<int16>(pitch);
        event.noteOff.noteId = pitch;
        events.addEvent(event);
        active[pitch] = false;
    }

    void press(int pitch, int velocity)
    {
        stop(pitch);
        Event event {};
        event.type = Event::kNoteOnEvent;
        event.noteOn.pitch = static_cast<int16>(pitch);
        event.noteOn.velocity = static_cast<float>(velocity) / 127.0f;
        event.noteOn.noteId = pitch;
        events.addEvent(event);
        muted = false;
        held[pitch] = active[pitch] = true;
    }

    void release(int pitch)
    {
        held[pitch] = false;
        if (!sustain)
            stop(pitch);
    }

    void pedal(bool down)
    {
        sustain = down;
        if (!down)
            for (int pitch = 0; pitch < 128; ++pitch)
                if (!held[pitch])
                    stop(pitch);
    }

    void panic()
    {
        // Drop queued note-ons, and also send note-offs for any voices from prior blocks.
        events.clear();
        for (int pitch = 0; pitch < 128; ++pitch) {
            active[pitch] = true;
            stop(pitch);
        }
        held.fill(false);
        sustain = false;
        muted = true;
    }
};

std::vector<char> readFile(const wchar_t* path)
{
    std::ifstream file(std::filesystem::path(path), std::ios::binary | std::ios::ate);
    const auto length = file.tellg();
    if (length <= 0 || length > 128 * 1024 * 1024)
        throw std::runtime_error("Invalid preview state size.");
    std::vector<char> data(static_cast<size_t>(length));
    if (!file.seekg(0).read(data.data(), length))
        throw std::runtime_error("Preview state could not be read.");
    return data;
}

void writeState(const std::filesystem::path& path, MemoryStream& stream)
{
    std::ofstream file(path, std::ios::binary | std::ios::trunc);
    file.write(stream.getData(), static_cast<std::streamsize>(stream.getSize()));
    if (!file)
        throw std::runtime_error("Instrument state could not be written.");
}

void pumpMessages(DWORD duration)
{
    const auto deadline = GetTickCount64() + duration;
    for (auto now = GetTickCount64(); now < deadline; now = GetTickCount64()) {
        MSG message {};
        while (PeekMessageW(&message, nullptr, 0, 0, PM_REMOVE)) {
            TranslateMessage(&message);
            DispatchMessageW(&message);
        }
        MsgWaitForMultipleObjectsEx(0, nullptr, static_cast<DWORD>(deadline - now), QS_ALLINPUT, MWMO_INPUTAVAILABLE);
    }
}

// Keeps the plug-in editor in a window outside the desktop. The instance lives until the process ends.
class HiddenEditor : public IPlugFrame {
public:
    HiddenEditor(IEditController* controller)
    {
        WNDCLASSW type {};
        type.lpfnWndProc = DefWindowProcW;
        type.hInstance = GetModuleHandleW(nullptr);
        type.lpszClassName = L"ComposerAtlasHiddenEditor";
        RegisterClassW(&type);
        view = owned(controller->createView(ViewType::kEditor));
        ViewRect size {};
        if (!view)
            throw std::runtime_error("The instrument has no usable editor.");
        // Kontakt reports its size only after it is attached.
        if (view->getSize(&size) != kResultOk || size.getWidth() <= 0 || size.getHeight() <= 0)
            size = ViewRect(0, 0, 1000, 700);
        window = CreateWindowExW(WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE, type.lpszClassName, L"", WS_POPUP | WS_CLIPCHILDREN,
                                 -30000, -30000, size.getWidth(), size.getHeight(), nullptr, nullptr, type.hInstance, nullptr);
        view->setFrame(this);
        ShowWindow(window, SW_SHOWNOACTIVATE);
        if (!window || view->attached(window, kPlatformTypeHWND) != kResultOk)
            throw std::runtime_error("The instrument editor could not be opened.");
    }

    void close()
    {
        view->setFrame(nullptr);
        view->removed();
        view = nullptr;
        DestroyWindow(window);
    }

    // Hands the file to the drop target of the editor, exactly as Explorer would.
    bool drop(const wchar_t* path)
    {
        std::vector<HWND> windows {window};
        EnumChildWindows(window, [](HWND child, LPARAM list) {
            reinterpret_cast<std::vector<HWND>*>(list)->push_back(child);
            return TRUE;
        }, reinterpret_cast<LPARAM>(&windows));
        IShellItem* item {};
        IDataObject* data {};
        if (FAILED(SHCreateItemFromParsingName(path, nullptr, IID_PPV_ARGS(&item))))
            throw std::runtime_error("The patch file could not be opened.");
        const auto bound = item->BindToHandler(nullptr, BHID_DataObject, IID_PPV_ARGS(&data));
        item->Release();
        if (FAILED(bound))
            throw std::runtime_error("The patch file could not be opened.");
        bool accepted = false;
        for (const auto target : windows) {
            // OLE keeps the registered interface of a window in this process under this property.
            const auto receiver = static_cast<IDropTarget*>(GetPropW(target, L"OleDropTargetInterface"));
            RECT area {};
            if (!receiver || !GetWindowRect(target, &area))
                continue;
            const POINTL point {(area.left + area.right) / 2, (area.top + area.bottom) / 2};
            DWORD effect = DROPEFFECT_COPY | DROPEFFECT_LINK | DROPEFFECT_MOVE;
            if (FAILED(receiver->DragEnter(data, MK_LBUTTON, point, &effect)))
                continue;
            for (int step = 0; step < 4; ++step) {
                pumpMessages(60);
                effect = DROPEFFECT_COPY | DROPEFFECT_LINK | DROPEFFECT_MOVE;
                receiver->DragOver(MK_LBUTTON, point, &effect);
            }
            if (effect == DROPEFFECT_NONE) {
                receiver->DragLeave();
                continue;
            }
            effect = DROPEFFECT_COPY | DROPEFFECT_LINK | DROPEFFECT_MOVE;
            accepted = SUCCEEDED(receiver->Drop(data, 0, point, &effect));
            if (accepted)
                break;
        }
        data->Release();
        return accepted;
    }

    tresult PLUGIN_API resizeView(IPlugView* resized, ViewRect* size) SMTG_OVERRIDE
    {
        SetWindowPos(window, nullptr, 0, 0, size->getWidth(), size->getHeight(), SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE);
        return resized->onSize(size);
    }

    tresult PLUGIN_API queryInterface(const TUID id, void** object) SMTG_OVERRIDE
    {
        if (FUnknownPrivate::iidEqual(id, IPlugFrame::iid) || FUnknownPrivate::iidEqual(id, FUnknown::iid)) {
            *object = this;
            return kResultTrue;
        }
        *object = nullptr;
        return kNoInterface;
    }
    uint32 PLUGIN_API addRef() SMTG_OVERRIDE { return 1; }
    uint32 PLUGIN_API release() SMTG_OVERRIDE { return 1; }

private:
    IPtr<IPlugView> view;
    HWND window {};
};

TSize stateSize(IComponent* component)
{
    MemoryStream state;
    return component->getState(&state) == kResultOk ? state.getSize() : 0;
}

// Loads a patch file that the plug-in accepts only through its editor.
void loadDroppedPatch(IComponent* component, IEditController* controller, const wchar_t* path)
{
    if (!controller)
        throw std::runtime_error("The instrument has no usable editor.");
    pumpMessages(500);
    HiddenEditor editor(controller);
    pumpMessages(1500);
    const auto empty = stateSize(component);
    bool accepted = false;
    for (int attempt = 0; attempt < 5 && !(accepted = editor.drop(path)); ++attempt)
        pumpMessages(1000);
    if (!accepted)
        throw std::runtime_error("The instrument did not accept the patch file.");
    // Loading continues in the background. The state is complete once it stops growing.
    TSize last = 0;
    int unchanged = 0;
    for (int step = 0; step < 80 && unchanged < 4; ++step) {
        pumpMessages(500);
        const auto size = stateSize(component);
        unchanged = size > empty + 1024 && size == last ? unchanged + 1 : 0;
        last = size;
    }
    if (unchanged < 4)
        throw std::runtime_error("The instrument did not load the patch file.");
    editor.close();
}

// Reports the buses and stores the component and controller state for a Cubase track archive.
void capture(IComponent* component, IEditController* controller, IAudioProcessor* processor, const std::filesystem::path& target)
{
    // Some instruments finish their setup on the message thread.
    pumpMessages(750);

    MemoryStream state;
    if (component->getState(&state) != kResultOk)
        throw std::runtime_error("The instrument did not provide its state.");
    MemoryStream editor;
    if (controller && controller->getState(&editor) != kResultOk)
        editor.setSize(0);
    writeState(std::filesystem::path(target) += L".component", state);
    writeState(std::filesystem::path(target) += L".controller", editor);

    const auto audio = [&](const char* label, BusDirection direction) {
        for (int32 index = 0; index < component->getBusCount(kAudio, direction); ++index) {
            SpeakerArrangement arrangement {};
            if (processor->getBusArrangement(direction, index, arrangement) != kResultOk)
                throw std::runtime_error("The instrument did not describe its audio buses.");
            std::cout << label << ' ' << arrangement << '\n';
        }
    };
    const auto events = [&](const char* label, BusDirection direction) {
        for (int32 index = 0; index < component->getBusCount(kEvent, direction); ++index) {
            BusInfo bus {};
            if (component->getBusInfo(kEvent, direction, index, bus) != kResultOk)
                throw std::runtime_error("The instrument did not describe its event buses.");
            const auto name = std::filesystem::path(reinterpret_cast<const wchar_t*>(bus.name)).u8string();
            std::cout << label << ' ' << bus.channelCount << ' ' << std::string(name.begin(), name.end()) << '\n';
        }
    };
    audio("audio-in", kInput);
    audio("audio-out", kOutput);
    events("event-in", kInput);
    events("event-out", kOutput);
    for (int32 index = 0; controller && index < controller->getParameterCount(); ++index) {
        ParameterInfo parameter {};
        if (controller->getParameterInfo(index, parameter) == kResultOk && (parameter.flags & ParameterInfo::kIsBypass)) {
            std::cout << "bypass " << parameter.id << '\n';
            break;
        }
    }
    std::cout << "READY" << std::endl;
}

void drainCommands(std::string& pending, Notes& notes, AudioOutput& output, float& gain, bool& running)
{
    const auto pipe = GetStdHandle(STD_INPUT_HANDLE);
    DWORD available {};
    if (!PeekNamedPipe(pipe, nullptr, 0, nullptr, &available, nullptr)) {
        running = false;
        return;
    }
    if (!available)
        return;
    std::array<char, 1024> buffer {};
    DWORD count {};
    if (!ReadFile(pipe, buffer.data(), std::min(available, static_cast<DWORD>(buffer.size())), &count, nullptr) || !count) {
        running = false;
        return;
    }
    pending.append(buffer.data(), count);
    for (auto newline = pending.find('\n'); newline != std::string::npos; newline = pending.find('\n')) {
        std::istringstream input(pending.substr(0, newline));
        pending.erase(0, newline + 1);
        std::string command;
        int value {};
        int velocity {};
        input >> command;
        if (command == "panic") {
            notes.panic();
            waveOutReset(output.device);
        } else if (command == "quit") {
            running = false;
        } else if (command == "gain" && input >> value) {
            gain = static_cast<float>(std::clamp(value, 0, 100)) / 100.0f;
        } else if (command == "sustain" && input >> value) {
            notes.pedal(value != 0);
        } else if (input >> value && value >= 0 && value < 128) {
            if (command == "on" && input >> velocity && velocity > 0 && velocity < 128)
                notes.press(value, velocity);
            else if (command == "off")
                notes.release(value);
        }
    }
    if (pending.size() > 1024)
        throw std::runtime_error("Invalid preview command.");
}

void run(const wchar_t* modulePath, const wchar_t* classId, std::wstring_view mode, const wchar_t* statePath,
         std::wstring_view operation, const std::filesystem::path& captureTarget)
{
    const bool check = operation == L"--check" || operation == L"--check-level";
    const auto trace = [check](const char* stage) { if (check) std::cerr << stage << std::endl; };
    std::string error;
    auto widePath = std::filesystem::path(modulePath).u8string();
    HostApplication host;
    trace("Loading VST3 module");
    const auto module = VST3::Hosting::Module::create(std::string(widePath.begin(), widePath.end()), error);
    if (!module)
        throw std::runtime_error(error);
    const auto& factory = module->getFactory();
    factory.setHostContext(&host);
    PluginContextFactory::instance().setPluginContext(&host);
    const auto classes = factory.classInfos();
    const std::wstring selected(classId);
    const auto type = std::find_if(classes.begin(), classes.end(), [&](const auto& entry) {
        return entry.category() == kVstAudioEffectClass && entry.ID().toString() == std::string(selected.begin(), selected.end());
    });
    if (type == classes.end())
        throw std::runtime_error("Instrument class was not found in the VST3 module.");
    PlugProvider provider(factory, *type);
    trace("Initializing VST3 instrument");
    if (!provider.initialize())
        throw std::runtime_error("VST3 instrument initialization failed.");
    const auto component = provider.getComponentPtr();
    const auto controller = provider.getControllerPtr();
    FUnknownPtr<IAudioProcessor> processor(component.get());
    // Effects can be captured as well. Only playing needs an event input.
    if (!processor || component->getBusCount(kAudio, kOutput) < 1
        || captureTarget.empty() && component->getBusCount(kEvent, kInput) < 1)
        throw std::runtime_error("The VST3 instrument has no usable audio or event bus.");

    if (mode == L"drop") {
        trace("Loading patch file");
        loadDroppedPatch(component.get(), controller.get(), statePath);
    } else if (mode != L"default") {
        trace("Restoring instrument state");
        auto data = readFile(statePath);
        MemoryStream stream(data.data(), static_cast<TSize>(data.size()));
        if (mode == L"preset") {
            const auto uid = FUID::fromTUID(type->ID().data());
            if (!PresetFile::loadPreset(&stream, uid, component.get(), controller.get()))
                throw std::runtime_error("The instrument did not accept the VST3 preset.");
        } else if (mode == L"component") {
            if (component->setState(&stream) != kResultOk)
                throw std::runtime_error("The instrument did not accept the preview state.");
            stream.seek(0, IBStream::kIBSeekSet, nullptr);
            if (controller)
                controller->setComponentState(&stream);
        } else {
            throw std::runtime_error("Unknown preview state type.");
        }
    }

    if (!captureTarget.empty()) {
        capture(component.get(), controller.get(), processor.get(), captureTarget);
        // Plug-ins must release locks they share with other processes, so they are unloaded normally.
        // The result is complete, a crash or an endless wait during teardown no longer matters.
        SetErrorMode(SEM_FAILCRITICALERRORS | SEM_NOGPFAULTERRORBOX);
        std::thread([] {
            Sleep(5000);
            TerminateProcess(GetCurrentProcess(), 0);
        }).detach();
        return;
    }

    SpeakerArrangement stereo = SpeakerArr::kStereo;
    trace("Configuring audio buses");
    processor->setBusArrangements(nullptr, 0, &stereo, 1);
    BusInfo mainBus {};
    if (component->getBusInfo(kAudio, kOutput, 0, mainBus) != kResultOk || mainBus.channelCount < 1 || mainBus.channelCount > 2)
        throw std::runtime_error("The preview requires a mono or stereo main output.");
    component->activateBus(kAudio, kOutput, 0, true);
    component->activateBus(kEvent, kInput, 0, true);
    ProcessSetup setup {kRealtime, kSample32, blockSize, sampleRate};
    if (processor->setupProcessing(setup) != kResultOk || component->setActive(true) != kResultOk)
        throw std::runtime_error("VST3 audio processing could not be configured.");
    struct Processing {
        IComponent* component;
        IAudioProcessor* processor;
        ~Processing() { processor->setProcessing(false); component->setActive(false); }
    } processing {component.get(), processor.get()};
    processor->setProcessing(true);

    Notes notes;
    std::array<float, blockSize> left {}, right {};
    float* samples[] {left.data(), right.data()};
    const auto outputCount = component->getBusCount(kAudio, kOutput);
    std::vector<AudioBusBuffers> buses(static_cast<size_t>(outputCount));
    buses.front().numChannels = mainBus.channelCount;
    buses.front().channelBuffers32 = samples;
    ProcessData frame {};
    frame.processMode = kRealtime;
    frame.symbolicSampleSize = kSample32;
    frame.numSamples = blockSize;
    frame.numOutputs = outputCount;
    frame.outputs = buses.data();
    frame.inputEvents = &notes.events;
    ProcessContext context {};
    context.sampleRate = sampleRate;
    context.tempo = 120;
    context.timeSigNumerator = context.timeSigDenominator = 4;
    context.state = ProcessContext::kTempoValid | ProcessContext::kTimeSigValid;
    frame.processContext = &context;
    auto process = [&] {
        left.fill(0);
        right.fill(0);
        buses.front().silenceFlags = 0;
        if (processor->process(frame) != kResultOk)
            throw std::runtime_error("The VST3 instrument failed to process a preview block.");
        notes.events.clear();
        context.projectTimeSamples += blockSize;
    };
    if (check) {
        trace("Processing a silent block");
        process();
        if (operation == L"--check-level") {
            float peak = 0;
            int invalid = 0;
            // Some instruments load their samples in the background, have a low range or follow the transport.
            // The note is therefore repeated in real time and in several octaves while the transport runs.
            context.state |= ProcessContext::kPlaying | ProcessContext::kProjectTimeMusicValid;
            const auto noteBlocks = static_cast<int>(sampleRate / blockSize);
            for (int block = 0; block < 40 * noteBlocks && (block < noteBlocks || peak == 0 && !invalid); ++block) {
                if (block % noteBlocks == 0)
                    notes.press(60 - 12 * (block / noteBlocks % 3), 88);
                if (block >= noteBlocks)
                    Sleep(static_cast<DWORD>(1000 * blockSize / sampleRate));
                context.projectTimeMusic = context.projectTimeSamples / context.sampleRate * context.tempo / 60;
                process();
                for (const auto* channel : samples)
                    for (int index = 0; index < blockSize; ++index) {
                        const auto value = channel[index];
                        if (std::isfinite(value))
                            peak = std::max(peak, std::abs(value));
                        else
                            ++invalid;
                    }
            }
            std::cout << "Peak at instrument output: " << peak << ", non-finite samples: " << invalid << std::endl;
            if (peak == 0 || invalid)
                throw std::runtime_error("No usable preview samples.");
        }
        std::cout << "READY" << std::endl;
        return;
    }

    AudioOutput audio;
    audio.open();
    if (waveOutPause(audio.device) != MMSYSERR_NOERROR)
        throw std::runtime_error("Windows audio playback could not be primed.");
    std::cout << "READY" << std::endl;
    bool running = true;
    std::string pending;
    float gain = 0.25f;
    bool primed = false;
    while (running) {
        MSG message {};
        while (PeekMessageW(&message, nullptr, 0, 0, PM_REMOVE)) {
            TranslateMessage(&message);
            DispatchMessageW(&message);
        }
        drainCommands(pending, notes, audio, gain, running);
        if (!running)
            break;
        // Reset before scanning the headers, so a buffer returned during the scan can wake the host.
        ResetEvent(audio.reusable);
        for (auto& block : audio.blocks) {
            if (block.header.dwFlags & WHDR_INQUEUE)
                continue;
            process();
            const auto pcm = [&](float sample) -> short {
                if (notes.muted || !std::isfinite(sample))
                    return 0;
                return static_cast<short>(std::clamp(sample * gain, -1.0f, 1.0f) * 32767.0f);
            };
            const auto& other = mainBus.channelCount == 2 ? right : left;
            for (int i = 0; i < blockSize; ++i) {
                block.samples[i * 2] = pcm(left[i]);
                block.samples[i * 2 + 1] = pcm(other[i]);
            }
            if (waveOutWrite(audio.device, &block.header, sizeof(WAVEHDR)) != MMSYSERR_NOERROR)
                throw std::runtime_error("Windows audio playback failed.");
        }
        if (!primed) {
            if (waveOutRestart(audio.device) != MMSYSERR_NOERROR)
                throw std::runtime_error("Windows audio playback could not start.");
            primed = true;
        }
        // The timeout lets notes, volume changes and panic through even between audio notifications.
        MsgWaitForMultipleObjectsEx(1, &audio.reusable, 8, QS_ALLINPUT, MWMO_INPUTAVAILABLE);
    }
}

bool checkEvents()
{
    Notes notes;
    notes.press(60, 88);
    notes.pedal(true);
    notes.release(60);
    if (!notes.active[60] || notes.held[60] || notes.events.getEventCount() != 1)
        return false;
    notes.panic();
    Event event {};
    if (notes.sustain || notes.active[60] || !notes.muted || notes.events.getEventCount() != 128
        || notes.events.getEvent(60, event) != kResultOk || event.type != Event::kNoteOffEvent || event.noteOff.pitch != 60)
        return false;
    notes.events.clear();
    notes.press(60, 88);
    notes.release(60);
    return !notes.muted && !notes.active[60] && notes.events.getEventCount() == 2;
}
}

int wmain(int argc, wchar_t** argv)
{
    if (argc == 2 && std::wstring_view(argv[1]) == L"--check-events") {
        if (!checkEvents())
            return 1;
        std::cout << "PASS: note input, sustain, panic and playing after panic." << std::endl;
        return 0;
    }
    if (argc < 6)
        return 2;
    const std::wstring_view operation(argv[5]);
    const bool capturing = operation == L"--capture";
    if (argc != (capturing ? 7 : 6)
        || !capturing && operation != L"--play" && operation != L"--check" && operation != L"--check-level")
        return 2;
    const auto com = OleInitialize(nullptr);
    int result = 0;
    try {
        run(argv[1], argv[2], argv[3], argv[4], operation, capturing ? std::filesystem::path(argv[6]) : std::filesystem::path());
    } catch (const std::exception& error) {
        std::cerr << error.what() << std::endl;
        result = 1;
    }
    if (SUCCEEDED(com))
        OleUninitialize();
    if (capturing)
        TerminateProcess(GetCurrentProcess(), static_cast<UINT>(result));
    return result;
}
