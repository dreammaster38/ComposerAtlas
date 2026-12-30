# 008 – Opus-Spuren im WinUI-Editor zusammenstellen

**Stand** Umgesetzt, Abnahme offen. Die [Abnahmekriterien](#abnahme) nennen die fehlenden Prüfungen.

Das Menü am linken Rand enthält Template-Editor, Schnellauswahl, Neu, Öffnen, Export prüfen sowie Untermenüs für Module, Varianten, Routing und Ressourcen. Unten im Menü öffnet **Einstellungen** eine Seite mit Sprache (Wie System, Deutsch, English), Design (Wie System, Hell, Dunkel) und den [Suchordnern](007-katalog-speichern.md#suchordner) für Bibliotheken. Eine laufende Suche bleibt auf allen Seiten sichtbar und lässt sich abbrechen. Alles wirkt sofort und gilt auch beim nächsten Start. Eingebaute Beschriftungen von Windows-Bedienelementen, etwa in der Farbpalette, wechseln erst beim nächsten Start. Darunter öffnet **Über Composer Atlas** eine Seite mit der installierten Version, dem Copyright, den Lizenztexten und Links zu Versionshinweisen, Problemmeldungen und Quellcode. Aus dem Quellordner gebaute Fassungen nennen die letzte Version aus dem Changelog und den Commit. **Template-Editor** ganz oben im Menü, Escape oder ein anderer Menübefehl führt zurück zum Editor. Das Template bleibt dabei unverändert. Speichern, Importieren, Exportieren, Rückgängig und Wiederholen stehen als Schaltflächen oben. In schmalen Fenstern klappt das Menü auf Symbole ein.

Der Editor zeigt links die SQLite-Patch-Bibliothek mit Suche und Favoritenfilter. Die Quellenliste enthält **Alle Instrumente**, **Eigene VST3-Presets**, **Plugin Atlas · VST3** und die gespeicherten Suchen. Das Feld ist zugleich Eingabefeld: Getippter Text filtert die Vorschläge. **„…“ in der Liste behalten** oder die Eingabetaste speichert ihn als eigene Suche. Eigene Suchen tragen eine Stecknadel. Das x in der Zeile oder Umschalt+Entf entfernt sie. Pfeil nach unten und F4 öffnen die Liste. Eine gespeicherte Suche durchsucht alle Instrumente, das Suchfeld grenzt sie weiter ein. Die Suchen stehen in `searches.txt` neben dem Katalog. Eine Herstellerauswahl mit Trefferzahl grenzt die Liste ein. Stammen alle Treffer von EastWest, wählt sie stattdessen die Bibliothek. Die Hersteller entsprechen denen der Schnellauswahl. Die Patches stehen in aufklappbaren Gruppen nach Hersteller, Bibliothek und Ordner, Plug-ins direkt unter dem Hersteller. Eigene Presets bilden darunter die Gruppe **Eigene VST3-Presets**. Bei mehr als 200 Treffern sind die Gruppen anfangs zugeklappt. Eine Gruppe ohne Nachbarn auf ihrer Ebene ist anfangs offen. Ein Klick, Eingabe- oder Leertaste klappen eine Gruppe um, Pfeil rechts öffnet und Pfeil links schließt sie. Der Editor zeigt mittig die Spuren mit einem Streifen in ihrer Farbe und rechts die Eigenschaften einer ausgewählten Spur. Per Schaltfläche, Doppelklick, Eingabetaste oder Drag-and-drop lässt sich aus einem Patch eine Instrumentenspur mit eigener Opus-Instanz anlegen. Mehrfach ausgewählte Spuren lassen sich gemeinsam entfernen.

Spurname, MIDI-Kanal, Farbe und ihr Einstellungszustand werden über **Änderungen übernehmen** gespeichert. Eine gesperrte Farbe muss zuerst entsperrt werden. Rückgängig und Wiederholen arbeiten auf den übernommenen Änderungen. Mit der Spracheinstellung „Wie System“ erscheint die Oberfläche unter deutschem Windows auf Deutsch, sonst auf Englisch. Zahlen und Daten folgen dem Regionsformat von Windows. Namen aus der Bibliothek bleiben unverändert. Nach einem Update zeigt die App einmal die Einträge aus `CHANGELOG.md`, immer auf Englisch. Wurden Versionen übersprungen, erscheinen auch deren Einträge. Beim allerersten Start bleibt der Dialog aus. Die zuletzt gestartete Version steht in `version.txt` neben dem Katalog.

## Start

Aus dem Projektordner unter Windows mit dem .NET 11 SDK ausführen.

```powershell
dotnet run --project src/ComposerAtlas.App/ComposerAtlas.App.csproj -p:Platform=x64
```

| Tastenkürzel | Aktion |
| --- | --- |
| Eingabetaste auf einem Patch | Spur hinzufügen |
| Entfernen in der Spurliste | Ausgewählte Spuren entfernen |
| T | Schnellauswahl öffnen |
| Strg+Z | Rückgängig |
| Strg+Y | Wiederholen |
| Strg+O | Template öffnen |
| Strg+S | Template speichern |

Der Editor arbeitet mit `.ctemplate`-Dateien. Der [Cubase-Export](009-cubase-export.md) erzeugt daraus ein manuell importierbares XML-Spurarchiv.

## Schnellauswahl

1. **Schnellauswahl…** wählen oder **T** drücken.
2. Nach Name, Hersteller oder Ordner suchen oder links einen Hersteller wählen. Die Patches aller EastWest-Bibliotheken stehen unter EastWest, die aus Nucleus unter Audio Imperia und die aller anderen Kontakt-Bibliotheken unter Kontakt. Die Presets der Spitfire-Plug-ins stehen unter Spitfire Audio. **Alle** ordnet die Treffer wie die Patch-Bibliothek nach Hersteller, Bibliothek und Ordner. **Nach Hersteller** und **Nach Typ** ändern die Gruppierung. Das Kästchen einer Gruppe markiert alle Treffer darin und legt sie in Cubase in eine gemeinsame Ordnerspur. Das Kästchen eines Herstellers oder einer Bibliothek unter **Alle** markiert alles darunter, dabei erhält jeder Library-Ordner eine eigene Ordnerspur. Einzeln markierte Einträge und Gruppen mit nur einem wählbaren Eintrag bleiben ohne Ordner. Die Auswahl bleibt bei einer neuen Suche erhalten. Beim Aufklappen rückt eine Gruppe so weit nach oben, dass ihre Einträge sichtbar sind, höchstens bis an den oberen Rand. Sonst behält sie ihre Position.
3. Unter **Routing** festlegen, wohin die neuen Spuren gehen. Vorgabe ist **Gruppen und Hall je Instrumentenfamilie**. Alternativen sind **Nur Gruppen je Instrumentenfamilie** und **Kein Routing (alles auf Stereo Out)**. Die Wahl gilt bis zum Beenden der App.
4. **Cubase-XML erstellen** oder Strg+Eingabe drücken. Die Datei liegt unter `Dokumente\Composer Atlas\Cubase-Import`. Das geöffnete Template bleibt unverändert.
5. Alternativ übernimmt **Zum Template hinzufügen** die Auswahl als einen rückgängig machbaren Schritt. Hat das Template schon einen Hallkanal für die Gruppe, nutzen ihn auch die neuen Spuren.

Spuren ohne erkannte Instrumentenfamilie gehen auf Stereo Out. Der Dialog oder die Statuszeile nennt ihre Anzahl. Die Erkennung beschreibt der [Cubase-Export](009-cubase-export.md).

Plug-ins werden im Standardzustand übernommen, außer es wurde eine Cubase-Spur zugeordnet. Das erste Auslesen kann je Plug-in bis zu einer halben Minute dauern, danach kommt der Zustand aus dem Katalog. Kontakt-Patches lädt Composer Atlas im Hintergrund in Kontakt und übernimmt den fertigen Zustand. Das dauert beim ersten Mal je Patch etwa 20 bis 40 Sekunden, bei großen Patches über eine Minute. Drei Patches laden gleichzeitig. Danach kommen sie aus dem Katalog, der je Patch um rund 2,5 MB wächst. Lässt sich ein Patch nicht laden, öffnet Kontakt im direkten XML leer und der Dialog weist darauf hin. Im Template gilt dann die bisherige Kontakt-Einrichtung. Ohne Plugin-Atlas-Bericht fehlen die Plug-ins aus dessen Inventar. Der Ordner heißt wie die Gruppe, bei Patches wie ihr Library-Ordner. Im Template steht er in eckigen Klammern vor dem Patch. Jede Gruppe bekommt automatisch eine Farbe aus der Cubase-Palette, einzeln markierte Einträge die Farbe ihrer Bibliotheksgruppe. Das gilt auch für **Instrumentenspur hinzufügen** und Drag-and-drop aus der Patch-Bibliothek. Plug-ins ohne Bibliotheksordner erhalten eine Farbe je Hersteller. Weitere Spuren derselben Gruppe übernehmen im Template deren Farbe. Sind alle Palettenfarben vergeben, wiederholen sie sich.

## Opus-Module

1. Nach dem XML-Import die gewünschten Spuren markieren und **Module → Auswahl als Modul speichern…** wählen. Die `.cmodule`-Datei enthält Spurnamen, Patch-Referenzen, MIDI-Kanäle, Farben, gespeicherte Sends und ihre Einstellungszustände.
2. Im Zieltemplate **Module → Modul einfügen…** wählen. Jedes Einfügen erzeugt eigene Spuren und Opus-Instanzen. Template und Modul können unabhängig gespeichert werden.
3. Für eine neue Modulfassung die gewünschten Spuren aus der Quelle auswählen und beim Speichern dieselbe Moduldatei wählen. Composer Atlas erhöht die Versionsnummer.
4. Im Zieltemplate eine Spur aus der eingefügten Gruppe markieren und **Module → Ausgewähltes Modul aktualisieren…** wählen. Die Vorschau zeigt aktuelle und angebotene Werte. Geerbte Änderungen werden mit der Bestätigung übernommen. Eigene Werte lassen sich einzeln zum Überschreiben markieren. Gesperrte Werte bleiben geschützt. Neue Spuren sind einzeln abwählbar. Aus der Modulfassung entfernte Spuren bleiben im Zieltemplate erhalten.

Der gesamte Import oder Versionswechsel lässt sich in einem Schritt rückgängig machen. Nach **Abbrechen** bleiben die Spuren und der Änderungsverlauf unverändert. Die `.ctemplate`-Datei speichert die Modulzugehörigkeit für spätere Vergleiche. Die referenzierten Opus-Patches müssen auf dem Zielrechner installiert sein.

## Insert-Effekte

1. Eine Spur auswählen und **Routing → Insert-Effekte…** öffnen. Unter **Kanal** stehen die ausgewählte Spur, alle Gruppen und alle Hallkanäle.
2. Einen Effekt nach Name oder Hersteller suchen und mit **Hinzufügen**, Doppelklick oder der Eingabetaste anhängen. Die Liste stammt aus Plugin Atlas.
3. Die Reihenfolge mit **Nach oben** und **Nach unten** ändern. **Auswahl entfernen** oder die Taste Entfernen nimmt einen Effekt heraus.
4. **Änderungen übernehmen** speichert alle Kanäle als einen rückgängig machbaren Schritt.

Die Kette einer Spur ist geerbt, individuell oder gesperrt. Eine gesperrte Kette muss zuerst entsperrt werden. Module und Varianten enthalten die Effekte. Beim Einfügen eines Moduls behält eine schon vorhandene Gruppe ihre Kette.

Neue Effekte stehen im Standardzustand. Eigene Einstellungen kommen nur über den Import eines Cubase-Spurarchivs in das Template. Presets und Bypass lassen sich in Composer Atlas nicht wählen, und eine Kette gilt jeweils für einen Kanal.

Am 27.12.2026 wurden Auswahl, Reihenfolge, Sperren und Entsperren in der deutschen Oberfläche geprüft, größtenteils per Tastatur. In der englischen Oberfläche wurden Anzeige, Hinzufügen und Sperren geprüft. Ohne Effektliste erscheint ein Hinweis, und vorhandene Ketten bleiben sichtbar. Ein Modulupdate mit Effekten wurde nur automatisiert geprüft.

## Produktionsprofile und Varianten

1. Über **Varianten → Neue Variante…** ein Produktionsprofil wählen und die Variante benennen. Der Editor übernimmt die aktuelle Besetzung mit denselben Spur-IDs. Spuren können in den Varianten getrennt bearbeitet werden.
2. In den Spureigenschaften die **Spurrolle** wählen. *Skizzieren* exportiert standardmäßig die Grundbesetzung, *Komponieren* ergänzt die erweiterte Besetzung. *Orchestrieren* und *Mischen* schließen auch Detailspuren ein. *Wenig RAM* exportiert ausschließlich ausdrücklich einbezogene Spuren. Über **Exporteinstellung** lässt sich die Teilnahme individuell festlegen und sperren.
3. Über **Varianten → Stand sichern…** einen benannten Zwischenstand anlegen. Beim Speichern eines Templates mit Varianten wird ein geänderter Stand automatisch in die Historie aufgenommen. Die `.ctemplate`-Datei enthält die aktive Variante, die Besetzung und die gesicherten Stände.
4. Über **Varianten → Varianten und Stände vergleichen…** zwei Stände auswählen. Der Vergleich zeigt Änderungen unter anderem an Spuren, Instanzen, Patch, MIDI-Kanal, Farbe, Send und Exportteilnahme. **Rechten Stand wiederherstellen** sichert den bisherigen Arbeitsstand und übernimmt den ausgewählten Stand. Ein Konflikt mit gesperrten Einstellungen erfordert vorheriges Entsperren.
5. Über **Varianten → Fehlende Spuren in Varianten ergänzen…** neue Spuren an mehrere Varianten weitergeben. Vorhandene Spuren und ihre Einstellungen bleiben erhalten.

Ausgeschlossene Spuren bleiben im Editor sichtbar und fehlen im XML-Spurarchiv. Der Export erzeugt in Cubase keine deaktivierten Instanzen. Gruppen, Hallkanäle und zugeordnete Expression Maps schreibt der Export in die XML-Datei. Die Bedienung steht unter [Cubase-Export](009-cubase-export.md). Zusätzliche Artikulationen werden noch nicht automatisch erzeugt.

## Verifikation

Der automatisierte Fachmodelltest prüft das Anlegen, Bearbeiten, Entsperren, Entfernen, Rückgängigmachen und Wiederholen. Im deutschen Desktopfenster wurde ein installierter Hollywood-Strings-Patch gefunden und eingefügt. Die Spur wurde umbenannt, per Rückgängig auf ihren alten Namen gesetzt, per Tastatur wiederhergestellt und als `.ctemplate` gespeichert. Nach einem Neustart ließ sich die Datei mit dem geänderten Spurnamen wieder öffnen. Beide Designs wurden visuell geprüft. Die englischen Ressourcen sind eingebunden. Der Desktopdurchlauf erfolgte in deutscher UI-Kultur.

Im Modultest wurde eine importierte Opus-Spur als Modul gespeichert und in einem separaten Template eingefügt. Beim Update von Version 1 auf 2 blieb der selbst gewählte Name erhalten. Der MIDI-Kanal folgte der neuen Fassung. Die Farbe wurde einzeln zum Überschreiben gewählt. Abbruch, Rückgängig und Wiederholen wurden im Editor geprüft. Der automatisierte Test deckt zusätzlich die Sperrregeln, eigene Sends und zwei unabhängige Einfügungen ab.

Der Desktopvergleich von *Wenig RAM* und *Komponieren* zeigte die Änderungen an Spurname, MIDI-Kanal und Exportteilnahme. Der Abbruch behielt den Arbeitsstand. Die Wiederherstellung setzte das Profil und die ursprünglichen Spurwerte zurück. Die automatisierten Tests prüfen die Wiederherstellung nach erneutem Öffnen, gesperrte Werte, die Übernahme fehlender Spuren und die Auswahl der exportierten Opus-Spuren.

## Ressourcenbudget und Ladezustände

Über **Ressourcen → Budget einstellen…** lassen sich die Anzahl aktiver Instrumente, die zusätzliche RAM-Reserve und die Warnschwelle festlegen. Windows meldet den aktuell verfügbaren physischen RAM. Ein optionaler RAM-Schätzwert je Instrument dient der Planung. Bei einem Schätzwert von 0 zeigt der Editor **RAM-Schätzung offen** und prüft weiterhin die Instrumentenzahl.

Die Vorschau listet die Spuren auf, die sie zurückstellen würde. Sie berücksichtigt das aktive Produktionsprofil und beginnt mit Detail- vor Ensemble- und Kernspuren. Bei gleicher Priorität beginnt sie am Ende der Spurliste. Sie erhält individuelle und gesperrte Exporteinstellungen. Gemeinsam verwendete Instanzen werden bei der Auswahl zusammen betrachtet. **Abbrechen** verwirft den Vorschlag. **Optimierung übernehmen** ändert den Ladezustand als einen rückgängig machbaren Schritt. **Ausgewählte Instanzen aktivieren** bietet eine gezielte Wiederaktivierung.

Beim Export bleiben zurückgestellte Spuren in Composer Atlas und fehlen im XML-Spurarchiv. Bei einer Budgetüberschreitung kann der Vorschlag auch nur für den Export genutzt werden. Der Arbeitsstand bleibt dabei erhalten, auch beim Abbrechen der Dateiauswahl.

Automatisiert geprüft sind die Budgetrechnung, gemeinsam genutzte Instanzen, individuelle und gesperrte Einstellungen, Abbruch, Rückgängig, Wiederholen, das erneute Öffnen und der Export mit weniger Spuren.

## Retrologue und Hörvorschau

Links unter **Alle Instrumente** nach `Retrologue` suchen. Der Eintrag **Retrologue** öffnet den Standardzustand des installierten Instruments. Einzeln gespeicherte `.vstpreset`-Dateien unter `VST3 Presets/Steinberg Media Technologies/Retrologue` in den persönlichen Dokumenten oder in `ProgramData` werden ebenfalls angeboten. Retrologue benötigt keinen Plugin-Atlas-Scan.

Nach Wahl eines Eintrags **Hörvorschau…** öffnen und auf **Spielbereit** warten. Die Bildschirmtasten halten eine Note bis zum nächsten Klick. Am wählbaren MIDI-Eingang werden Note On, Note Off und das Sustainpedal verarbeitet. **Panic · Alle Noten aus** beendet gehaltene Noten und leert die Audioausgabe. Die Vorschau verwendet das Standard-Audiogerät von Windows.

Der native Vorschauprozess wird aus `native/CMakeLists.txt` mit einem vollständigen Steinberg-VST3-SDK gebaut. Ein Windows-x64-Build mit Ziel **ComposerAtlas.Preview** unter `native/build` wird beim anschließenden WinUI-Build neben die Anwendung kopiert. VST3-Integration basiert auf den [Hosting-Schnittstellen des Steinberg VST3 SDK](https://steinbergmedia.github.io/vst3_dev_portal/pages/Technical%2BDocumentation/API%2BDocumentation/Index.html).

Die installierten VST3-Module von Retrologue und Opus wurden initialisiert und haben je einen stillen Audioblock verarbeitet. Opus hat den Zustand aus dem Phase-6-Testarchiv angenommen. Ein separater Test prüft Notenereignisse, Sustain, Panic und das Weiterspielen nach Panic.

Im manuellen Test klang die Retrologue-Bildschirmtaste C mit der neuen Audiopufferung deutlich besser. Panic beendete den gehaltenen Ton sofort und C war danach wieder spielbar. Die hörbare Opus-Vorschau und der physische MIDI-Eingang stehen noch aus.

## Abnahme

„Automatisiert“ bezeichnet das Testprogramm `ComposerAtlas.Core.Tests`, zuletzt am 27.12.2026 ohne Fehler ausgeführt.

| Kriterium | Stand |
| --- | --- |
| Spuren anlegen, bearbeiten, entfernen, rückgängig machen und wiederholen | Erfüllt, automatisiert und im Desktopfenster |
| Template speichern und nach einem Neustart unverändert öffnen | Erfüllt, automatisiert und im Desktopfenster |
| Modulupdate erhält eigene und gesperrte Werte, Abbruch erhält den Ausgangsstand | Erfüllt, automatisiert und im Desktopfenster |
| Insert-Effekte wählen, ordnen, sperren und entsperren | Erfüllt, automatisiert und im Desktopfenster |
| Varianten vergleichen und wiederherstellen | Erfüllt, automatisiert und im Desktopfenster |
| Ressourcenvorschlag übernehmen, abbrechen und rückgängig machen | Erfüllt, automatisiert |
| Deutsche und englische Texte sind vollständig | Erfüllt, automatisiert |
| Über Composer Atlas zeigt Version, Copyright und Lizenzen und ist per Tastatur bedienbar | Erfüllt, am 28.12.2026 auf Deutsch und Englisch im Desktopfenster |
| Englische Oberfläche ist im Desktopfenster geprüft | Offen |
| Retrologue ist in der Hörvorschau spielbar, Panic beendet den Ton | Erfüllt, manuell mit den Bildschirmtasten |
| Opus ist in der Hörvorschau hörbar | Offen |
| Hörvorschau reagiert auf ein MIDI-Keyboard | Offen |
