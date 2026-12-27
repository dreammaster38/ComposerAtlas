# Composer Atlas

Composer Atlas soll unter Windows aus Instrumenten und Effekten verschiedener Hersteller wiederverwendbare Templates erstellen. Das erste Ziel ist eine spielbereite EastWest-Opus-Spur in Cubase.

**Stand** Der WinUI-Editor liest den SQLite-Katalog, legt Opus-Spuren an, speichert `.ctemplate`-Dateien und tauscht Opus-Spuren über XML-Spurarchive mit Cubase aus. Für den Export ordnet er Spurfarben der Cubase-Palette zu. Ein Export mit zwei Opus-Spuren wurde in Cubase importiert. Beide Patches erzeugten nach dem automatischen Laden Signal. Die [Schnellauswahl](docs/issues/008-template-editor.md#schnellauswahl) erstellt aus markierten Plug-ins und Patches direkt ein Cubase-XML.

## Einstieg

1. Den [WinUI-Editor](docs/issues/008-template-editor.md) starten.
2. Den Speichertest aus [Arbeitspaket 005](docs/issues/005-projektdatei.md) ausführen.
3. Die installierte Opus-Bibliothek mit der [Katalogsuche](docs/issues/006-opus-bibliothekskatalog.md) durchsuchen.
4. [Favoriten und eigene Einträge](docs/issues/007-katalog-speichern.md) im lokalen SQLite-Katalog verwalten.
5. Im [Versuchsprotokoll](docs/research/opus.md) die Ergebnisse und Grenzen der Cubase-Tests nachlesen.
6. [Opus-Spuren zwischen Composer Atlas und Cubase austauschen](docs/issues/009-cubase-export.md).

## Setup erstellen

```powershell
.\build-setup.ps1 -Version 1.0.0
```

Voraussetzung sind die Release-Builds von `ComposerAtlas.Preview` und des Plugin-Atlas-Scanners. [Velopack](https://velopack.io) erzeugt
`dist/setup/ComposerAtlasApp-win-Setup.exe`. Das Setup enthält beide Programme und braucht kein installiertes Plugin Atlas. Es installiert ohne Administratorrechte nach `%LocalAppData%\ComposerAtlasApp`. Katalog und Einstellungen unter `%LocalAppData%\ComposerAtlas` bleiben bei der Deinstallation erhalten.
Die installierte App sucht beim Start nach einem neueren GitHub-Release und lädt es im Hintergrund. Eine Leiste bietet den Neustart an, sonst wird die neue Version beim nächsten Start installiert.
Das Setup ist nicht signiert, SmartScreen kann deshalb beim Start warnen.

### Release auf GitHub

Ein Versions-Tag startet den Workflow [release.yml](.github/workflows/release.yml). Er baut, testet und veröffentlicht
ein Release mit Setup und portabler ZIP-Datei. Der manuelle Start unter **Actions** legt nur ein Test-Setup als Artefakt ab.
Den Plugin-Atlas-Scanner baut er aus dem aktuellen Stand von `main` im Repository [PluginAtlas](https://github.com/dreammaster38/PluginAtlas).

```powershell
git tag v1.0.1
git push origin v1.0.1
```

## Projektunterlagen

| Dokument | Inhalt |
| --- | --- |
| [Produktanforderungen](PRD.md) | Bedienung, Funktionsumfang und Konfliktregeln |
| [Glossar](GLOSSARY.md) | Gemeinsame Begriffe |
| [Architektur](ARCHITECTURE.md) | Zuständigkeiten, Datenfluss und Entscheidungen |
| [Roadmap](ROADMAP.md) | Phasen und prüfbare Ergebnisse |
| [Arbeitspakete](docs/issues/README.md) | Reihenfolge, Abhängigkeiten und Abnahme |
| [Entwicklungsrichtlinien](AGENTS.md) | Vorgehen für Änderungen im Projekt |
