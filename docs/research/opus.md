# Phase 0 – Versuchsprotokoll für Cubase und Opus

**Stand** Phase 0 ist abgeschlossen. Der Cubase-Kontrollversuch, Test A und beide Durchläufe von Test B sind bestanden.

## Ausgangslage

Bei der Bestandsaufnahme wurden Cubase Pro 15.0.40, Opus 1.6.7 und die Bibliothek EW Hollywood Strings Diamond gefunden. Ein möglicher Testklang ist `1st Violins Detache RR KSFP Ni.ewi`. Vor dem Versuch die verwendeten Versionen und die Spielbarkeit prüfen.

## Katalogprüfung

Der [PowerShell-Prototyp](../../tools/Get-OpusViolinPatches.ps1) findet die Bibliothek anhand der lokalen EastWest-Konfiguration und listet die Patches der ersten Violinen ohne Änderungen an der Bibliothek. In der Testinstallation lieferten automatische Erkennung und expliziter Bibliothekspfad dieselben 240 eindeutigen relativen Pfade. Ein absichtlich fehlender Pfad löste die erwartete Fehlermeldung aus.

| Lauf | Kandidat | Relativer Pfad |
| --- | --- | --- |
| Ursprünglicher Kandidat für die Kontrolle | 1st Violins Detache RR KSFP Ni | `Hollywood Strings Instruments/1st Violins/01 Long/1st Violins Detache RR KSFP Ni.ewi` |
| B | 1st Violins Staccatissimo RRx9 | `Hollywood Strings Instruments/1st Violins/03 Short Tight/1st Violins Staccatissimo RRx9.ewi` |

Die beiden Einträge sind lokal auffindbar. Ihre Spielbarkeit wurde noch nicht geprüft.

## Cubase-Kontrollversuch

Im Quellprojekt `Untitled1` befindet sich die Instrumentenspur `Opus 01` mit MIDI-Kanal 1 und Ausgang `Stereo Out`. Für diesen Kontrolllauf wurde der bereits geladene Patch `1st Violins Detache RR` aus Hollywood Strings 2 verwendet. Er ersetzt im Kontrolllauf den ursprünglich vorgeschlagenen Kandidaten aus Hollywood Strings Diamond.

Im Quellprojekt erzeugte C4 auf der Opus-Klaviatur Ausschlag am Opus-Ausgang und im Cubase-Spurkanal.

Cubase exportierte die ausgewählte Spur als [opus-reference-control.xml](../../opus-reference-control.xml). Das leere Zielprojekt `Untitled2` wurde im Ordner `.phase0-import` geöffnet.

Beim manuellen Reimport in `Untitled2` meldete Cubase den fehlenden MIDI-Ausgang `DONNER B1`. Der Ausgang blieb unzugeordnet. Die importierte Spur `Opus 01` zeigte weiterhin MIDI-Kanal 1 und `Stereo Out`. Opus stellte `1st Violins Detache RR` ohne manuelles Nachladen wieder her. Der Anwender bestätigte, dass C4 auf der Opus-Klaviatur hörbar war. Die Wiedergabe eines MIDI-Parts aus der Cubase-Zeitleiste wurde nicht geprüft.

Steinberg beschreibt [Spurarchive](https://www.steinberg.help/r/cubase-pro/15.0/en/cubase_nuendo/topics/track_handling/track_handling_exporting_tracks_as_track_archive_c.html) und deren [Import](https://www.steinberg.help/r/cubase-pro/15.0/en/cubase_nuendo/topics/track_handling/track_handling_importing_tracks_from_track_archive_t.html). Welche Opus-Einstellungen sich wiederherstellen lassen, prüft der [Praxisablauf](../opus-praxistest.md).

## Test A – Umbenannte Referenzspur

Der [PowerShell-Prototyp](../../tools/New-OpusReferenceArchive.ps1) erzeugte aus dem geprüften Kontrollarchiv die Datei [opus-test-a.xml](../../opus-test-a.xml) mit dem Spurnamen `Composer Atlas Test A - Violins`. Nach Rücktausch des Spurnamens stimmt der XML-Inhalt mit der Referenz überein. Das schließt die gespeicherten Plug-in-Daten ein. Die internen Kanal- und Busnamen blieben für diesen Versuch unverändert.

Der manuelle Import in `Untitled3` legte die umbenannte Spur mit Opus, MIDI-Kanal 1 und `Stereo Out` an. Der Anwender bestätigte, dass `1st Violins Detache RR` aus Hollywood Strings 2 bereits geladen und C4 auf der Opus-Klaviatur ohne Nachladen hörbar war.

## Test B – Patch aus der installierten Bibliothek

Der [Python-Prototyp](../../tools/new_opus_test_b_archive.py) setzt das Instrument aus der nativen Opus-Datei `Hollywood Strings Opus Instruments/1st Violins/02 Short/1st Violins Staccatissimo RRx9.oib` in den gespeicherten Instrumentenslot ein. Die Cubase-Spurenstruktur und der Rahmen für den Opus-Zustand stammen aus dem Kontrollarchiv mit dem Detache-Patch. Für Staccatissimo wurde keine Referenzspur vorbereitet.

Das erzeugte [Spurarchiv](../../opus-test-b.xml) enthält die Spur `Composer Atlas Test B - Staccatissimo RRx9`. Der Prototyp hat den gespeicherten Instrumentenzustand nach dem Schreiben des XML erneut gelesen und mit den eingesetzten Daten verglichen. Die übrigen Cubase-Einstellungen und der Opus-Fensterzustand wurden aus der Referenz übernommen.

Nach dem Import zeigte Opus den Patch `1st Violins Staccatissimo RRx9` aus Hollywood Strings. Opus war nach geschätzt 5–7 Sekunden einsatzbereit. C4 auf der Opus-Klaviatur war ohne manuelles Nachladen hörbar. Opus zeigte im Screenshot 284 MB RAM und den Eingang `Omni`. Die Cubase-Spur zeigte Kanal 1 und `Stereo Out`.

## Test B – Wiederholung mit einem zweiten Patch

Für die Wiederholung wurde `1st Violins Stac RRx14` aus derselben Opus-Bibliothek ausgewählt. Der Prototyp erhielt die installierte `.oib`-Datei und wieder das ursprüngliche Kontrollarchiv als Eingabe. Es gab keine Referenzspur mit dem neuen Patch. Das [zweite Spurarchiv](../../opus-test-b-repeat.xml) enthält die Spur `Composer Atlas Test B - Stac RRx14`. Der gespeicherte Opus-Zustand wurde beim Erzeugen erneut eingelesen und mit den eingesetzten Daten verglichen.

Opus lud `1st Violins Stac RRx14` automatisch. Laut Anwender war C4 auf der Opus-Klaviatur nach geschätzt zwei Sekunden ohne manuelles Nachladen hörbar. Opus zeigte im Screenshot 517,4 MB RAM. Die Ladezeiten beider Durchläufe sind Beobachtungen aus einzelnen Importen.

## Messblatt

Alle vier Läufe fanden am 22.12.2026 statt. Das Datum wurde nachträglich aus den Zeitstempeln der Testarchive übernommen.

Pro Lauf Datum, Cubase- und Opus-Version, Bibliothek, Archivname und verwendete MIDI-Noten ergänzen. Bei Wiederholungen frühere Ergebnisse aufbewahren.

| Lauf | Soll-Patch | Ist-Patch | Spur und Instanz | Ton hörbar | Manuelle Eingriffe | Befund |
| --- | --- | --- | --- | --- | --- | --- |
| Kontrolle in Cubase | 1st Violins Detache RR | In Quelle und Ziel bestätigt | Opus 01, Kanal 1, Stereo Out | C4 im Ziel hörbar | Fehlenden MIDI-Ausgang unzugeordnet belassen | Bestanden |
| A mit Referenz | 1st Violins Detache RR | 1st Violins Detache RR | Composer Atlas Test A - Violins, Kanal 1, Stereo Out | C4 im Ziel hörbar | Manueller Archivimport, kein Nachladen | Bestanden |
| B ohne passende Referenz | 1st Violins Staccatissimo RRx9 | 1st Violins Staccatissimo RRx9 | Composer Atlas Test B - Staccatissimo RRx9, Opus | C4 im Ziel hörbar | Manueller Archivimport, kein Nachladen | Bestanden, nach geschätzt 5–7 Sekunden spielbereit |
| B mit zweitem Patch | 1st Violins Stac RRx14 | 1st Violins Stac RRx14 | Composer Atlas Test B - Stac RRx14, Opus | C4 im Ziel hörbar | Manueller Archivimport, kein Nachladen | Bestanden, nach geschätzt 2 Sekunden spielbereit |

## Weitere EastWest-Bibliotheken

Geprüft am 27. und 28.12.2026 mit Opus 1.6.7.

| Prüfung | Ergebnis |
| --- | --- |
| Dateifund | 24 Bibliotheken mit 5.912 Patches in etwa 2 Sekunden. Hollywood Orchestrator und Hollywood Fantasy Orchestrator enthalten nur `.opb`-Performances und fehlen. |
| Laden und Pegel im Hilfsprozess | Aus allen 24 Bibliotheken gab mindestens ein Patch Pegel. Gespielt wurden die Noten 24 bis 96 in Viererschritten. Dafür diente eine Testkopie des Hilfsprozesses mit Ladezeit. |
| Stille Patches | `Timpani Flt Rolls`, `Solo Cello Sus NV NV VB`, `Solo Violin Sus NV VB VB` und `Chuck the Snake`. Andere Patches derselben Bibliotheken klangen. In Cubase spielen alle vier, es lag also an der Messung. |
| Export aus der Schnellauswahl | 13 Shaker-Patches aus Stormdrum 3 als 13 Spuren. |
| Cubase | Der Anwender hat eine in Cubase vorbereitete Spur mit `Remo 22in Ocean Drum` importiert, wieder exportiert und ihre Wiedergabe bestätigt. |
| Cubase mit Hollywood Solo Cello | Zwei Screenshots des Anwenders vom 28.12.2026 zeigen `Solo Cello Sus NV VB VB` und `Solo Cello Sus NV NV VB` geladen, mit Pegel in Opus und auf der Spur. Ausgang ist die Gruppe CA Strings, der Send zum Hall steht auf −14,0 dB. |
| Cubase mit sechs weiteren Bibliotheken | Am 28.12.2026 standen zehn Spuren in einem Projekt: `Chuck the Snake` (zweimal, Forbidden Planet), `Timpani Flt Rolls` (Hollywood Orchestral Percussion), `Solo Violin Sus NV VB VB` (Hollywood Solo Violin), drei Dizi-Patches (Ra), `Dizi Lrg Perf MOD start` (Silk), `Daf Turkey` und `Dead The Beast FX Rolls` (Stormdrum 3). Laut Anwender haben alle gespielt, der Mixer zeigt auf jeder Spur einen Spitzenpegel. Die letzten sechs sind `.ewi`-Patches. |

Ältere `.ewi`-Patches übernimmt Opus per Drag and drop. Ein Patch dauert etwa 8 Sekunden. Opus speichert danach keinen Patchpfad im Zustand, der Adapter ergänzt ihn.

Drei gleichzeitige Opus-Prozesse stritten um `Preferences.json` und `Catalog.txt_server` unter `C:\ProgramData\East West`. Ein Prozess stürzte beim Start ab (`0xc0000409`), andere hingen beim Beenden. Opus warnte einmal, dass unbekannte Einträge der Einstellungen verloren gehen. Composer Atlas lädt Opus-Patches deshalb nacheinander und wartet nach dem fertigen Zustand höchstens 10 Sekunden auf das Prozessende. Danach gelangen sechs von sechs Ladevorgängen ohne Dateikonflikt.

## Auswertung

Cubase stellte in der Kontrolle das Original wieder her. Test A bestätigte, dass der geänderte Spurname die Patch-Wiederherstellung nicht beeinträchtigt. In beiden B-Läufen übernahm Opus die Instrumentendaten aus der jeweils installierten `.oib`-Datei, ohne dass für den gewählten Klang eine vorbereitete Referenzspur nötig war.

Der Cubase-Adapter verwendet XML-Spurarchive als ersten Exportweg. Belegt sind der manuelle Import und die Wiedergabe über die Opus-Klaviatur für einzelne Spuren in der getesteten Umgebung. MIDI-Part-Wiedergabe, andere Plug-in-Versionen und direkte Projektdateien bleiben offen. Archive mit mehreren Spuren wurden später im [Cubase-Export](../issues/009-cubase-export.md) geprüft. [Architekturentscheidung](../adr/0005-cubase-spurarchive.md)
