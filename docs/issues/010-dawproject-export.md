# 010 – Templates für Cubase Artist und Elements als DAWproject exportieren

**Stand** Umgesetzt, Abnahme offen. Import und Wiedergabe sind in Cubase Artist 15 und Elements 15 mit einer Testdatei geprüft. Der Import einer von der App erzeugten Datei steht dort noch aus.

**Cubase-Export…** bietet zwei Ziele an: **Cubase Pro (Spurarchiv)** und **Cubase Artist / Elements (DAWproject)**. Die Schnellauswahl hat dieselbe Auswahl neben dem Routing. Composer Atlas merkt sich das zuletzt gewählte Ziel. **Export prüfen…** verwendet es ebenfalls und nennt es oben im Dialog.

In Cubase **Datei → Importieren → DAWproject** wählen und die Datei öffnen.

Ist schon ein Projekt offen, fragt Cubase nach dem Ziel: **Yes** legt ein neues Projekt an, **No** importiert in das geöffnete ([Steinberg-Hilfe](https://www.steinberg.help/r/cubase-pro/15.0/en/cubase_nuendo/topics/exchanging_files_with_other_applications/exchanging_files_with_other_applications_importing_dawproject_files_t.html)).

Nach dem Import waren im Test mit Cubase Pro Fensterbereiche ausgeblendet. Der Export schreibt keine Angaben zur Fensteransicht. Zwei Abhilfen sind noch zu prüfen: der Import in ein geöffnetes Projekt und ein globaler [Workspace](https://www.steinberg.help/r/cubase-pro/15.0/en/cubase_nuendo/topics/customizing/customizing_workspaces_creating_t.html) mit der gewünschten Ansicht.

## Umfang

| Eigenschaft | Cubase Pro (Spurarchiv) | Cubase Artist / Elements (DAWproject) |
| --- | --- | --- |
| Instrumente mit Klang, Ordner, Gruppen, Sends, Inserts | Ja | Ja |
| Spurfarben | Nächstliegende Palettenfarbe | Genauer Farbwert |
| Hallkanäle | REVerence mit gewähltem Programm | RoomWorks SE mit Standardeinstellung |
| Expression Maps | Ja | Entfallen, mit Hinweis |
| MIDI-Kanal | Ja | Entfällt, mit Hinweis ab Kanal 2 |
| Nicht ladbare Instrumente | Setup-Paket | Spur wird ausgelassen, mit Meldung |

Cubase Elements unterstützt laut [Steinberg](https://www.steinberg.net/cubase/compare-editions/) 24 Instrumentenspuren, 16 Gruppenkanäle, 8 Effektkanäle und 8 Inserts je Kanal, der Hall-Effekt zählt dabei mit. Darüber erscheint ein Hinweis, der den Export nicht sperrt. Bei Gruppen nennt er auch die Grenze von 32 in Cubase Artist. Cubase importiert der Reihe nach bis zur Grenze, lässt den Rest weg und meldet das beim Import. Elements zeigte im [Grenztest](../research/dawproject.md#grenztest) über 40 Meldungen. Spuren, deren Gruppe fehlt, gehen auf Stereo Out.

Steinbergs Editionsvergleich für Cubase 16 führt DAWproject nicht für Elements auf. Cubase Elements 15.0.40 importiert die Dateien trotzdem.

Bei Spuren aus einem importierten Spurarchiv überträgt DAWproject den Klang und die Inserts. Weitere Kanaleinstellungen dieser Spuren wie Pegel und Panorama stehen danach auf Standard.

## Abnahme

| Kriterium | Stand |
| --- | --- |
| Projekt und Metadaten entsprechen dem DAWproject-Schema | Automatisiert geprüft |
| Ordner, Gruppen, Hallkanäle, Sends, Inserts und Plug-in-Zustände stehen richtig in der Datei | Automatisiert geprüft |
| Der Export für Cubase Pro behält REVerence | Automatisiert geprüft |
| Die Exportprüfung nennt entfallende Eigenschaften | Automatisiert geprüft, Texte am 27.12.2026 in beiden Sprachen in der App gesehen |
| Zielauswahl und Schnellauswahl in Deutsch und Englisch | Am 27.12.2026 in der App geprüft. Beide Auswahlfelder nehmen den Tastaturfokus an, eine Bedienung nur mit der Tastatur steht aus |
| Opus und Retrologue nehmen die Presets einer von der App erzeugten Datei an | Am 27.12.2026 im VST3-Prozess geprüft |
| Speichern über **Cubase-Export…** mit Dateidialog | Offen |
| Von der App erzeugte Datei ohne MIDI-Parts in Cubase Pro importieren | Am 27.12.2026 geprüft. Alle Spuren sind genau einmal vorhanden: Ordner mit zwei Opus-Spuren, eine weitere Opus-Spur, Retrologue, zwei Hallkanäle und zwei Gruppen, mit den vorgegebenen Farben |
| Routing und Hall-Effekt dieser Datei in Cubase Pro | Am 27.12.2026 per Screenshot der MixConsole geprüft. Ausgänge, Sends mit −14 dB und RoomWorks SE auf beiden Hallkanälen stimmen |
| Klang dieser Datei in Cubase Pro | Offen. In der [Testdatei C](../research/dawproject.md#lauf-c) mit derselben Struktur sind beide Instrumente hörbar |
| Import und hörbare Wiedergabe der [Testdatei C](../research/dawproject.md#lauf-d) in Cubase Artist | Am 27.12.2026 mit Cubase Artist 15.0.40 geprüft |
| Import und hörbare Wiedergabe der [Testdatei C](../research/dawproject.md#lauf-e) in Cubase Elements | Am 27.12.2026 mit Cubase Elements 15.0.40 geprüft |
| Die Exportprüfung meldet überschrittene Grenzen von Cubase Elements | Automatisiert geprüft, Spurgrenze am 27.12.2026 in beiden Sprachen in der App gesehen |
| Verhalten von Cubase Artist und Elements bei überschrittenen Grenzen | Am 27.12.2026 im [Grenztest](../research/dawproject.md#grenztest) geprüft |
| Send zu einem weggelassenen Hallkanal | Offen |
| Von der App erzeugte Datei in Cubase Artist und Elements importieren und anspielen | Offen |
