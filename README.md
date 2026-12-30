# Composer Atlas

Composer Atlas is a Windows app for building reusable Cubase templates. Choose instruments and patches from different vendors, arrange them as tracks, set colors and routing, and export the result as a file that Cubase Pro, Artist or Elements can import.

**You need Cubase Pro, Artist or Elements to import the exported tracks.** The export for Artist and Elements is new. Import and playback were tested in version 15 of both with small projects. Cubase AI and LE are not supported. See [Cubase compatibility](#cubase-compatibility).

Its companion app, [Plugin Atlas](https://github.com/dreammaster38/PluginAtlas), finds the VST3 instruments installed on your computer and makes them available here. See [Working with Plugin Atlas](#working-with-plugin-atlas).

**[Download the latest release](https://github.com/dreammaster38/ComposerAtlas/releases/latest)**

![Template editor with the patch library grouped by vendor, library and folder, eight string tracks, the properties of the selected track and the limits of Cubase Elements](docs/images/editor.png)

## Contents

- [Installation](#installation)
- [Quick start](#quick-start)
- [Cubase compatibility](#cubase-compatibility)
- [Supported instruments](#supported-instruments)
- [Features](#features)
- [Working with Plugin Atlas](#working-with-plugin-atlas)
- [Limitations](#limitations)
- [Development](#development)
- [License](#license)

## Installation

Composer Atlas runs on 64-bit Windows (x64), version 10 1809 or later. To use an exported template, you need [Cubase Pro, Artist or Elements](#cubase-compatibility) and the instruments it contains. Export was tested with Cubase Pro, Artist and Elements 15, Opus 1.6.7 and Kontakt 8.15.2.

1. Open the [latest release](https://github.com/dreammaster38/ComposerAtlas/releases/latest).
2. Download and run `ComposerAtlasApp-win-Setup.exe`. To use the app without installing it, download `ComposerAtlasApp-win-Portable.zip` instead.
3. Optional: install [Plugin Atlas](https://github.com/dreammaster38/PluginAtlas/releases/latest) to use your other VST3 instruments as well.

The setup does not need administrator rights and installs to `%LocalAppData%\ComposerAtlasApp`. It is not code-signed, so Windows SmartScreen may show a warning when you start it.

**Updates:** At startup, the app looks for a newer release on GitHub and downloads it in the background. This also works in the portable version. You can then restart right away from the bar at the top. Otherwise, the update is installed the next time you open the app. After an update, a window shows what is new once.

**Your data:** The catalog and settings are stored in `%LocalAppData%\ComposerAtlas`. They are kept when you uninstall the app.

## Quick start

The fastest way from a list of instruments to Cubase tracks:

1. Press **T** or select **Quick pick…**.
2. Tick the instruments and patches you want.
3. Check your Cubase edition and select **Create Cubase file**. The file is saved in `Documents\Composer Atlas\Cubase-Import`.
4. In Cubase Pro, open **File → Import → Track Archive…** and choose the file.
5. Select the tracks, keep **New Track** and **Channel and Inspector Settings**, and confirm with **OK**.

In Cubase Artist or Elements, open **File → Import → DAWproject** instead of steps 4 and 5.

To keep working on the selection, choose **Add to template** instead. You can then edit the tracks, save the template and export it later.

## Cubase compatibility

Cubase Pro gets a track archive. Cubase Artist and Elements cannot import this format and get a DAWproject file. Composer Atlas asks for your edition on the first start. You can change it at the top of the window. The editor then adapts its settings and shows how much of the edition's limits your template uses.

| Cubase feature | Used for | Pro | Artist | Elements | AI / LE |
| --- | --- | --- | --- | --- | --- |
| Track archives | Export for Cubase Pro | Yes | No | No | No |
| DAWproject | Export for Cubase Artist and Elements | Yes | Yes | Version 15 | No |
| Expression maps | Articulations assigned to tracks | Yes | No | No | No |
| REVerence | Reverb in hall channels, export for Cubase Pro | Yes | No | No | No |
| RoomWorks SE | Reverb in hall channels, export for Cubase Artist and Elements | Yes | Yes | Yes | Yes |

Source: [Steinberg's edition comparison](https://www.steinberg.net/cubase/compare-editions/) for Cubase 16, as of December 2026.

Steinberg does not list DAWproject for Cubase Elements 16, but Cubase Elements 15 imported our test file. Try a small export first if you use Elements 16.

The export for Cubase Artist and Elements leaves out expression maps, MIDI channels and the chosen REVerence program. Elements is also limited to 24 instrument tracks, 16 groups, 8 FX channels and 8 inserts per channel, and Artist to 32 groups. Composer Atlas does not let you add more than that, because Cubase would leave it out and show a message for each item. A larger template, for example one made for Cubase Pro, can be opened and reduced but not exported until it fits. Deferred tracks do not count.

| Cubase version | Status |
| --- | --- |
| Pro 15 | Tested with track archives |
| Pro 16 | Not tested yet |
| Pro 14 and earlier | Not tested |
| Artist 15 | Import and playback tested with small DAWproject files, including one exported by the app |
| Elements 15 | Import and playback tested with small DAWproject files, including one exported by the app |
| Artist and Elements, other versions | Not tested yet |

You can build and save templates in Composer Atlas without Cubase, but AI and LE cannot import the exported files. For hall channels in Cubase Pro, the REVerence content supplied with Cubase Pro must be installed.

## Supported instruments

| Source | What you can choose |
| --- | --- |
| EastWest libraries | Individual patches from every installed library that Opus can play, such as Hollywood Orchestra, Stormdrum or Ra |
| Kontakt libraries | Individual patches (`.nki`) from registered libraries and from folders you added in Kontakt 8 or in the settings, loaded in Kontakt 8. Snapshots are not listed |
| Spitfire Audio plug-ins | The included NKS presets of BBC Symphony Orchestra, Appassionata Strings, Symphonic Motions, Originals Cinematic Pads and Originals Epic Choir |
| Steinberg Retrologue | The synthesizer as an instrument track |
| Other VST3 instruments | Every instrument found by Plugin Atlas, with its default sound |
| Your own VST3 presets | Presets you saved to the catalog |

The instruments and sound libraries themselves are not included.

## Features

### Quick pick

- Searches all available instruments by name, vendor or folder.
- Lists them by vendor, library and folder, or groups them by vendor or type, and lets you select several at once, or all search results.
- Puts tracks in a Cubase folder when you tick a whole group.
- Sets up groups and reverb by instrument family, groups only, or no routing.
- Creates the file for Cubase Pro, Artist or Elements directly or adds the tracks to the open template.

![Quick pick with three selected Steinberg instruments](docs/images/quick-pick.png)

### Template editor

- Shows the patch library, the tracks and the properties of the selected track side by side.
- Lists patches by vendor, library and folder.
- Finds patches by search text, vendor, library or favorites.
- Keeps your own searches in the source box at the top of the patch library. Type a search and press **Enter** to keep it. The **×** next to a search removes it.
- Adds tracks by button, double-click, **Enter** or drag and drop.
- Saves the sound of an imported track as your own VST3 preset. **Remove preset…** deletes presets you no longer need.
- Edits track name, MIDI channel, color, role and export setting.
- Marks values as inherited, individual or locked, so later changes do not overwrite your own decisions.
- Supports undo and redo, and saves templates as `.ctemplate` files.

### Routing and reverb

- Sends tracks to group channels, chosen automatically by instrument family or by your own group name.
- Adds a reverb send with an adjustable level. Each group can have its own hall channel.
- Exports hall channels as FX channels with Cubase's REVerence and the program you choose. Cubase Artist and Elements get RoomWorks SE instead.
- Adds insert effects to tracks, groups and hall channels in the order you choose. Pick from the VST3 effects found by Plugin Atlas.
- Assigns Cubase expression maps and shows which required articulations are missing from a map.

![Dialog for routing the selected tracks to groups and hall channels](docs/images/routing.png)

Each hall channel has its own name and REVerence program:

![Dialog for hall channels with the channel CA Strings Hall and the program Bright Viennese Hall](docs/images/hall-channels.png)

Insert effects are applied from top to bottom:

![Insert effects dialog with Pro-Q 4, Crystalline and Raum on a violin track](docs/images/insert-effects.png)

### Cubase export and import

- Exports Cubase track archives (XML) with instruments, track colors, folders, groups, hall channels, send levels, insert effects and expression maps.
- Exports DAWproject files for Cubase Artist and Elements with the same instruments, folders, groups, sends and insert effects.
- Matches track colors to the Cubase palette in track archives.
- Follows your Cubase edition: shows its track, group and hall channel limits while you edit and rejects changes that would exceed them.
- Checks the template before export. **Check export…** lists problems such as missing patches or plug-ins, and you can export only the tracks that are ready.
- Loads instruments in a separate process to save their sound in the archive. The first time, a Kontakt patch takes about 20 to 40 seconds. Older EastWest patches (`.ewi`), such as those of Stormdrum, and Spitfire presets are also loaded once. After that, they come from the local catalog.
- Creates a setup package with instructions if an instrument cannot be loaded automatically. This is only available for Cubase Pro.
- Imports track archives from Cubase with **Import XML…**.

### Modules

Save a group of tracks, such as a string section, as a reusable module (`.cmodule`). Modules have versions. When you update one in a template, you see the changes first and choose which to apply. Locked values stay as they are.

### Variants and checkpoints

- Keep several variants of a template for sketching, composing, orchestration, mixing or low memory. The variant determines which tracks are exported by default.
- Save checkpoints, compare them with other variants and restore an earlier state.
- Add tracks that are missing from other variants without changing their existing tracks.

### Resources

Set limits for the number of active instruments and for memory use. Composer Atlas warns you when a template exceeds them and suggests tracks to defer. Deferred tracks stay in the template but are left out of the Cubase export. Memory use can only be estimated if you enter a value per instrument.

### Instrument preview

Load an instrument without opening Cubase and play it with the on-screen keys or a MIDI input. **Panic** stops all notes. This feature is still being tested, see [Limitations](#limitations).

### Language and appearance

The app is available in English and German, with a light or dark theme or the Windows setting. You can change both under **Settings** at the bottom of the menu.

### Library folders

Composer Atlas finds libraries through the EastWest configuration, the folders you added in Kontakt 8 and the entries of installers in the Windows registry. If a library is missing, add its folder under **Settings → Search for libraries**. You can add several folders, and each can hold libraries of different vendors. Clear **Search subfolders** for a folder if only the library or the files directly in it should be found. The app detects the supported formats by itself and leaves out folders whose name ends in `Samples`.

The search runs in the background, so you can leave the settings and keep working. If it takes longer, a bar at the bottom of the window shows it. Select **Cancel** there to stop it. The libraries known so far stay in the list. **Refresh** in the patch library searches again.

You can turn off the registry search there. A Kontakt library that is then only found in a folder gets its name from that folder. If this differs from the registered name, tracks in existing templates no longer find their patches until you turn the search on again.

### Keyboard shortcuts

| Shortcut | Action |
| --- | --- |
| **T** | Open Quick pick |
| **Ctrl+Enter** | Create the Cubase file in Quick pick |
| **Ctrl+F** | Go to the search box in Quick pick |
| **Enter** | Add the selected patch |
| **Left** / **Right** | Close / open a group in the patch library |
| **Shift+Del** | Remove the search shown in the source box |
| **Del** | Remove the selected tracks, or the selected presets in the patch library |
| **Ctrl+O** / **Ctrl+S** | Open / save a template |
| **Ctrl+Z** / **Ctrl+Y** | Undo / redo |

## Working with Plugin Atlas

[Plugin Atlas](https://github.com/dreammaster38/PluginAtlas) scans your plug-in folders and saves the VST3 instruments and effects it finds. Composer Atlas reads this list:

1. Install Plugin Atlas and select **Analyze all**.
2. Switch to Composer Atlas. The list is updated when its window becomes active.
3. Find the instruments in **Quick pick** or in the patch library under **Plugin Atlas · VST3**. The effects appear under **Routing → Insert effects…**.
4. Run the analysis in Plugin Atlas again after you install or remove plug-ins.

**Do you need both apps?** No. Composer Atlas works without Plugin Atlas for the EastWest libraries, Kontakt libraries, Spitfire presets, Retrologue and your own presets. You only need Plugin Atlas to list your other VST3 instruments and your insert effects. The effect list requires a version of Plugin Atlas that includes effects in its analysis.

## Limitations

- Cubase is the only supported DAW. Only version 15 has been tested, Artist and Elements only with small projects. See [Cubase compatibility](#cubase-compatibility).
- Opus performances (`.opb`), such as those of Hollywood Orchestrator, are not listed. If a library contains Opus and older PLAY patches, only the Opus patches are listed.
- Each track can have one send.
- Insert effects are added with their default settings. Your own settings are only kept for effects on instrument tracks imported from a Cubase track archive.
- Cubase must find an effect itself. If it does not scan the folder the effect is in, the insert stays empty and Cubase shows a warning.
- Every import into Cubase creates new group and hall channels, even if channels with the same name exist.
- Track colors can look different if the Cubase project uses its own color palette.
- **Import XML…** does not read MIDI parts, automation, routing, or group and effect channels. Nested folders are not kept.
- Instrument preview has not been tested with a MIDI keyboard, and audible playback with Opus has not been confirmed.

## Development

Composer Atlas is written in C# with .NET 11 and WinUI 3. It stores its catalog in SQLite. Instrument preview is a separate C++ program based on the Steinberg VST3 SDK.

### Prerequisites

- .NET SDK 11.0.101 or a later 11.0.1xx patch
- Visual Studio 2026 with the WinUI and C++ build tools
- Windows SDK
- Git
- CMake 3.25 or later
- A checkout of [Plugin Atlas](https://github.com/dreammaster38/PluginAtlas), including its native scanner

The project expects Plugin Atlas at `../VST/PluginManager`, relative to this repository:

```powershell
git clone https://github.com/dreammaster38/PluginAtlas ../VST/PluginManager
../VST/PluginManager/build-native.ps1
```

### Build and run

Build the native preview, using the VST3 SDK that the Plugin Atlas script downloaded:

```powershell
cmake -S native -B native/build -G "Visual Studio 18 2026" -A x64 -DVST3_SDK_ROOT="$((Resolve-Path ../VST/PluginManager/.cache/vst3sdk).Path)"
cmake --build native/build --config Release --target ComposerAtlas.Preview
```

Start the app:

```powershell
dotnet run --project src/ComposerAtlas.App/ComposerAtlas.App.csproj -p:Platform=x64
```

Search the patch catalog from the command line:

```powershell
dotnet run --project src/ComposerAtlas.Cli -- catalog --search "violins legato"
```

### Tests

```powershell
dotnet run --project tests/ComposerAtlas.Core.Tests
```

### Build the setup

```powershell
.\build-setup.ps1 -Version 1.0.0
```

This needs the release builds of `ComposerAtlas.Preview` and the Plugin Atlas scanner. [Velopack](https://velopack.io) creates `dist/setup/ComposerAtlasApp-win-Setup.exe`, which includes both programs.

### Publish a release

First add the changes to [CHANGELOG.md](CHANGELOG.md) under the new version number. The app shows this section once after the update. It shows nothing if the section is missing.

A version tag starts the [release workflow](.github/workflows/release.yml). It builds and tests the app, then publishes a release with the setup and a portable ZIP file. The Plugin Atlas scanner is built from the current `main` branch of the [PluginAtlas repository](https://github.com/dreammaster38/PluginAtlas). Starting the workflow manually under **Actions** only stores a test setup as an artifact.

```powershell
git tag v1.0.1
git push origin v1.0.1
```

### Project documents

These documents are in German.

| Document | Content |
| --- | --- |
| [Product requirements](PRD.md) | Operation, scope and conflict rules |
| [Glossary](GLOSSARY.md) | Shared terms |
| [Architecture](ARCHITECTURE.md) | Responsibilities, data flow and decisions |
| [Roadmap](ROADMAP.md) | Phases and verifiable results |
| [Work packages](docs/issues/README.md) | Order, dependencies and acceptance |
| [Template editor](docs/issues/008-template-editor.md) | Details of the editor and Quick pick |
| [Cubase export](docs/issues/009-cubase-export.md) | Exchanging tracks with Cubase |
| [DAWproject export](docs/issues/010-dawproject-export.md) | Export for Cubase Artist and Elements, edition limits |
| [Opus test log](docs/research/opus.md) | Results and limits of the Cubase tests |
| [DAWproject test log](docs/research/dawproject.md) | Import tests in Cubase Pro, Artist and Elements |
| [Development guidelines](AGENTS.md) | How changes are made in this project |

## License

Copyright (c) 2026 Thomas Guenther

This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/. This notice applies to all files in this repository unless stated otherwise. The source files carry the notice as well and refer to this section.

In short: you may use, modify and share Composer Atlas, also commercially. If you distribute a modified version, you must make the source code of the changed files available under the same license. The [license text](LICENSE) is what counts.

If you improve something, I'd be happy if you shared it back as a [pull request](CONTRIBUTING.md). This is a request, not a requirement.

The components used by the app have their own licenses, listed in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
