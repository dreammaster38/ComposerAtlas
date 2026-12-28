# Composer Atlas – Roadmap

Phase 0 ist abgeschlossen. Der [Arbeitsplan](docs/issues/README.md) konkretisiert die nächsten Schritte.

| Phase | Schwerpunkt | Prüfergebnis |
| --- | --- | --- |
| 0 | Machbarkeit | Abgeschlossen. XML-Spurarchive stellten die Opus-Referenz und zwei aus installierten Instrumentendateien ausgewählte Patches wieder her. |
| 1 | Projektgrundlage | Ein Template mit zwei Spuren, einer gemeinsamen Instanz und einer gesperrten Einstellung als JSON speichern und verlustfrei wieder öffnen. |
| 2 | Bibliothekskatalog | Plugin Atlas veröffentlicht sein VST3-Instrumenteninventar für Composer Atlas. Die gemeinsame Suche verbindet dieses Inventar mit den Bibliothekskatalogen für Kontakt, Spitfire, Opus und Retrologue und den eigenen Presets. Die Übergabe und die lokale Speicherung sind automatisiert geprüft. |
| 3 | Template-Editor | Opus-Spuren im dreigeteilten Editor hinzufügen, bearbeiten, rückgängig machen, wiederholen und als `.ctemplate` speichern. In der deutschen Oberfläche mit beiden Designs und Tastaturkürzeln geprüft. Die englische Übersetzung ist eingebunden. |
| 4 | Cubase-Austausch | WinUI exportiert Opus-Spuren mit Farben aus der Cubase-Palette und importiert unterstützte XML-Spurarchive als bearbeitbare Opus-Spuren. Die Schnellauswahl erzeugt XML-Spurarchive aus installierten VST3-Instrumenten. Für Cubase Artist und Elements entsteht eine DAWproject-Datei. Import und Wiedergabe einer Testdatei sind in beiden Editionen mit Version 15 bestätigt. |
| 5 | Module und Profile | Opus-Module mit Vorschau aktualisieren. Produktionsvarianten mit gemeinsamer Besetzung anlegen, Stände vergleichen und wiederherstellen. Profilvorgaben steuern die Exportteilnahme. |
| 6 | Routing und Artikulationen | Editor speichert Gruppenrouting, Hall-Send, Insert-Effekte und Expression Maps mit Prüfung fehlender Artikulationen. Cubase Pro 15 übernimmt Gruppen, Hallkanäle, Insert-Effekte, Send-Pegel und Map-Zuordnung direkt aus dem XML-Spurarchiv. |
| 7 | Ressourcen und Validierung | Ressourcenbudget und Optimierungsvorschau. Rückgängig wurde im Editor bestätigt. Die Exportprüfung meldet fehlende Patch-Dateien und trennt blockierte Spuren von Hinweisen. Teil-Export, Abbruch und Speicherung sind automatisiert geprüft. |
| 8 | Erweiterungen und Hörvorschau | Retrologue als zweite Katalogquelle. Importierte VST3-Presets bleiben im Katalog gespeichert. Gemischter XML-Export ist automatisiert geprüft. Retrologue-Hörvorschau und Panic wurden mit den Bildschirmtasten bestätigt. Der Test mit MIDI-Hardware steht aus. Cubase Pro 15 hat ein von der Schnellauswahl erzeugtes Archiv mit Retrologue importiert. |

Der erste Cubase-Export verwendet [XML-Spurarchive](docs/adr/0005-cubase-spurarchive.md). Das [Versuchsprotokoll](docs/research/opus.md) beschreibt den geprüften Umfang. Weitere DAWs sind außerhalb dieser Roadmap.
