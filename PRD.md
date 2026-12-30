# Composer Atlas – Produktanforderungen

Komponierende und Produzierende sollen eine Besetzung einmal zusammenstellen, Klänge verschiedener Hersteller zuordnen und daraus wiederverwendbare Arbeitsumgebungen erzeugen können. Die erste Zielanwendung ist Cubase unter Windows. Weitere DAWs sind eine spätere Option.

Dieses Dokument beschreibt den Zielumfang. Die [Roadmap](ROADMAP.md) ordnet ihn den Entwicklungsphasen zu.

## Bestätigter Zielumfang

- Anwender kombinieren Instrumente und Effekte unterschiedlicher Hersteller per Drag-and-drop. Sie können vorgefertigte Module einfügen und eigene Module speichern.
- Bei einem Instrumenten-Plug-in wie EastWest Opus können sie eine Spur ohne geladenen Klang anlegen, aus einer Bibliothek mehrere Spuren erzeugen oder einzelne Instrumente und Artikulationen vorgeladen übernehmen.
- Das Template umfasst Ordnerspuren, Spurfarben, Gruppenkanäle, Busse, Effektkanäle, Inserts, Sends, Audio- und MIDI-Routing, Expression Maps, Ausgangskanäle, Master-Effekte sowie aktivierte und deaktivierte Instrumentenspuren.
- Angestrebt sind ein direkt verwendbares Cubase-Projekt (.cpr), eine wiederverwendbare Cubase-Projektvorlage und der Import in bestehende Projekte. Die technische Machbarkeit ist pro Ausgabeweg zu prüfen.

## Katalog und Instrumente

- Herstellerspezifische Erweiterungen erkennen installierte Produkte, Bibliotheken und deren Inhalte automatisch. Anwender können Bibliotheken auch manuell definieren. Dafür fügen sie mehrere Suchordner hinzu, wahlweise mit Unterordnern, deren Format die Anwendung ohne Herstellerauswahl erkennt. Die Suche über die Windows-Registry ist abschaltbar. Die Suche läuft im Hintergrund und lässt sich auf jeder Seite abbrechen.
- Der Instrumentenkatalog ordnet musikalischen Instrumentengruppen austauschbare Bibliotheken zu. So können Streicher und Blechbläser aus unterschiedlichen Produkten stammen.
- Standardmäßig erhält jedes Instrument eine eigene Instanz. Alternativ teilen sich Instrumente eine Instanz über verschiedene MIDI-Kanäle oder verteilen sich frei auf mehrere Instanzen.
- Je nach Instrument sind separate Spuren pro Artikulation, Keyswitches und Cubase Expression Maps wählbar. Expression Maps sind die bevorzugte Variante.
- Anwender können in Cubase konfigurierte Instrumente mit Mikrofonpositionen, Lautstärke, Artikulationen und Effekten als Module erfassen. Welche Einstellungen sich übertragen lassen, ist je Produkt zu testen.

## Ressourcen

- Spuren können aktiviert und geladen oder deaktiviert sein. Der Ladezustand ist je Instrumentengruppe einstellbar. Bei großen Templates sind Spuren standardmäßig deaktiviert. Die Grenze für große Templates ist offen.
- Der Generator warnt vor fehlenden Plug-ins und Bibliotheken und schätzt den RAM-Bedarf, sofern genügend Daten vorliegen.
- Der Generator ermittelt den verfügbaren RAM automatisch. Anwender konfigurieren Reserven für Windows und Cubase, Warnschwellen und die maximale Zahl aktiver Instrumente. Soweit messbar, fließen Erfahrungswerte bereits verwendeter Konfigurationen in die Schätzung ein. Optimierungsvorschläge werden erst nach Bestätigung angewendet.

## Persönlicher Katalog und Hörvorschau

- Plugin Atlas ist die bevorzugte Quelle für die Plug-in-Erkennung. Ohne Zugriff bleiben der lokale Katalog, manuelle Einträge und bereits importierte Daten nutzbar.
- Der Library Browser unterstützt Favoriten, eigene Sammlungen, zuletzt verwendete Einträge, Tags, Bewertungen, Notizen und gespeicherte Suchfilter.
- Später sollen vorhandene Audiovorschauen und eine VST3-Vorschauinstanz das Probehören ermöglichen. Vorgesehen sind eine virtuelle Klaviatur, MIDI-Keyboard-Eingabe, Lautstärkeregelung und eine Panic-Funktion zum Stoppen hängender Noten. Das VST3-Hosting erhält einen eigenen Machbarkeitstest.

## Bedienung

Composer Atlas unterstützt ab der ersten Oberfläche Deutsch und Englisch. Produkt-, Instrumenten- und Bibliotheksnamen bleiben im Original. Die kompakte Oberfläche orientiert sich an Plugin Atlas. Standard ist ein dunkles Design. Ein helles Design und die Einstellung „Wie System“ sind wählbar. Sprache, Design und die Suche nach Bibliotheken stehen auf einer gemeinsamen Einstellungsseite. Eine About-Seite zeigt Version, Copyright, Lizenzen sowie Links zu Versionshinweisen, Problemmeldungen und Quellcode. Ein Sprachwechsel wirkt ohne Neustart und erhält den Arbeitsstand. Bereiche sind anpassbar, die Darstellung ist skalierbar und unterstützt mehrere Monitore. Die Bedienung per Tastatur umfasst konfigurierbare Tastenkürzel.

Ein einklappbares Menü am linken Rand bündelt die Befehle, zusammengehörige in Untermenüs. Speichern, Importieren und Exportieren bleiben als Schaltflächen sichtbar. Daneben zeigt der Editor links die durchsuchbare Bibliothek, mittig den Spurbaum und rechts die Eigenschaften der Auswahl. Er unterstützt Drag-and-drop, Mehrfachauswahl, Kontextmenüs, Rückgängig und Wiederholen. Die Statusleiste zeigt Spurzahl, Instanzen und geschätzten RAM-Bedarf und bietet die Generierung an.

Die sieben Ansichten werden schrittweise umgesetzt.

| Ansicht | Aufgabe |
| --- | --- |
| Template Editor | Spuren und Ordner organisieren |
| Library Browser | Instrumente und Effekte finden |
| Mixer | Inserts, Sends und Gruppen konfigurieren |
| Routing | Signalwege grafisch verbinden |
| Articulations | Expression Maps verwalten |
| Resources | Speicherbedarf und Instanzen analysieren |
| Validation | Fehlende Komponenten und Konflikte prüfen |

Ein Assistent erstellt ein vollständig editierbares Template anhand von Musikrichtung, Besetzung, Orchestergröße, bevorzugten Herstellern und Bibliotheken, Artikulationsstrategie, Mikrofonpositionen, Routing, Effekten und verfügbarem RAM.

## Speichern und Wiederverwenden

- Aktualisierte Module werden mit Änderungsvorschau angeboten. Erst nach Zustimmung übernimmt das Template die neue Version. Individuelle Anpassungen bleiben geschützt.
- Templates lassen sich speichern, erneut bearbeiten, importieren, exportieren und zwischen Rechnern austauschen. Relative Bibliothekszuordnungen unterstützen den Rechnerwechsel.
- Automatische Sicherungen ermöglichen das Wiederherstellen älterer Stände. Optionale Pakete enthalten benötigte Presets und Expression Maps, soweit zulässig.
- Ein visueller Versionsvergleich zeigt Änderungen an Spuren, Instanzen, Bibliotheken und einzelnen Einstellungen. Anwender können ausgewählte Änderungen übernehmen oder einen älteren Stand wiederherstellen.

## Austausch mit Cubase

- Eine Schnellauswahl zeigt alle Plug-ins und Patches mit Suche, Kategorien und Gruppierung nach Bibliothek, Hersteller oder Typ. Aus den markierten Einträgen entsteht mit einem Klick eine Importdatei für das gewählte Exportziel, ohne das geöffnete Template zu ändern. Alle Bibliotheken werden darin gleich behandelt. Eine als Ganzes markierte Gruppe mit mehreren Einträgen wird zur Ordnerspur. Bei einem Hersteller oder einer Bibliothek gilt das je Library-Ordner. Neue Spuren erhalten je Gruppe eine Farbe aus der Cubase-Palette, der Ordner die Farbe seiner Spuren. Vorhandene Spurfarben bleiben erhalten. Nicht erfassbare Instrumente werden namentlich gemeldet.
- Beim ersten Start wählt der Anwender seine Cubase-Edition Pro, Artist oder Elements. Sie bleibt oben im Fenster sichtbar und änderbar und gilt für den Rechner, nicht für das Template. Der Editor richtet Einstellungen und Grenzen danach aus und zeigt die Auslastung der Grenzen laufend an. Änderungen, die eine Grenze der Edition überschreiten würden, lehnt er mit einem Hinweis ab. Ein bereits zu großes Template bleibt bearbeitbar, lässt sich aber erst exportieren, wenn es die Grenzen einhält. Werte, die eine Edition nicht nutzt, bleiben im Template erhalten. Cubase Pro erhält ein XML-Spurarchiv, Cubase Artist und Elements erhalten eine DAWproject-Datei. Nur im DAWproject-Export ersetzt RoomWorks SE das Hall-Plug-in REVerence. Expression Maps, Hallprogramme und MIDI-Kanäle entfallen dort. **Export prüfen…** nennt alle Abweichungen und überschrittenen Grenzen der gewählten Edition. Der Export fragt nicht nach, wenn nur RoomWorks SE eingesetzt wird oder Expression Maps entfallen, weil der Editor das schon anzeigt.
- Zuerst erzeugt der Generator Dateien zum manuellen Import. Weitere Ziele sind der automatische Start von Cubase mit Importhilfe und die direkte Integration über verfügbare Schnittstellen. Beide Wege erfordern eine technische Prüfung.
- Ein Importassistent übernimmt konfigurierte Spuren aus Cubase-Spurarchiven und unterstützten Presets in eine persönliche Sammlung. Er soll Instrument, Patch, Mikrofonpositionen, Plug-in-Einstellungen, Inserts, Sends, Routing, Expression Maps, Farbe und Namen erfassen, soweit die Quelle diese Angaben liefert.
- Die Projektanalyse nutzt zunächst exportierte Spurarchive. Sie soll Ordnerstruktur, Besetzung, Instrumente, Effektketten und Routing rekonstruieren, mögliche Module vorschlagen und auf fehlende oder doppelte Komponenten hinweisen. Die direkte Analyse von `.cpr`-Dateien bleibt offen.
- Fehlt ein Instrument, schlägt der Generator Alternativen vor. Anwender können einen Ersatz wählen, die betroffenen Spuren überspringen oder Platzhalterspuren anlegen lassen.

## Routing, Gestaltung und Varianten

- Anwender können Routing-Vorlagen für automatische Gruppierung, Signalwege und Effekt-Sends speichern und die erzeugten Verbindungen manuell anpassen.
- Ausgewählte Spuren lassen sich automatisch nach Instrumentenfamilie an Gruppen leiten. Gruppennamen und Hallkanäle samt Hallprogramm sind frei wählbar und werden vollständig exportiert. Die Schnellauswahl routet neue Spuren in der Vorgabe ebenso, auch in der direkt erzeugten Datei. Das lässt sich dort abschalten.
- Wiederverwendbare Gestaltungsprofile regeln Farben, Namenspräfixe, Nummerierung, Spurbenennung, Ordnerhierarchie und Sortierung.
- Produktionsprofile erzeugen Varianten desselben Templates mit gemeinsamer Besetzung. Änderungen der Besetzung lassen sich in mehrere Varianten übernehmen.

| Produktionsprofil | Schwerpunkt |
| --- | --- |
| Sketching | Wenige Spuren und einfache Artikulationen |
| Composing | Vollständige Besetzung und Expression Maps |
| Orchestration | Detaillierte Artikulationen und Einzelspuren |
| Mixing | Vollständiges Routing und Effektketten |
| Low Memory | Überwiegend deaktivierte Instrumente |

## Vererbung und Sperren

Für jede Eigenschaft gilt die spezifischste Vorgabe. Die Reihenfolge von allgemein nach spezifisch lautet globale Einstellungen → Template → Produktionsprofil → Instrumentengruppe → Instrumentenspur → individuelle Einstellung. Der Editor zeigt die Herkunft jedes Werts. Der Zustand lässt sich auch für mehrere ausgewählte Spuren gleichzeitig ändern.

| Zustand | Verhalten |
| --- | --- |
| Geerbt | Folgt automatisch der jeweils gültigen übergeordneten Vorgabe. Bei Modulupdates gilt dies ab Annahme der neuen Modulversion. |
| Individuell | Der eigene Wert bleibt erhalten. Anwender können ihn gezielt überschreiben oder auf Vererbung zurücksetzen. |
| Gesperrt | Der aktuelle Wert bleibt bis zur ausdrücklichen Entsperrung unverändert. Auch die Änderungsvorschau darf die Sperre nicht umgehen. |

## Konflikte und eigene Einstellungen

- Vor einem Instrumentenwechsel listet der Generator fehlende Artikulationen einzeln auf. Anwender können sie neu zuordnen, bewusst auslassen oder die ursprüngliche Stimme als Platzhalter behalten. Die Ersatzwahl gilt zunächst nur im aktuellen Template.
- Bei widersprüchlichen Ladezuständen in einer gemeinsamen Instanz hat der gewünschte Ladezustand Vorrang. Falls dafür getrennte Instanzen nötig sind, zeigt die Vorschau die Aufteilung an. Erst nach Bestätigung wird die Gruppierung geändert.
- Bei Modulupdates und erneut angewendeten Profilen oder Routing-Vorlagen bleiben selbst eingestellte Werte standardmäßig erhalten. Die Vorschau kennzeichnet Abweichungen und erlaubt, einzelne eigene Werte ausdrücklich mit den vorgeschlagenen Werten zu überschreiben. Neue Elemente lassen sich unabhängig davon übernehmen.
- Beispiel für ein Modulupdate: Ändert sich der vorgeschlagene Hall-Send von 20 auf 25 Prozent, bleibt ein eigener Wert von 12 Prozent bestehen. Anwender können den neuen Effekt hinzufügen und getrennt entscheiden, ob sie den Send auf 25 Prozent setzen.
- Bei erkanntem Namenskonflikt entsteht standardmäßig eine separate Gruppe. Eine vorhandene Gruppe wird nur auf ausdrückliche Auswahl verwendet. Ihre Effektkette bleibt unverändert. Welche Konflikte vor einem manuellen XML-Import erkennbar sind, ist noch zu prüfen.

## Projektdatei

Composer Atlas speichert Templates als versioniertes, lesbares JSON mit der Dateiendung `.ctemplate`. Die Datei lässt sich unabhängig vom lokalen Katalog öffnen. Fehlende Zuordnungen bleiben erkennbar und können auf einem anderen Rechner ergänzt werden.

## Erster Meilenstein

Der [Opus-Praxistest](docs/opus-praxistest.md) prüft den Weg von der Instrumentenauswahl bis zur spielbereiten Spur in Cubase. Als Erfolg zählt der hörbare, ausgewählte Patch nach dem Import ohne manuelles Nachladen. Referenzspur und freie Auswahl werden getrennt bewertet.
