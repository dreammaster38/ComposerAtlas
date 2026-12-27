# 010 – Templates für Cubase Artist und Elements als DAWproject exportieren

**Stand** Umgesetzt, Abnahme offen. Import und Wiedergabe sind in Cubase Artist 15 und Elements 15 mit einer Testdatei geprüft. Auch eine von der App erzeugte Datei ist dort importiert und hörbar.

Beim ersten Start fragt Composer Atlas nach der Cubase-Edition: Pro, Artist oder Elements. Danach steht sie oben im Fenster und lässt sich dort oder in der Schnellauswahl ändern. **Cubase-Export…** und **Export prüfen…** verwenden sie ohne weitere Auswahl.

Der Editor richtet sich nach der Edition:

- Die Statuszeile zeigt die Auslastung der Grenzen, etwa `Cubase Elements: Spuren 12/24 · Gruppen 3/16 · Hallkanäle 1/8`. Gezählt wird, was der Export enthält.
- Würde eine Änderung eine Grenze überschreiten, erscheint ein Hinweisdialog und das Template bleibt unverändert. Das gilt für jeden Weg: Hinzufügen, Import, Module, Routing, Aktivieren zurückgestellter Spuren und Varianten. Die Schnellauswahl zeigt den Hinweis in ihrem Fenster, bei zu vielen Spuren noch vor dem Laden der Instrumente.
- **Insert-Effekte…** lässt höchstens so viele Effekte hinzufügen, wie die Edition lädt. In Elements sind das 8, auf Hallkanälen 7.
- **Hallkanäle bearbeiten…** blendet in Artist und Elements das REVerence-Programm aus und lässt in Elements höchstens 8 Kanäle hinzufügen.
- Expression Maps lassen sich nur mit Cubase Pro zuweisen. Bei Spuren ab MIDI-Kanal 2 steht in Artist und Elements, dass der Kanal im Export fehlt.

Ein Wechsel der Edition ändert das Template nicht. Ein Template, das danach über den Grenzen liegt, lässt sich weiter bearbeiten und verkleinern. Exportieren lässt es sich erst, wenn es die Grenzen einhält. Vor dem Export fragt die App nicht mehr nach, wenn nur RoomWorks SE eingesetzt wird oder Expression Maps entfallen.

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

Cubase Elements unterstützt laut [Steinberg](https://www.steinberg.net/cubase/compare-editions/) 24 Instrumentenspuren, 16 Gruppenkanäle, 8 Effektkanäle und 8 Inserts je Kanal, der Hall-Effekt zählt dabei mit. Für Cubase Artist gilt die Grenze von 32 Gruppen. Darüber hinaus nimmt die App nichts an und schreibt keine Datei. Das hat folgenden Grund: Cubase importiert der Reihe nach bis zur Grenze, lässt den Rest weg und meldet das beim Import. Elements zeigte im [Grenztest](../research/dawproject.md#grenztest) über 40 Meldungen. Spuren, deren Gruppe fehlt, gehen auf Stereo Out.

Steinbergs Editionsvergleich für Cubase 16 führt DAWproject nicht für Elements auf. Cubase Elements 15.0.40 importiert die Dateien trotzdem.

Bei Spuren aus einem importierten Spurarchiv überträgt DAWproject den Klang und die Inserts. Weitere Kanaleinstellungen dieser Spuren wie Pegel und Panorama stehen danach auf Standard.

## Abnahme

| Kriterium | Stand |
| --- | --- |
| Projekt und Metadaten entsprechen dem DAWproject-Schema | Automatisiert geprüft |
| Ordner, Gruppen, Hallkanäle, Sends, Inserts und Plug-in-Zustände stehen richtig in der Datei | Automatisiert geprüft |
| Der Export für Cubase Pro behält REVerence | Automatisiert geprüft |
| Die Exportprüfung nennt entfallende Eigenschaften | Automatisiert geprüft, Texte am 27.12.2026 in beiden Sprachen in der App gesehen |
| Artist und Elements haben getrennte Grenzen. Editor und Exportprüfung zählen dieselben Kanäle | Automatisiert geprüft |
| Editionsabfrage beim ersten Start, Auswahl oben im Fenster und Abgleich mit der Schnellauswahl | Am 27.12.2026 in der App geprüft, die Abfrage in beiden Sprachen. Abfrage und Auswahl auch nur mit der Tastatur bedient |
| Änderungen über den Grenzen werden abgelehnt, zu große Templates bleiben bearbeitbar | Automatisiert geprüft |
| Hinweisdialog beim Hinzufügen, Hinweis in der Schnellauswahl und gesperrter Export über der Spurgrenze | Am 27.12.2026 mit Cubase Elements in der App geprüft: Hinzufügen in beiden Sprachen, Schnellauswahl auf Deutsch, Export auf Englisch. Der Hinweisdialog lässt sich mit Escape schließen, danach steht der Fokus wieder auf der Schaltfläche |
| Hinweisdialog bei Modul, XML-Import, Aktivieren zurückgestellter Spuren und Wiederherstellen eines Variantenstands | Am 27.12.2026 mit v1.1.0 und Cubase Elements auf Englisch in der App geprüft. Das Template blieb jeweils bei 20 Spuren |
| Grenzanzeige, Hallkanäle und Expression Maps richten sich nach der Edition | Am 27.12.2026 in der App geprüft: Hinweis bei 25 von 24 Spuren, höchstens 8 Hallkanäle, Map-Zuordnung nur mit Cubase Pro |
| Hinzufügen von Insert-Effekten bis zur Grenze der Edition | Am 27.12.2026 mit v1.1.1 und Cubase Elements in der App geprüft: Nach acht Effekten auf einer Spur ist **Add** gesperrt. Hallkanäle und Artist nicht einzeln geprüft |
| Frühere Zielauswahl im Exportmenü und Schnellauswahl in Deutsch und Englisch | Am 27.12.2026 in der App geprüft. Beide Auswahlfelder nehmen den Tastaturfokus an, eine Bedienung nur mit der Tastatur steht aus |
| Opus und Retrologue nehmen die Presets einer von der App erzeugten Datei an | Am 27.12.2026 im VST3-Prozess geprüft |
| Speichern über **Cubase-Export…** mit Dateidialog | Am 27.12.2026 mit v1.1.0 und Cubase Elements geprüft. Die Datei enthält alle 20 Opus-Spuren mit je einem Plug-in-Zustand, ohne Gruppen und Hallkanäle. Eine zweite Datei aus v1.1.1 enthält fünf Spuren, einen Ordner, zwei Gruppen und zwei Hallkanäle mit RoomWorks SE |
| Von der App erzeugte Datei ohne MIDI-Parts in Cubase Pro importieren | Am 27.12.2026 geprüft. Alle Spuren sind genau einmal vorhanden: Ordner mit zwei Opus-Spuren, eine weitere Opus-Spur, Retrologue, zwei Hallkanäle und zwei Gruppen, mit den vorgegebenen Farben |
| Routing und Hall-Effekt dieser Datei in Cubase Pro | Am 27.12.2026 per Screenshot der MixConsole geprüft. Ausgänge, Sends mit −14 dB und RoomWorks SE auf beiden Hallkanälen stimmen |
| Klang dieser Datei in Cubase Pro | Offen. In der [Testdatei C](../research/dawproject.md#lauf-c) mit derselben Struktur sind beide Instrumente hörbar |
| Import und hörbare Wiedergabe der [Testdatei C](../research/dawproject.md#lauf-d) in Cubase Artist | Am 27.12.2026 mit Cubase Artist 15.0.40 geprüft |
| Import und hörbare Wiedergabe der [Testdatei C](../research/dawproject.md#lauf-e) in Cubase Elements | Am 27.12.2026 mit Cubase Elements 15.0.40 geprüft |
| Die Exportprüfung meldet überschrittene Grenzen von Cubase Elements | Automatisiert geprüft, Spurgrenze am 27.12.2026 in beiden Sprachen in der App gesehen |
| Verhalten von Cubase Artist und Elements bei überschrittenen Grenzen | Am 27.12.2026 im [Grenztest](../research/dawproject.md#grenztest) geprüft |
| Send zu einem weggelassenen Hallkanal | Offen |
| Von der App erzeugte Datei mit Ordner, Gruppen und Hallkanälen in Cubase Artist und Elements importieren | Am 27.12.2026 mit einer Datei aus v1.1.1 geprüft. Der Anwender bestätigte den Import. Je ein Screenshot aus beiden Editionen zeigt den Ordner mit vier Opus-Spuren, Retrologue, beide Gruppen und beide Hallkanäle. In Artist ist auch der Send mit −14 dB zu sehen. |
| Klang dieser Datei in Cubase Artist und Elements | Am 27.12.2026 geprüft. Der Anwender hat in beiden Editionen alle Instrumente gehört |
