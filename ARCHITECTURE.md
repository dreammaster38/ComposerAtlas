# Composer Atlas – Zielarchitektur

Das Modell beschreibt die geplante Anwendung. Die Aufteilung in konkrete .NET-Projekte ist Teil der Projektgrundlage in Phase 1.

## Vom Instrument zur Cubase-Spur

1. Der Katalog führt Plug-in-Funde und Herstellerdaten zusammen. Plugin Atlas liefert bei Verfügbarkeit Plug-in-Informationen. Der EastWest-Adapter liest die Bibliotheksordner aus `LibraryFolders.json` und ordnet Opus die Bibliotheken mit ihren Patches zu. Der Kontakt-Adapter liest die registrierten Bibliotheken aus der Windows-Registry und die vom Anwender hinzugefügten Ordner aus den Einstellungen von Kontakt 8. Der Spitfire-Adapter liest die mitgelieferten NKS-Presets aus den registrierten Ordnern. Eigene Suchordner durchläuft `LibrarySearch` einmal gemeinsam für alle Adapter und merkt sich das Ergebnis bis zum Aktualisieren. Die Ordner und der Schalter für die Registry stehen in `search-paths.json` neben dem Katalog, nicht im Template. Die Herkunft jedes Eintrags bleibt nachvollziehbar.
2. Der Editor ordnet einer musikalischen Stimme einen Patch zu. Die ersten Violinen können ihre Identität behalten, wenn die Bibliothek wechselt. Eine Spur verweist auf eine Instanz und gegebenenfalls einen MIDI-Kanal.
3. Die Anwendung löst Modulversionen, Profilvorgaben und eigene Werte auf. Sie zeigt Änderungen vor der Übernahme an. Die [Produktanforderungen](PRD.md) bestimmen Vererbung und Sperren.
4. Die Validierung prüft Ressourcen, fehlende Zuordnungen, Routing und die Fähigkeiten des Zieladapters. Ein gefundener Patch kann im Katalog auswählbar sein, obwohl sein Ladezustand noch nicht erzeugt werden kann.
5. Der Cubase-Adapter erhält die aufgelöste Variante und erzeugt das unterstützte Ausgabeformat. Er meldet ausgelassene, nicht darstellbare oder ungeprüfte Eigenschaften pro Spur. Für Cubase Pro schreibt er ein Spurarchiv, für Cubase Artist und Elements eine DAWproject-Datei aus denselben Plug-in-Zuständen. Beim Import ordnet er bekannte Daten wieder dem Modell zu.

## Zuständigkeiten

| Bereich | Verantwortung | Prüfung |
| --- | --- | --- |
| WinUI 3 und MVVM | Auswahl, Vorschau, Befehle und lokalisierte Anzeige | Sprache wechseln und Originalnamen vergleichen |
| Fachmodell in C# | Besetzung, Instanzen, Module, Profile, Regeln und Signalwege | Konfliktfälle ohne Oberfläche und installierte DAW prüfen |
| Anwendungslogik | Einlesen, Bearbeiten, Rückgängig, Validieren und Exportieren | Abgebrochene Vorschau lässt das Template unverändert |
| Lokaler SQLite-Katalog | Funde, manuelle Einträge und lokale Zuordnungen | Ohne Plugin Atlas erneut öffnen |
| Herstelleradapter | Produktspezifische Erkennung und nachgewiesene Lademöglichkeiten | Dateifund, Referenz und freie Patch-Auswahl getrennt prüfen |
| DAW-Adapter | Import, Export und Bericht über unterstützte Merkmale | Ausgabe in einem leeren Zielprojekt prüfen |

## Datenhaltung

Die portable Datei `.ctemplate` enthält eine Formatversion, die Besetzung, Zuordnungen und Einstellungen einschließlich ihrer Herkunft und Sperren. Stabile Verweise sollen Umbenennungen und Rechnerwechsel erlauben. Lokale Installationspfade werden beim Öffnen aufgelöst. Nicht auflösbare Verweise bleiben beim Speichern erhalten. EastWest-Bibliotheken erhalten ein Kürzel aus ihrem Ordnernamen, etwa `stormdrum-3`. Hollywood Strings Diamond behält `hollywood-strings`. Formatversion 2 speichert Gruppen mit Namen und die Liste der Hallkanäle. Formatversion 3 speichert Insert-Effekte an Spuren, Gruppen und Hallkanälen, auch in `.cmodule`-Dateien. Dateien der Versionen 1 und 2 werden beim Öffnen umgewandelt. Bei Spuren mit gespeichertem Cubase-Zustand liest der Editor die Effekte dann aus diesem Zustand.

Der erste Entwurf für den Versionsvergleich verwendet drei Stände. Bei einem Modulupdate werden die bisherige Modulversion, die eigenen Änderungen und die angebotene Version verglichen. Ein neuer Effekt kann dadurch unabhängig von einem individuell gesetzten Send übernommen werden.

Opus-Module verwenden eine eigene versionierte `.cmodule`-Datei. Jede eingefügte Gruppe erhält eine eigene Kennung. Verknüpfte Spuren speichern in der `.ctemplate`-Datei den Modulstand und die vorgeschlagenen Ausgangswerte für den Vergleich. Die Vorschau arbeitet auf einer Momentaufnahme des Templates. Der Editor übernimmt eine bestätigte Aktualisierung als einen Eintrag im Änderungsverlauf.

Produktionsvarianten speichern Instanzen und Spuren mit ihren fachlichen IDs in der `.ctemplate`-Datei. Über diese IDs ordnet der Vergleich dieselben Spuren und Instanzen einander zu. Der Arbeitsstand bleibt auf der obersten Template-Ebene, gesicherte Stände enthalten eine Momentaufnahme ohne verschachtelte Historie. Produktionsprofile lösen geerbte Exportteilnahme anhand der Spurrolle auf. Die Cubase-spezifische Archivierung bleibt im Adapter.

Das Ressourcenbudget gilt für das gesamte Template. Der Ladezustand ist Bestandteil der Spur und ihrer Variantenstände. Die Oberfläche liest verfügbaren physischen RAM von Windows. Das Fachmodell berechnet die Auslastung und erzeugt eine Vorschau anhand des Budgets, des aktiven Profils und der Ladezustände. Eine bestätigte Optimierung ändert die Ladezustände in einem Arbeitsschritt. Eine Optimierung nur für den Export verwendet eine getrennte Momentaufnahme.

Für die Schnellauswahl und für Spuren ohne Instrumentzustand beim Cubase-Export lädt derselbe getrennte Prozess ein VST3-Instrument, liest Standardzustand und Busse aus und beendet sich. Er entlädt das Plug-in dabei normal, weil manche Hersteller Sperren mit anderen Prozessen teilen. Dauert das länger als 5 Sekunden, bricht er ab. Ein fehlerhaftes Plug-in beendet dadurch nicht den Editor. Der Cubase-Adapter setzt diese Daten in die Struktur der Referenzspur ein. Der SQLite-Katalog speichert das Ergebnis je Plug-in und Version in `vst3_default_states`. Kontakt nimmt Patch-Dateien nur über seinen Editor an. Der Prozess öffnet ihn deshalb außerhalb des Bildschirms und übergibt die Datei per Drag and drop. Ältere EastWest-Patches (`.ewi`) übersetzt Opus beim Laden in sein eigenes Format, deshalb gehen sie denselben Weg. Opus lädt dabei immer nur einen Patch gleichzeitig, weil mehrere Instanzen um dieselben Einstellungsdateien streiten. Native Opus-Patches (`.oib`) setzt der Adapter ohne Plug-in direkt in den Zustand ein. NKS-Presets von Spitfire (`.nksf`) enthalten den vollständigen Zustand ihres Plug-ins. Der Prozess übergibt ihn dem Plug-in und liest dessen eigenen Zustand wieder aus. Geladene Patches speichert der Katalog komprimiert in `vst3_patch_states`, bis sich Patch-Datei oder Plug-in-Version ändert. Zustände von Insert-Effekten entstehen auf demselben Weg und liegen in `vst3_effect_states`. Die Effekte stehen im Plugin-Atlas-Inventar im optionalen Feld `effects` je Ordner. Fehlt das Feld, bleibt die Effektauswahl leer. Eine vom Anwender zugeordnete Cubase-Spur hat Vorrang. Der Ordnername ist ein optionales Feld der Spur in der `.ctemplate`-Datei. Nur der Cubase-Adapter kennt den Aufbau der Ordnerspuren und Insert-Slots. Das Fachmodell bewahrt den Zustand eines Effekts als unveränderten Text auf.

Die Hörvorschau lädt jeweils eine Instrumenteninstanz in einem getrennten Windows-Prozess. Der Editor übergibt den ausgewählten Patch und sendet einzelne Ereignisse aus den Bildschirmtasten oder dem ausgewählten MIDI-Eingang. Der Prozess gibt die bearbeiteten Audioblöcke über die Windows-Standardausgabe für Audio wieder. Beim Schließen der Vorschau endet die Instanz. Das Template und das geöffnete Cubase-Projekt werden bei der Vorschau nicht bearbeitet.

Fachmodell, Scanner und VST3-Prozess melden Fehler auf Englisch. Die Oberfläche übersetzt sie erst bei der Anzeige anhand von `Errors.de.resx`. Der englische Text ist dort der Schlüssel, eingesetzte Werte stehen als `{0}`. Der automatisierte Test meldet fehlende oder veraltete Übersetzungen.

## Architekturentscheidungen

- [Eigenständige Anwendung und optionaler Plugin-Atlas-Zugriff](docs/adr/0001-eigenstaendige-anwendung.md)
- [Herstellerunabhängiger Instrumentenkatalog](docs/adr/0002-instrumentenkatalog.md)
- [Windows, SQLite und portable Projekte](docs/adr/0003-windows-und-datenhaltung.md)
- [DAW-unabhängiges Modell](docs/adr/0004-daw-adapter.md)
- [XML-Spurarchive als erster Cubase-Exportweg](docs/adr/0005-cubase-spurarchive.md)
- [DAWproject als Exportweg für Cubase Artist und Elements](docs/adr/0006-dawproject-fuer-cubase-artist-und-elements.md)

## Offene technische Fragen

Der [Opus-Versuch](docs/research/opus.md) hat den Export einzelner Opus-Spuren als XML-Spurarchive bestätigt. Für direkte CPR-Verarbeitung, Projektvorlagen, automatische Importhilfe, Konflikterkennung im Zielprojekt und VST3-Hosting sind jeweils eigene Nachweise nötig.
