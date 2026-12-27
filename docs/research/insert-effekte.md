# Versuchsprotokoll – Insert-Effekte im Cubase-Spurarchiv

**Stand** Machbarkeit am 27.12.2026 für zwei Effekte belegt. Cubase übernimmt fremde VST3-Effekte samt Einstellung aus einem erzeugten XML-Spurarchiv, ohne Vorlage aus Cubase. Seit demselben Tag exportiert Composer Atlas Insert-Effekte selbst, geprüft mit [zwei Archiven aus der App](#export-aus-composer-atlas).

## Frage und Umgebung

Übernimmt Cubase einen fremden VST3-Effekt als Insert aus einem Spurarchiv, wenn der Zustand vom eigenen Hilfsprozess stammt?

Verwendet wurden Cubase Pro 15, FabFilter Pro-Q 4 (4.1.3) und Native Instruments Raum (1.3.7).

## Vorgehen

1. Eine geänderte Kopie von `native/Preview.cpp` lud die Effekte, setzte auffällige Werte und speicherte den Zustand. Ein neuer Prozess las dieselben Werte zurück.
2. Der REVerence-Slot aus `CubaseRoutingReference.xml` diente als Muster. Klasse, Name, Busse, Zustand und `BypassTag` wurden ersetzt und der Slot in vorhandene Archive von Composer Atlas eingesetzt.
3. Alle Archive wurden nacheinander in dasselbe, anfangs leere Projekt importiert. Der nicht vorhandene MIDI-Port DONNER B1 blieb unzugeordnet.
4. Die Spur aus A2 und die Gruppe wurden aus Cubase zurückexportiert und mit den Testarchiven verglichen.

Archive und Skripte liegen lokal unter `phase-11/` und sind nicht im Repository.

## Ergebnisse

| Lauf | Archiv enthält | Import | Einstellung | Wirkung |
| --- | --- | --- | --- | --- |
| A | Pro-Q 4 am Spurkanal und am Instrumentenausgang | Insert vorhanden | Kerbe bei 1 kHz, Ausgang −14 dB im Plug-in-Fenster | Gleiche Note −30,9 dB, mit Bypass −11,7 dB |
| A2 | Pro-Q 4 nur am Spurkanal | Insert vorhanden | Nicht im Fenster geprüft | Nicht geprüft |
| A3 | Pro-Q 4 nur am Instrumentenausgang | Spur vorhanden, Insert-Slot leer | – | – |
| B | Raum auf der Gruppe CA Strings | Insert vorhanden | Mix 100,0 %, Decay 21 s im Plug-in-Fenster | Gruppe zeigt sechs Sekunden nach der Note deutlich Pegel, die Spur fast keinen |

Die Wirkung wurde an den Pegelanzeigen abgelesen. Eine Hörprüfung durch eine Person steht aus.

## Export aus Composer Atlas

Beide Archive entstanden in der App mit einer Opus-Spur (18V Marc Shrt RRx4), der Gruppe CA Strings und ihrem Hallkanal. Die Effekte standen im Standardzustand. Importiert wurde jeweils in ein leeres Projekt.

| Archiv | Kette der Spur | Gruppe | Hallkanal | Ergebnis in Cubase Pro 15 |
| --- | --- | --- | --- | --- |
| C | Pro-Q 4, Bus FORCE, Raum | Raum | REVerence, Pro-Q 4 | Reihenfolge stimmt. Cubase meldet Bus FORCE als nicht gefunden, der Slot zeigt den Namen mit Ausrufezeichen. Alle übrigen Effekte sind geladen. |
| D | Pro-Q 4, Crystalline, Raum | Raum | REVerence, Pro-Q 4 | Reihenfolge stimmt, keine Warnung zu Effekten. Beim Spielen Pegel auf Spur (−19,8 dB), Gruppe (−14,6 dB), Hallkanal (−34,9 dB) und Stereo Out. |

Bus FORCE liegt unter `E:\Program Files\Common Files\VST3`. Im VST3-Cache von Cubase fanden sich nur Einträge aus `C:\Program Files\Common Files\VST3`. Crystalline hat keinen Event-Eingang. Der Bypass-Schalter von Raum reagierte in Cubase, seine Wirkung auf das Signal wurde nicht gemessen.

Der Hilfsprozess las außerdem alle 61 VST3-Effekte dieses Rechners aus. Zwölf davon haben keinen Event-Eingang, nur Tonalic ARA meldet keinen Bypass-Parameter. In Cubase geprüft sind die oben genannten Effekte.

## Befunde zum Format

- `Plugin isA` ist auch bei fremden Effekten `VstCtrlInternalEffect`. Cubase behielt den Wert im Rückexport.
- Für den Insert einer Instrumentenspur zählt der `InsertFolder` in den `DeviceAttributes` des `Track Device`. Cubase schreibt den Effekt beim Export zusätzlich in den `Output Channel` des Instruments.
- `BypassTag` ist die Parameter-ID des Bypass plus 4201. Das passt zu beiden Effekten. Die Testarchive enthielten die ID ohne diesen Zuschlag und wurden trotzdem übernommen.
- Cubase schreibt `IDString` mit der Endung `-00`, die Testarchive hatten `-0`.
- Pro-Q 4 hat einen zweiten Audioeingang für den Sidechain. Cubase ergänzt dafür `Sidechain Bus Id 0`.
- Beide Effekte melden einen Event-Eingang mit einem Kanal. Der Hilfsprozess verlangt einen Event-Eingang inzwischen nur noch für die Hörvorschau.
- Raum änderte beim Rückexport einzelne Bytes im Zustand. Alle 19 Parameter blieben gleich.

## Offen

- Vergleich mit einem Insert, der von Hand in Cubase angelegt wurde. Der Rückexport beruht auf den importierten Testarchiven.
- Sidechain und Mono-Kanäle
- Hörprüfung durch eine Person

## Folgerung

Umgesetzt ist das vorhandene Verfahren: Zustand im Hilfsprozess auslesen, Slot aus der Referenz füllen und am Kanal der Spur oder Gruppe einsetzen. Der Export füllt bei Instrumentenspuren wie Cubase beide Stellen und schreibt den `BypassTag` mit Zuschlag.
