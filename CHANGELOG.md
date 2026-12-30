# Changelog

Composer Atlas shows the entries of a new version once after an update.

## Unreleased

### New

- The settings are now a page instead of a window. You can add several folders in which Composer Atlas looks for libraries and presets. It detects EastWest, Kontakt, Spitfire Audio and Retrologue by itself. For each folder, you can choose whether its subfolders are searched.
- A new setting turns the search for libraries in the Windows registry on or off.
- The search for libraries continues when you leave the settings. A bar at the bottom of every page shows it and lets you cancel it.
- **Quick pick** lists instruments by vendor, library and folder, like the patch library. Ticking a vendor or library selects everything below it. Each library folder still gets its own folder in Cubase.

## 1.4.0

### New

- Composer Atlas finds all Kontakt libraries, not only Nucleus: registered libraries and the folders you added in Kontakt 8.
- The patch library lists the presets of BBC Symphony Orchestra, Appassionata Strings, Symphonic Motions, Cinematic Pads and Epic Choir from Spitfire Audio.
- The new page **About Composer Atlas** at the bottom of the menu shows the installed version, the copyright, the licenses and links to the release notes and the issue list. The licenses are no longer in the settings.

### Fixed

- Opening a group in **Quick pick** scrolls its entries into view. The list no longer jumps when you open or close a group.

## 1.3.0

### New

- After an update, Composer Atlas shows what is new in this window.

## 1.2.0

### New

- Composer Atlas finds all installed EastWest libraries, such as Stormdrum 3, Ra and Silk, not only Hollywood Strings. Older `.ewi` patches are loaded once in Opus, which takes about 8 seconds per patch.
- Type your own searches in the source box of the patch library and keep them in the list. You can remove them there at any time. They replace the fixed EastWest, Steinberg and Audio Imperia entries.
- The patch library lists patches by vendor, library and folder.
- Saved VST3 presets have their own group and can be removed from the catalog.

### Fixed

- Opus patches load one after the other. Loading several at once could crash or hang Opus.

## 1.1.1

### Fixed

- Screen readers now read the names of patches, tracks and other list entries instead of internal data.

## 1.1.0

### New

- **Cubase Artist and Elements:** Export templates as DAWproject files, with instruments, folders, groups, sends and insert effects. Import and playback were tested in version 15 of both with a small test project.
- **Choose your Cubase edition:** The app asks once on the first start. You can change the edition at the top of the window at any time.
- **Edition limits:** For Artist and Elements, the editor shows how much of the limits you use and does not let you go above them.
- **Insert effects:** Add VST3 effects to tracks, groups and hall channels. This requires a version of Plugin Atlas that includes effects in its analysis.

### Good to know

- Exports for Artist and Elements use RoomWorks SE instead of REVerence and leave out expression maps and MIDI channels.
- Templates saved with 1.1.0 cannot be opened in earlier versions. Existing templates still open in 1.1.0.

## 1.0.1

### New

- Composer Atlas is now licensed under the Mozilla Public License 2.0.
- Settings now show the license, third-party licenses and a link to the source code.
- The setup includes the license files of all bundled components.
