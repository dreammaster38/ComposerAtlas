# 009 – Opus-Spuren aus WinUI als Cubase-Spurarchiv exportieren

**Stand** Umgesetzt, Abnahme offen. Die [Abnahmekriterien](#abnahme) nennen die fehlenden Prüfungen.

Im Template-Editor gibt **Cubase-Export…** alle Spuren des geöffneten Templates in einem XML-Spurarchiv aus. Gib im Dialog einen Dateinamen mit der Endung `.xml` an. Exportiert werden Opus-Patches aus den installierten EastWest-Bibliotheken, Nucleus-Patches, Retrologue und weitere VST3-Instrumente. Der Adapter übernimmt Spurnamen, MIDI-Kanäle und den Klang. Bei Opus stammt dieser aus der installierten `.oib`-Datei. Ältere `.ewi`-Patches lädt Composer Atlas vorher in Opus. Spuren ohne eingestellte Gruppe gehen auf Stereo Out.

Der Editor bietet neben dem Hex-Feld **Palette** an. Eine Wahl in der Palette oder ein getippter Farbwert stellt die Farbeinstellung von **Geerbt** auf **Individuell** und wird durch **Änderungen übernehmen** zur Spurfarbe und lässt sich rückgängig machen. Eine gesperrte Farbe kann erst nach dem Entsperren geändert werden. Beim Export ordnet Composer Atlas individuelle und gesperrte Farben der nächstliegenden Farbe aus der lokal gespeicherten Cubase-Palette zu. Ist diese Palette nicht verfügbar, verwendet der Editor die Cubase-Standardpalette. Ein Zielprojekt mit eigener Palette kann dieselbe Farbnummer anders anzeigen. Der genaue RGB-Wert, die Farbsperre und eigene Sends bleiben in der `.ctemplate`-Datei.

## Import in Cubase

1. In einem leeren Testprojekt **File → Import → Track Archive…** wählen und die XML-Datei öffnen.
2. Die Spuren auswählen, **New Track** und **Channel and Inspector Settings** beibehalten und **OK** wählen. Falls **DONNER B1** gemeldet wird, den MIDI-Port wie beim Kontrollversuch auf **Unmapped** lassen.
3. Opus auf jeder Spur öffnen und prüfen, ob der gewählte Patch nach seiner Ladezeit bereits verfügbar ist. C4 auf der Opus-Klaviatur spielen und bei einem abweichenden MIDI-Kanal zusätzlich den Kanal im Cubase-Inspector prüfen.

Der [Importablauf von Steinberg](https://www.steinberg.help/r/cubase-pro/15.0/en/cubase_nuendo/topics/track_handling/track_handling_importing_tracks_from_track_archive_t.html) gilt für den manuellen Import.

Spuren, die nur ein Plug-in, einen Kontakt-Patch, ein Spitfire-Preset, einen EastWest-Patch im Format `.ewi` oder Retrologue nennen, lädt Composer Atlas beim Export und bei **Export prüfen…** selbst. Eine zugeordnete Cubase-Spur hat Vorrang, danach folgt der gespeicherte Zustand aus dem Katalog, sonst wird das Instrument im Hintergrund ausgelesen. Alle Spuren stehen dann in einer XML-Datei und müssen in Cubase nicht von Hand angelegt werden. Name, Farbe und MIDI-Kanal bleiben erhalten. Kontakt-Spuren erhalten den Kanal des geladenen Patches. Das geöffnete Template ändert sich dabei nicht. **Abbrechen** beendet das Laden ohne Export.

Lässt sich ein Instrument nicht laden, nennt die Exportprüfung die Spur. Nur für solche Spuren entsteht ein Setup-Paket mit `Tracks.xml` für die übrigen Spuren und den Schritten in `Cubase-Setup.txt`. Retrologue-Presets liegen dann unter `Presets/`. Templates ohne Opus-Spuren lassen sich ohne installierte Opus-Bibliothek exportieren.

## Herstellerübergreifende Instrumentenarchive

Für vorbereitete VST3-Instrumente gibt es einen direkten XML-Weg. Lege die Instrumente mit ihren Presets in Cubase an, verwende jeweils eine eigene Instrumentenspur ohne MIDI-Parts und exportiere die ausgewählten Spuren als **Track Archive**. Verwende Stereo Out als Ausgang. Über **XML importieren…** lassen sich solche Spuren mit frei gewählten Opus-Patches kombinieren. Der VST3-Zustand bleibt im `.ctemplate` und wird beim Export in das gemeinsame XML übernommen. Cubase braucht dafür die jeweiligen Plug-ins, Bibliotheken und Berechtigungen.

Für native Instrumente wird der Ausgang auf Stereo Out oder die eingestellte Gruppe gesetzt. Sends und Abhängigkeiten aus dem Quellprojekt werden nicht übernommen. Die manuelle Anleitung gilt weiterhin für Retrologue-Einträge aus dem Katalog ohne natives Spurarchiv. Einige Plug-ins oder abhängige Spuren können einen eigenen Machbarkeitstest erfordern. Der getestete XML-Rundlauf verwendet einen synthetischen Fremdhersteller-Eintrag, dessen VST3-Zustand erhalten bleibt.

## Direktes XML aus der Schnellauswahl

Die [Schnellauswahl](008-template-editor.md#schnellauswahl) braucht für VST3-Instrumente keine vorbereitete Cubase-Spur. Composer Atlas liest den Standardzustand aus dem installierten Plug-in. Gruppen je Instrumentenfamilie und ihre Hallkanäle sind in der Vorgabe schon enthalten.

Am 26.12.2026 geprüft mit Cubase Pro 15 in einem leeren Projekt:

| Prüfung | Ergebnis |
| --- | --- |
| Auslesen der 67 gemeldeten Plug-ins | 66 erfolgreich. Analog Lab V bricht beim Initialisieren ab und wird im Dialog als ausgelassen gemeldet. |
| Import | BBC Symphony Orchestra, BEATMAKER und zwei Opus-Patches; danach Backbone, Captain Chords Epic, Groove Agent, Groove Agent SE, HALion 7, HALion Sonic, Padshop, Retrologue und The Grand 3 als eigene Spuren angelegt. |
| Plug-in-Fenster geöffnet | BBC Symphony Orchestra, BEATMAKER, HALion 7, Groove Agent SE, Captain Chords Epic, Retrologue und Opus mit 18V Marc Sus MAX. |
| Pegel über die Plug-in-Klaviatur | BBC Symphony Orchestra und Retrologue. |

Das Archiv des ersten Imports war eine von Hand korrigierte Fassung der App-Ausgabe, die beiden folgenden stammten unverändert aus der App. Cubase lehnte die erste Fassung mit „The track archive cannot be imported!“ ab. Sie enthielt eine leere Quick-Control-Liste und selbstschließende `<item />`-Elemente. Welche der beiden Abweichungen den Fehler auslöst, wurde nicht getrennt geprüft. Der Adapter schreibt beides jetzt wie Cubase: acht unbelegte Quick Controls und `<item></item>`. Ein automatisierter Test sichert das ab.

### Ordnerspuren

Gruppen aus der Schnellauswahl stehen im XML als `MFolderTrack`. Aufbau und Verweise folgen einem Archiv, das Cubase Pro 15 aus einem Ordner mit zwei Spuren exportiert hat. Der Rückimport übernimmt den Namen des direkt umgebenden Ordners. Verschachtelte Ordner bleiben dabei nicht erhalten.

Am 26.12.2026 importierte Cubase Pro 15 ein von der App erzeugtes Archiv mit den Ordnern Audiomodern (zwei Spuren) und Playable Runs aus Hollywood Strings Diamond (sechs Spuren) sowie einer Opus-Spur ohne Ordner. Die Zuordnung stimmte. Klang wurde dabei nicht geprüft.

Ein zweites Archiv enthielt die Nucleus-Gruppe `01 Multi Patches/06 Choir`. Cubase legte den Ordner mit fünf Kontakt-Spuren an. Kontakt öffnete leer. Nach dem Laden von **Nucleus - 01 5 Sopranos** erzeugte eine Taste der Kontakt-Klaviatur Pegel auf der ersten Spur.

Der Ordner erhält die häufigste Farbe seiner Spuren. Cubase speichert sie am Ordner nur als Farbfeld `Farb`, abgelesen an einem Archiv mit eingefärbtem Ordner aus Cubase Pro 15. Haben alle Spuren die Einstellung **Geerbt**, bleibt der Ordner ohne Farbe.

Am 26.12.2026 zeigte Cubase Pro 15 nach dem Import eines Template-Exports die Hörner-Gruppe rot, den Harfen-Ordner mit seinen drei Spuren grün, `6 French Horns - Perf` blau und eine Opus-Spur im getippten Farbwert `#E53636` rot. Das direkte XML derselben Auswahl enthielt dieselben Farbnummern und wurde nicht eigens importiert.

Über **Instrumentenspur hinzufügen** erhielten zwei Patches aus `18 Violins/01 Long` dieselbe Farbe, ein Patch aus `Celli Divisi/02 Short` eine andere. Zwei einzeln hinzugefügte UJAM-Plug-ins teilten sich eine Farbe. Kann ein Instrument nicht geladen werden, nennt `Cubase-Setup.txt` die Spurfarbe.

Dasselbe Template wurde um zwei Nucleus-Patches und Retrologue aus der Patch-Bibliothek ergänzt und als eine XML-Datei exportiert. Cubase Pro 15 legte am 26.12.2026 alle neun Spuren mit Instrument und Farbe an. BEATMAKER, BEAUTYFLUTE Pro, beide Nucleus-Patches und Retrologue gaben Pegel. Backbone öffnete mit seinem leeren Programm **Init** und blieb deshalb stumm. Die drei Opus-Spuren wurden in diesem Durchlauf nicht angespielt. **Abbrechen** während des Ladens kehrte ohne Speicherdialog zum Editor zurück.

### Nucleus-Patches automatisch laden

Der Hilfsprozess öffnet Kontakt in einem Fenster außerhalb des Bildschirms und übergibt die `.nki`-Datei an dessen Drag-and-drop-Ziel. Danach liest er den Zustand aus. Das setzt eine Kontakt-Version voraus, die `.nki`-Dateien per Drag and drop annimmt. Geprüft am 26.12.2026 mit Kontakt 8.15.2:

| Prüfung | Ergebnis |
| --- | --- |
| Export der Gruppe `01 Multi Patches/06 Choir` aus der App | Fünf unterschiedliche geladene Zustände, unter 50 Sekunden. Die Wiederholung aus dem Katalog dauerte unter 3 Sekunden. |
| Import in Cubase Pro 15 | Ordner mit fünf Spuren. Tenors und Basses öffneten mit dem richtigen Patch. Tenors erzeugte Pegel. |
| Neun weitere Patches aus anderen Bereichen im Hilfsprozess | Alle geladen. `00 Nucleus Designer` brauchte 66 Sekunden. |

Danach wurden am selben Tag alle 219 Nucleus-Patches in den Katalog geladen, in 26 Minuten und ohne Fehler. Alle Zustände sind verschieden und 0,995- bis 1,023-mal so groß wie ihre `.nki`-Datei. Der Katalog belegt 493 MB.

Ein Hilfsprozess blieb nach einem abgebrochenen Testskript beim Beenden hängen und ließ sich auch mit `taskkill /F` nicht entfernen. Die Ursache ist offen.

Ein gemischter Export aus dem Katalog wurde danach in ein leeres Projekt in Cubase Pro 15 importiert: `Solo Violin - Legato`, `Timpani - Hit`, `Harp - Flageolet` und `Drones`. Alle vier Spuren öffneten mit dem richtigen Patch und erzeugten beim Anspielen Pegel. Cubase meldete beim Import den fehlenden MIDI-Port `DONNER B1`. Der Name steht nicht in der XML.

Am 26.12.2026 wurde auch der Weg über **Zum Template hinzufügen** geprüft. Drei einzeln markierte Hörner (`Legato`, `Sustained`, `Perf`) kamen ins Template. Es wurde gespeichert, geschlossen und wieder geöffnet. Danach kam die ganze Gruppe `02 Single Patches/07 Harp` mit drei Patches dazu. **Export prüfen…** meldete vor dem Hinzufügen der Harfen 3 von 3 Spuren bereit. Das Archiv enthielt sechs unterschiedliche Zustände und eine Ordnerspur. Cubase Pro 15 importierte es in ein geleertes Projekt mit den Harfen im Ordner und den Hörnern ohne Ordner. Alle sechs Spuren öffneten mit dem richtigen Patch und erzeugten beim Anspielen Pegel.

Offen ist der Import der übrigen Patches in Cubase.

Zuvor hing Kontakt 8 beim Laden, im Hilfsprozess wie in Cubase. Der Hilfsprozess hatte sich nach dem Auslesen hart beendet. Dabei blieb eine Sperre unter `C:\ProgramData\boost_interprocess` zurück, die der laufende `NTKDaemonService` offen hielt. Erst ein Windows-Neustart gab sie frei. Der Hilfsprozess entlädt Plug-ins jetzt normal und bricht erst nach 5 Sekunden ab. Danach ließ sich Kontakt viermal nacheinander auslesen, auch nach Massive X und Massive XL.

Offen sind die übrigen Plug-ins in Cubase, Retrologue-Presets als `.vstpreset`, ein Lauf ohne Plugin-Atlas-Bericht und die Sichtprüfung der englischen Oberfläche.

## Gruppen, Hallkanäle und Expression Maps

- **Routing → Auswahl routen…** leitet die markierten Spuren automatisch an die Gruppe ihrer Instrumentenfamilie: CA Strings, CA Woodwinds, CA Brass, CA Percussion, CA Choir, CA Keys, CA Guitars oder CA Synths. Alternativ gilt eine gewählte oder selbst eingetippte Gruppe für die ganze Auswahl. Dazu kommt ein Hall je Gruppe, ein vorhandener Hallkanal oder kein Hall. Individuelle und gesperrte Werte bleiben erhalten.
- **Routing → Spurrouting bearbeiten…** ändert Gruppe, Hallkanal, Pegel und Einstellungszustand einer Spur.
- **Routing → Hallkanäle bearbeiten…** legt Hallkanäle an, benennt sie um und wählt eines von 25 REVerence-Werksprogrammen. Kanäle, an die eine Spur oder ein gespeicherter Stand sendet, lassen sich nicht entfernen.

Die Familie ergibt sich aus Wörtern im Spurnamen, danach im Patchpfad, Ordner, Plug-in- und Bibliotheksnamen (deutsch und englisch). Bässe zählen als Streicher, außer Patchpfad oder Ordner nennen eine andere Familie, etwa einen Chor. Nicht erkannte Spuren bleiben unverändert und werden in der Statuszeile genannt.

Der Editor speichert zugeordnete `.expressionmap`-Dateien im Template und zeigt, welche der eingetragenen Artikulationen in der Map fehlen.

**Cubase-Export…** schreibt Routing, Sends, Hall und Maps direkt in die XML-Datei. Nach dem Import mit **Channel and Inspector Settings** ist nichts von Hand einzustellen:

- Jede benutzte Gruppe und jeder benutzte Hallkanal steht einmal in der Datei. Ausgänge und Sends der Spuren sind mit dem eingestellten Pegel verbunden.
- Jeder Hallkanal enthält den Cubase-Effekt REVerence mit dem gewählten Programm bei 100 % Hallanteil. Voreingestellt ist „Bright Viennese Hall“ (2,5 s). Dafür müssen die mit Cubase Pro gelieferten REVerence-Inhalte installiert sein.
- Zugeordnete Expression Maps sind an ihren Spuren ausgewählt. Fehlende Artikulationen nennt **Export prüfen…**.

Ein ZIP-Paket entsteht nur noch, wenn sich ein Instrument nicht laden lässt oder eine Spur an ein Ziel sendet, das nicht in der Liste der Hallkanäle steht. Jede Spur hat höchstens einen Send.

Jeder Import legt die Gruppen und Hallkanäle neu an, auch wenn sie im Projekt schon vorhanden sind. Ob sich im Importdialog unter **Destination Track** stattdessen der vorhandene Kanal nutzen lässt, ist noch nicht getestet.

### Aufbau im Spurarchiv

- **Send:** `On` = 1 und `Volume` im Send-Slot, sowohl am Kanal als auch am Ausgang des Instruments. `AnchorValue` ist der Pegel in dB, `Value` die Reglerstellung. Für den Faktor g gilt `18688 · √(2g)` bis 0,5 und darüber `11520 + 14336 · g`. Die Formel trifft zehn von Cubase exportierte Pegel zwischen −60 und 0 dB (`phase-10/cubase-hall-probe.xml`).
- **Expression Map:** Der Inhalt der `.expressionmap` steht als Objekt `PInstrumentMap` am Track Device, dazu `IMapState` = 1 und `IMapName`. Jede Spur enthält ihre Map vollständig. Slots verweisen über `<item value="ID">` auf ihre Artikulationen. Der Export passt diese Verweise an, wenn er neue IDs vergibt. Cubase schreibt Umlaute und Akzente in manchen Feldern als HTML-Namen wie `&Atilde;`. Der Editor liest auch solche Dateien.
- **Kanäle:** Alle Gruppen und Hallkanäle sind Kopien der beiden Referenzkanäle mit eigenem Namen und eigenen IDs. Jeder Kanal erhält zwei `Bus UID` ab 100.001, die höhere ist sein Eingang. Darauf verweisen `OutputBusValue` und das Send-Ziel.
- **Hall:** Das Plug-in steht im ersten Insert-Slot des Effektkanals. Der Verweis `Quick Control` entfällt, weil sein Ziel außerhalb der Spur liegt.
- **REVerence-Programm:** Die Werksprogramme unterscheiden sich nur in Impuls, Name und Raumfoto. Der Export setzt diese Texte in den Referenzzustand ein. Bei den Platten entfällt das Feld für das Foto.
- **Kurzform:** Cubase lehnt das ganze Archiv ab, wenn ein leeres Objekt mit `class` oder ein leerer Plug-in-Zustand als `<… />` steht. Nur Werte und Objektverweise dürfen die Kurzform nutzen.

### Test vom 26.12.2026

`phase-10/Gruppen-Hall.ctemplate` (neun Spuren im alten Dateiformat, eine Opus-Spur und acht Retrologue-Spuren) wurde in der App geöffnet, automatisch geroutet und als XML exportiert. „Flute 1“ erhielt von Hand die Gruppe „Mein Solo“ und 50 % Send an den umbenannten Hall „Großer Saal“. Cubase Pro 15 importierte sechs Gruppen und fünf Hallkanäle in ein leeres Projekt. Ausgänge, Send-Ziele und Pegel (−14,0 und −6,02 dB) stimmten. REVerence zeigte „Large Viennese Hall 1“ mit Foto und „Plate At 2sec“ ohne Foto, jeweils mit 100 % Mix. Beim Spielen kam in allen Gruppen und Hallkanälen Pegel an. Drei der 25 Hallprogramme wurden damit in Cubase geladen, die übrigen 22 nicht einzeln.

`phase-10/Streicher-Automatik.ctemplate` wurde in der App als XML exportiert und in Cubase Pro 15 importiert. Retrologue und zwei Opus-Spuren liefen in **CA Strings**, die Sends standen auf −1,94, −26,0 und −14,0 dB. Zwei Spuren nutzten dieselbe Map, die im Projekt schon vorhanden war. Sie erschien im **Expression Map Setup** nur einmal. Beim Spielen auf Retrologue kam Pegel in der Gruppe und im Hall-Kanal an.

`phase-10/Grosse-Maps.xml` (25,7 MB) enthält 33 Retrologue-Spuren mit je einer Expression Map aus dem VSL-Paket „Synchron Duality Strings“ (19 bis 686 Slots). Die XML-Datei stimmt mit allen 33 Originalmaps überein (283.909 Elemente, keine doppelten IDs). Erzeugt wurde sie mit einem Testprogramm über den Exporter, ohne die App-Oberfläche. Cubase Pro 15 importierte alle Spuren. Im **Expression Map Setup** wurden die größte Map und die Map „VSL SY Duality Ostinato DB FLOW“ angesehen: Slots, Artikulationen, Trigger, Output Mapping und Gruppen waren vorhanden, „Détaché“ erschien mit Akzenten.

Der Test deckte zwei Fehler auf, die behoben und im Kerntest abgedeckt sind: Die Slots verloren beim Export die Verknüpfung zu ihren Artikulationen, und 8 der 33 Dateien ließen sich wegen der HTML-Namen nicht einlesen. XML-Dateien mit Expression Maps aus früheren Ständen müssen neu exportiert werden.

Retrologue spielt nach dem Import einen Dauerton, weil Cubase den Keyswitch der Map als Note sendet.

Offen sind der Vergleich mit einem Rückexport aus Cubase, das Umschalten der Artikulationen an einem passenden VSL-Instrument und Maps weiterer Hersteller.

## Insert-Effekte

Der Export schreibt die [Effektketten](008-template-editor.md#insert-effekte) der Spuren, Gruppen und Hallkanäle in das XML-Spurarchiv. Effekte ohne gespeicherte Einstellung lädt Composer Atlas vor dem Export im Standardzustand. Das Ergebnis bleibt im Katalog, bis sich die Version des Effekts ändert.

- **Spur:** Die Kette steht am Kanal und am ersten Ausgang des Instruments, so wie Cubase sie selbst schreibt.
- **Hallkanal:** REVerence bleibt im ersten Slot, die eigenen Effekte folgen. Dort sind 15 Effekte möglich, sonst 16.
- **Nicht ladbare Effekte** fehlen im Archiv. Die Exportprüfung nennt Kanal und Effekt. Die Spur wird trotzdem exportiert.
- **Unbekannte Effekte**, die nicht im Plugin-Atlas-Inventar stehen, werden mit ihrer gespeicherten Einstellung exportiert und in der Exportprüfung als Hinweis genannt.

Cubase muss den Effekt selbst finden. Composer Atlas prüft nicht, welche Ordner Cubase durchsucht.

Am 27.12.2026 importierte Cubase Pro 15 zwei in der App erzeugte Archive in leere Projekte. Reihenfolge und Zuordnung stimmten auf Spur, Gruppe und Hallkanal. Einzelheiten stehen im [Versuchsprotokoll](../research/insert-effekte.md#export-aus-composer-atlas).

## Rückimport in Composer Atlas

Über **XML importieren…** lässt sich ein natives oder von Composer Atlas erzeugtes Spurarchiv auswählen. Der Editor hängt unterstützte Opus-Spuren mit Name, Patch, MIDI-Kanal und aufgelöster Palettenfarbe an das offene Template an. **Rückgängig** entfernt den gesamten Import in einem Schritt. Übersprungene Spuren werden gemeldet.

Erkannt werden einzelne Patches aus Hollywood Strings Diamond und Hollywood Strings 2 pro Opus-Instanz. Opus-Spuren mit Patches anderer Bibliotheken bleiben mit ihrem gespeicherten Zustand erhalten. Insert-Effekte der Instrumentenspuren werden mit ihren Einstellungen übernommen. Nicht lesbare Effekte meldet die Statuszeile. MIDI-Parts, Automation, Routing, Gruppen- und Effektkanäle und individuelle Einstellungen innerhalb von Opus werden beim Rückimport ausgelassen.

## Exportprüfung

**Export prüfen…** zeigt die Spuren, die laut Produktionsprofil und Ladezustand für den Export vorgesehen sind. Die Prüfung kontrolliert die Zuordnung zur Instanz, den MIDI-Kanal, die benötigten Patch-Dateien und die zugewiesenen Expression Maps. Für Opus und Retrologue wird der lokale VST3-Standardordner geprüft. Die Verfügbarkeit anderer importierter VST3-Instrumente prüfst du in der Cubase-Zielinstallation.

Bei blockierten Spuren erscheint die Prüfung auch vor dem Speicherdialog. **Exportierbare Spuren ausgeben** erzeugt ein Archiv aus den übrigen Spuren. **Abbrechen** schließt die Vorschau. Beide Wege erhalten die Besetzung und die Ladezustände des Templates.

## Verifikation

Der automatisierte Test liest ein Archiv mit zwei Spuren wieder ein und prüft Spurnamen, MIDI-Kanäle, Instrumentendaten, eindeutige Objekt-IDs und gültige Objektverweise. Bei einer fehlenden Patch-Datei bleibt ein zuvor erzeugtes Archiv unverändert.

Der WinUI-Editor erzeugte das [Testarchiv](../../opus-editor-export-test.xml) mit **18V Marc Sus LITE** und **18V Marc Sus MAX**. Cubase Pro 15 importierte beide als eigene Opus-Spuren auf Kanal 1. Opus zeigte die richtigen Patches ohne manuelles Nachladen. C4 auf jeder Opus-Klaviatur erzeugte sichtbaren Pegel. **DONNER B1** blieb unzugeordnet. Die MIDI-Kanäle sind mit abweichenden Werten im automatisierten XML-Test geprüft. MIDI-Part-Wiedergabe und ein Mehrspurimport mit unterschiedlichen MIDI-Kanälen wurden in Cubase nicht geprüft.

Der automatisierte Rundlauf prüft auch Farbnummern, die Zuordnung zur nächsten Palettenfarbe, Spurfarben beim Rückimport und das Rückgängigmachen. Ein von Cubase Pro 15 exportiertes Archiv wurde im WinUI-Editor geöffnet. **18V Marc Sus LITE** erschien mit Patch und MIDI-Kanal 1 als bearbeitbare Spur. Im Desktop-Test änderte der Color-Picker den Hex-Wert und die Farbvorschau. Die gewählte Farbe wurde im Editor übernommen.

Cubase Pro 15 zeigte beide Opus-Spuren aus dem [Farbtestarchiv](../../opus-editor-color-test.xml) in den vorgesehenen Palettenfarben Orange und Grün. Der Rückimport im WinUI-Editor zeigte `#E57636` und `#35DE5F` in den Spureigenschaften. Ein erneuter Export aus WinUI enthielt dieselben Palettennummern.

## Abnahme

„Automatisiert“ bezeichnet das Testprogramm `ComposerAtlas.Core.Tests`, zuletzt am 27.12.2026 ohne Fehler ausgeführt. Die Cubase-Prüfungen sind in den Abschnitten oben beschrieben.

| Kriterium | Stand |
| --- | --- |
| Archiv enthält Namen, Kanäle, Farben und eindeutige IDs | Erfüllt, automatisiert |
| Fehlende Patches werden gemeldet, Teil-Export und Abbruch erhalten das Template | Erfüllt, automatisiert |
| Cubase importiert Opus, Nucleus und Retrologue mit dem richtigen Klang | Erfüllt für die geprüften Patches |
| Ordner, Gruppen, Hallkanäle und Send-Pegel stimmen in Cubase | Erfüllt für die geprüften Archive |
| Insert-Effekte stehen auf Spur, Gruppe und Hallkanal in der gewählten Reihenfolge | Erfüllt, automatisiert und in Cubase für Pro-Q 4, Crystalline und Raum |
| Insert-Effekte per Hörprüfung bestätigt | Offen |
| Sidechain und Mono-Kanäle mit Insert-Effekten | Offen |
| MIDI-Parts aus der Zeitleiste sind hörbar | Offen |
| Mehrere Spuren mit verschiedenen MIDI-Kanälen spielen in Cubase | Offen |
| Expression Map schaltet Artikulationen an einem passenden Instrument um | Offen |
| Rückexport aus Cubase stimmt mit der ursprünglichen Expression Map überein | Offen |
| Expression Maps weiterer Hersteller | Offen |
| Übrige 22 der 25 Hallprogramme laden in Cubase | Offen |
| Übrige Plug-ins, Nucleus-Patches und Retrologue-Presets in Cubase | Offen |
| Von der App exportierte Patches der weiteren EastWest-Bibliotheken in Cubase | Sieben Bibliotheken [belegt](../research/opus.md#weitere-eastwest-bibliotheken), darunter Stormdrum 3, Ra und Silk. Übrige offen |
| Schnellauswahl und Export ohne Plugin-Atlas-Bericht | Offen |
| Import in ein Projekt mit vorhandenen Gruppen und Hallkanälen | Offen |
| Ursache des hängenden Hilfsprozesses ist geklärt | Für Opus geklärt und behoben, für Kontakt offen |
