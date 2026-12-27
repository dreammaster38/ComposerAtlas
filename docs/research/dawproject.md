# Versuchsprotokoll für den DAWproject-Import

**Stand** 27.12.2026. Cubase Pro, Artist und Elements 15 übernehmen Ordner, Instrumentspuren, Noten, Farben, Pegel, Panorama, Gruppen, FX-Kanäle, Inserts, Send und Ausgangsrouting. Beide Instrumente sind hörbar. Opus lädt den vorgegebenen Patch. Die Post-Fader-Einstellung des Sends ist noch nicht geprüft.

Der [DAWproject-Export](../issues/010-dawproject-export.md) der App verwendet die hier ermittelte Struktur.

## Ziel

Spurarchive lassen sich nur in Cubase Pro importieren. Laut [Editionsvergleich für Cubase 16](https://www.steinberg.net/cubase/compare-editions/) unterstützt auch Cubase Artist DAWproject, Cubase Elements nicht. Cubase Elements 15 importiert die Datei dennoch ([Lauf E](#lauf-e)). Der Versuch klärt, welche Angaben aus einer selbst erzeugten Datei in Cubase ankommen.

## Testdatei

Der [Prototyp](../../tools/New-DawProjectTest.cs) erzeugt `dawproject-test-c.dawproject`:

```powershell
dotnet run tools/New-DawProjectTest.cs -- dawproject-test-c.dawproject
```

Die Dateien A und B stammen aus früheren Ständen des Prototyps. Alle drei liegen nicht im Repository, weil die Plug-in-Zustände lokale Benutzerpfade enthalten.

Er benötigt Opus mit Hollywood Strings Diamond, Retrologue, Pro-Q 4 und den gebauten VST3-Prozess unter `native/build`. Mit dem Pfad zu `Project.xsd` aus dem [DAWproject-Repository](https://github.com/bitwig/dawproject) als zweitem Argument prüft er die Struktur gegen das Schema.

## Prüfung vor dem Import

- Die Projektdatei ist nach `Project.xsd` gültig.
- Opus, Retrologue und Pro-Q 4 haben ihre eingebetteten Presets im eigenen VST3-Prozess angenommen. Opus meldete danach weiterhin `1st Violins Detache` als Patch.
- RoomWorks SE lässt sich außerhalb von Cubase nicht laden. Die Datei nennt nur die Kennung des Effekts und enthält keinen Zustand.

## Lauf A

Import von `dawproject-test.dawproject` am 27.12.2026, belegt durch einen Screenshot der Spurliste. Edition und Version sind darauf nicht zu sehen.

| Merkmal | Beobachtung | Befund |
| --- | --- | --- |
| Ordner | `CA Test Folder` enthält beide Instrumentspuren | Bestanden |
| Spurfarben | Alle wie vorgegeben | Bestanden |
| Pegel | Retrologue −3,00 dB, Gruppe −1,00 dB, übrige 0,00 dB | Bestanden |
| Noten | Vier Noten in Takt 1 für Opus, vier in Takt 3 für Retrologue | Bestanden |
| Gruppe | Gruppenkanal vorhanden, zusätzlich eine gleichnamige Audiospur | Abweichung |
| Master | Als zusätzliche Audiospur angelegt | Abweichung |
| Hallkanal | FX-Kanal `CA Test Hall` vorhanden | Kanal bestanden, Effekt offen |

Tempo, geladene Plug-ins, Send, Ausgangsrouting, Panorama und hörbare Wiedergabe zeigt der Screenshot nicht.

Um 17:46 Uhr entstand neben der Testdatei der Ordner `Preset` mit den drei eingebetteten Presets. Die Dateien tragen dieselben Namen wie im Archiv. Vermutlich hat Cubase sie beim Import entpackt.

Gruppe und Master waren als Spur mit `contentType="audio"` angegeben. Datei B prüft zwei andere Schreibweisen: `CA Group A` als Kanal ohne Spur, `CA Group B` als Spur ohne `contentType`. Der Master ist ein Kanal ohne Spur, wie in einem [Export aus Nuendo 14](https://forums.steinberg.net/t/dawproject-export-no-midi-track-export/1009070).

## Lauf B

Import von `dawproject-test-b.dawproject` in Cubase Pro am 27.12.2026, belegt durch einen Screenshot der Spurliste.

| Merkmal | Beobachtung | Befund |
| --- | --- | --- |
| `CA Group A`, Kanal ohne Spur | Gruppenkanal mit −1,00 dB, keine zusätzliche Audiospur | Bestanden |
| `CA Group B`, Spur ohne `contentType` | Fehlt in der Spurliste | Nicht bestanden |
| Master, Kanal ohne Spur | Keine zusätzliche Audiospur | Bestanden |
| Übrige Spuren | Ordner, Instrumente, FX-Kanal, Farben und Pegel wie in Lauf A, Parts mit vorgegebenem Namen | Bestanden |

Gruppen und Master müssen als `Channel` direkt unter `Structure` stehen. In Datei C gilt das auch für `CA Group B`.

## Lauf C

Import von `dawproject-test-c.dawproject` in Cubase Pro am 27.12.2026, belegt durch einen Screenshot der Spurliste. Alle vorgegebenen Spuren sind genau einmal vorhanden: der Ordner mit beiden Instrumentspuren, `CA Test Hall` als FX-Kanal sowie `CA Group A` mit −1,00 dB und `CA Group B` mit −2,00 dB als Gruppenkanäle. Farben, Pegel, Noten und Partnamen stimmen.

Der Anwender bestätigte, dass beide Instrumente bei der Wiedergabe zu hören sind. Ein Screenshot von Opus zeigt den geladenen Patch `1st Violins Detache` mit 260,8 MB RAM.

Ein Screenshot der MixConsole zeigt:

- `CA Opus Detache` mit Pro-Q 4, aktivem Send zu `CA Test Hall` mit −6,02 dB und Ausgang `CA Group A`
- `CA Retrologue` mit Panorama L50 und Ausgang `CA Group B`
- `CA Test Hall` mit RoomWorks SE, obwohl die Datei für den Effekt keinen Zustand enthält
- Beide Gruppen und der Hallkanal mit Ausgang `Stereo Out`
- Pegelausschlag auf allen fünf Kanälen, auch auf dem Hallkanal

Auf beiden Gruppen steht zusätzlich ein ausgeschalteter Send zu `CA Test Hall` mit 0,00 dB. Die Testdatei enthält ihn nicht. In der von der App erzeugten Datei mit zwei Hallkanälen hat jede Gruppe ebenfalls ausgeschaltete Sends zu beiden Hallkanälen, obwohl die Datei keine enthält. Vermutlich legt Cubase sie beim Import selbst an.

Die Transportleiste zeigt 96 BPM und 4/4. Die Post-Fader-Einstellung ist noch nicht geprüft.

## Lauf D

Import von `dawproject-test-c.dawproject` in Cubase Artist 15.0.40 am 27.12.2026. Ein Screenshot mit dem Fenstertitel „Cubase Artist Project“ zeigt Spurliste und MixConsole. Spuren, Farben, Noten, Tempo, Pegel, Panorama, Ausgänge, Pro-Q 4, RoomWorks SE und der Send mit −6,02 dB entsprechen den Vorgaben. Beide Gruppen haben wie in Cubase Pro einen ausgeschalteten Send zu `CA Test Hall`.

Der Anwender bestätigte, dass beide Instrumente bei der Wiedergabe zu hören sind. Er bestätigte auch, dass Opus den Patch `1st Violins Detache` lädt. Die Version stammt aus den Dateiangaben des laufenden Programms.

## Lauf E

Import von `dawproject-test-c.dawproject` in Cubase Elements 15.0.40 am 27.12.2026. Ein Screenshot mit dem Fenstertitel „Cubase Elements Project“ zeigt dasselbe Ergebnis wie in Lauf D. Der Anwender bestätigte, dass beide Instrumente zu hören sind. Ein Screenshot von Opus zeigt den geladenen Patch `1st Violins Detache` mit 260,8 MB RAM.

Steinbergs Editionsvergleich für Cubase 16 führt DAWproject nicht für Elements auf. Ob Elements 16 die Dateien importiert, ist offen.

## Grenztest

Import einer Datei oberhalb der Grenzen in Cubase Artist und Cubase Elements am 27.12.2026. Der Exporter der App schrieb sie aus einem eigens erzeugten Template mit 40 Retrologue-Spuren, einer Gruppe je Spur, 10 Hallkanälen und zehnmal Pro-Q 4 auf der ersten Spur. Die Ergebnisse stammen aus Screenshots von Cubase Artist und aus Angaben des Anwenders.

| Merkmal | In der Datei | Cubase Artist | Cubase Elements |
| --- | --- | --- | --- |
| Instrumentenspuren | 40 | 40 | die ersten 24 |
| Gruppen | 40 | die ersten 32 | die ersten 16 |
| Hallkanäle | 10 | 10 | die ersten 8 |
| Pro-Q 4 auf der ersten Spur | 10 | 10 | 8 |
| Ausgang einer Spur, deren Gruppe fehlt | Gruppe | Stereo Out | Stereo Out |
| Meldungen beim Import | | etwa 3 bis 4 | 42 oder 43 |

Cubase Artist meldet „Cannot add more tracks. The group track count is at the limit.“ Nach der Bestätigung läuft der Import zu Ende. Ausgänge, Send und Inserts der übernommenen Spuren stimmen. In Elements entspricht die Zahl der Meldungen etwa den 42 überzähligen Spuren, Gruppen und Hallkanälen. Der Anwender nannte die Zahl ohne Edition, die Zuordnung zu Elements folgt aus dieser Rechnung.

Nicht geprüft ist, was mit einem Send geschieht, dessen Hallkanal fehlt, und ob Elements weggelassene Inserts meldet.

## Ablauf in Cubase für Datei C

1. **Datei → Import → DAWproject** wählen und die Datei in ein neues, leeres Projekt importieren.
2. Meldungen von Cubase notieren.
3. Spuren und Mixer mit der Tabelle vergleichen.
4. Das Projekt ab Takt 1 abspielen. Takt 1 enthält Noten für Opus, Takt 3 für Retrologue.

| Merkmal | Soll | Cubase Pro | Cubase Artist | Cubase Elements |
| --- | --- | --- | --- | --- |
| Tempo | 96 BPM | bestanden | bestanden | bestanden |
| Ordner | `CA Test Folder` mit beiden Instrumentspuren | bestanden | bestanden | bestanden |
| Spurfarben | Ordner blau, Opus rot, Retrologue grün, Gruppe A gelb, Gruppe B orange, Hall violett | bestanden | bestanden | bestanden |
| Opus | `1st Violins Detache` ohne Nachladen | Patch bestätigt | Patch bestätigt | Patch bestätigt |
| Opus hörbar | Vier Noten in Takt 1 | bestanden | bestanden | bestanden |
| Retrologue hörbar | Vier Noten in Takt 3 | bestanden | bestanden | bestanden |
| Insert | Pro-Q 4 auf `CA Opus Detache` | bestanden | bestanden | bestanden |
| Send | `CA Opus Detache` nach `CA Test Hall`, etwa −6 dB, Post-Fader | Ziel und Pegel bestanden, Post-Fader offen | Ziel und Pegel bestanden, Post-Fader offen | Ziel und Pegel bestanden, Post-Fader offen |
| Gruppe A | Gruppenkanal `CA Group A` mit −1 dB, Eingang von Opus, keine gleichnamige Audiospur | bestanden | bestanden | bestanden |
| Gruppe B | Gruppenkanal `CA Group B` mit −2 dB, Eingang von Retrologue, keine gleichnamige Audiospur | bestanden | bestanden | bestanden |
| Master | Keine zusätzliche Audiospur | bestanden | bestanden | bestanden |
| Hallkanal | FX-Kanal `CA Test Hall` mit RoomWorks SE | bestanden | bestanden | bestanden |
| Pegel und Panorama | `CA Retrologue` etwa −3 dB, halb links | bestanden | bestanden | bestanden |

Import, geladener Patch und hörbare Wiedergabe getrennt eintragen. Expression Maps sind im Schema nicht vorgesehen und nicht Teil des Versuchs.
