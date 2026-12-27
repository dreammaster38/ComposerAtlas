# Erster Praxistest mit EastWest Opus

**Stand** Durchgeführt am 22.12.2026. Test A und beide Läufe von Test B sind bestanden. Die Ergebnisse stehen im [Versuchsprotokoll](research/opus.md). Der Ablauf gilt weiter für neue Opus-Tests.

## Test A – Referenzspur wiederherstellen

Eine Violinenstimme einmal in Cubase mit Opus einrichten, als Spurarchiv exportieren und im Generator dem gewählten Patch zuordnen. Beim gemeinsamen Prüfablauf diese gespeicherte Konfiguration verwenden.

## Test B – Patch frei auswählen

Einen anderen Violinen-Patch direkt aus dem eingelesenen Bestand an nativen `.oib`-Dateien auswählen. Für diesen Patch darf keine vorbereitete Referenzspur vorliegen. Prüfen, ob der Generator die nötige Opus-Konfiguration erzeugen kann.

## Gemeinsamer Prüfablauf pro Test

1. EastWest Opus als installiertes Instrument erkennen.
2. Hollywood Strings Diamond einlesen und die Instrumente im Browser anzeigen.
3. Einen konkreten Patch der ersten Violinen auswählen und seinen Namen für den Vergleich festhalten.
4. Eine aktivierte Instrumentenspur mit eigener Opus-Instanz konfigurieren.
5. Ein XML-Spurarchiv erzeugen und in ein leeres Cubase-Projekt importieren.
6. Spur, geladene Instanz und angezeigten Patch mit der Auswahl vergleichen.
7. Mit MIDI-Noten im Spielbereich des Patches die Tonausgabe prüfen.

## Auswertung

Für A und B getrennt den gewählten und den tatsächlich geladenen Patch, die Tonausgabe und erforderliche manuelle Eingriffe protokollieren. Ein erfolgreicher Test A lässt die Machbarkeit von B offen.

Nach dem Import spielt die erzeugte Spur den gewählten Violinen-Patch ohne manuelles Nachladen. Eine leere Opus-Instanz, ein anderer Patch oder eine stumme Spur sind als Teilergebnisse mit der jeweiligen Abweichung zu dokumentieren.

Steinberg beschreibt den [Spurexport](https://www.steinberg.help/r/cubase-pro/15.0/en/cubase_nuendo/topics/track_handling/track_handling_exporting_tracks_as_track_archive_c.html) und den [Import von Spurarchiven](https://www.steinberg.help/r/cubase-pro/15.0/en/cubase_nuendo/topics/track_handling/track_handling_importing_tracks_from_track_archive_t.html).
