# 007 – Opus-Katalog, Favoriten und eigene Einträge speichern

**Stand** Abgeschlossen. Katalog, Favoriten und eigene Einträge wurden über getrennte Programmstarts ohne Plugin Atlas geprüft.

Composer Atlas speichert den Katalog standardmäßig in `%LOCALAPPDATA%\ComposerAtlas\catalog.sqlite3`. Mit `--database <Pfad>` kann eine andere Datenbank geöffnet werden. Der erste Aufruf erfasst die installierten Opus-Patches. `--refresh` aktualisiert die Einträge. Eigene Einträge und Favoriten bleiben beim Aktualisieren erhalten. Fehlt bei der Aktualisierung die Datei eines erfassten Patches, bleibt der Eintrag mit dem Hinweis `[missing]` erhalten.

Die Tabellen `eastwest_libraries` und `eastwest_patches` enthalten alle Bibliotheken. Beim ersten Öffnen einer Datenbank bis Version 1.1.1 übernimmt Composer Atlas Favoriten und eigene Einträge aus `opus_patches` und sucht die Bibliotheken neu. Die alten Tabellen bleiben unverändert.

## Favoriten und eigene Einträge

Die folgenden Befehle laufen aus dem Projektordner. Verwende für einen Favoriten den relativen Pfad aus den Suchergebnissen.

```powershell
dotnet run --project src/ComposerAtlas.Cli -- catalog --favorite '1st Violins/02 Short/1st Violins Stac RRx14.oib' --favorites
dotnet run --project src/ComposerAtlas.Cli -- catalog --add 'Eigener Übergang' 'Eigene/Uebergang.oib' --search 'Eigener Übergang'
dotnet run --project src/ComposerAtlas.Cli -- catalog --favorites
```

`--unfavorite <Pfad>` entfernt die Markierung. `--add` mit dem Pfad eines eigenen Eintrags ändert dessen Anzeigenamen. Der Pfad ist relativ zum Instrumentenordner der Bibliothek. Ohne `--library` gehört ein eigener Eintrag zu Hollywood Strings Diamond. Gibt es einen Favoritenpfad in mehreren Bibliotheken, verlangt der Befehl `--library <Name>`. Eigene Einträge sind Verweise und können auch für später bereitgestellte Dateien erfasst werden. Der Befehl erzeugt keine Patch-Datei. In der JSON-Ausgabe hat ein eigener, ungeprüfter Eintrag den Verfügbarkeitswert `null`.

## Geprüfter Umfang

- 751 native Einträge wurden aus der installierten Bibliothek in einer SQLite-Testdatenbank gespeichert.
- Nach getrennten Programmstarts waren ein importierter Favorit und ein eigener Favorit vorhanden. Der Katalog enthielt 752 Einträge. Die Programmaufrufe verwendeten keinen Plugin-Atlas-Report.
- Der automatisierte Test prüft zusätzlich, dass die Aktualisierung eigene Einträge und Favoriten bewahrt und das Entfernen einer Markierung einen Neustart überdauert.

## Importierte VST3-Presets

Nach **XML importieren…** eine Spur mit übernommenem VST3-Zustand auswählen. In den Spureigenschaften **VST3-Preset im Katalog speichern…** wählen, einen Namen angeben und speichern. Unter **Eigene VST3-Presets** lassen sich die Einträge anhand des Preset- oder Plug-in-Namens suchen. Die Datenbank speichert den Zustand und den MIDI-Kanal des Instruments. Die Quell-XML wird beim späteren Hinzufügen nicht mehr benötigt.

**Preset entfernen…** oder Entf löscht die ausgewählten eigenen Presets nach einer Rückfrage aus dem Katalog. Zuordnungen von Cubase-Spurarchiven, die sie verwenden, werden dabei gelöst. Vorhandene Templates behalten ihren Zustand.

Mit **Neu** ein leeres Template öffnen. Jedes Hinzufügen eines gespeicherten Presets erzeugt eine eigene Instanz. Weitere Spuren können anschließend aus dem Opus-Katalog ergänzt werden. Der gespeicherte Zustand wird beim Einfügen in das Template übernommen. Für die spätere Wiedergabe in Cubase müssen das Plug-in und etwaige benötigte Bibliotheken installiert sein.

Wiederholtes Speichern derselben Aufnahme unter demselben Namen und MIDI-Kanal verwendet den bestehenden Eintrag. Geänderte Aufnahmen bleiben als separate Einträge erhalten. Ein automatisierter Test prüft die Suche nach erneutem Öffnen der Datenbank, die unveränderte Opus-Suche, unabhängige Instanzen und den gemeinsamen XML-Export ohne Quellarchiv.

## Suchordner

Unter **Einstellungen → Bibliotheken suchen** lassen sich mehrere Ordner hinzufügen. Jeder wird nach EastWest-, Kontakt- und Spitfire-Bibliotheken sowie Retrologue-Presets durchsucht. Eine Herstellerauswahl gibt es nicht:

- **EastWest:** Eine Bibliothek ist der Ordner über `… Instruments` mit `.oib`- oder `.ewi`-Dateien.
- **Kontakt:** Eine Bibliothek ist der Ordner über `Instruments`. Lose `.nki`-Dateien gehören zum ersten Unterordner oder zum Suchordner selbst.
- **Spitfire Audio und Retrologue:** Die Kennung des Plug-ins in der `.nksf`- oder `.vstpreset`-Datei entscheidet.

**Unterordner durchsuchen** gilt je Ordner und ist anfangs eingeschaltet. Ausgeschaltet findet die Suche nur Dateien direkt im Ordner oder die Bibliothek, die der Ordner selbst ist. Deren Instrumentenordner gehört dazu.

Ordner, deren Name auf `Samples` endet, werden ausgelassen. In einer erkannten Bibliothek liest die Suche nur den Instrumentenordner. Das Ergebnis bleibt bis zum Neustart oder bis **Aktualisieren** erhalten. Wird ein Ordner entfernt, verschwinden seine EastWest-Patches aus dem Katalog. Favoriten bleiben als fehlend erhalten.

Die Suche läuft im Hintergrund weiter, wenn die Einstellungen verlassen werden. Dauert sie länger als eine halbe Sekunde, zeigt sie eine Leiste am unteren Rand jeder Seite. **Abbrechen** beendet alle laufenden Suchen. Antwortet ein Laufwerk nicht, wartet der Abbruch auf dessen Antwort. Danach gilt weiter das Ergebnis der letzten vollständigen Suche. EastWest-Bibliotheken eines entfernten Ordners bleiben nur, wenn die EastWest-Konfiguration oder ein anderer Suchordner sie enthält. Den Rest gleicht **Aktualisieren** ab.

**Bibliotheken auch über die Windows-Registry suchen** ist anfangs eingeschaltet. Ausgeschaltet liest Composer Atlas keine Einträge der Installer. `LibraryFolders.json` und die in Kontakt hinzugefügten Ordner gelten weiter. Eine nur im Suchordner gefundene Kontakt-Bibliothek heißt wie ihr Ordner. Weicht er vom registrierten Namen ab, finden Spuren vorhandener Templates ihre Patches erst wieder mit eingeschalteter Registry-Suche.

## Kontakt und Plugin Atlas

Plugin Atlas veröffentlicht nach einer Ordneranalyse die gefundenen VST3-Instrumente und VST3-Effekte im versionierten, lokalen Inventar `%LOCALAPPDATA%/PluginAtlas/instrument-inventory.json`. Composer Atlas liest dieses Inventar unter **Plugin Atlas · VST3** und aktualisiert die Ansicht nach einem Wechsel zurück zu Composer Atlas oder mit **Aktualisieren**. Sampler werden als VST3-Instrumente geführt. Welche Bibliotheks-Patches darin verfügbar sind, liefert jeweils der Bibliotheksadapter.

Composer Atlas liest die `.nki`-Instrumente aller Kontakt-Bibliotheken. Registrierte Bibliotheken stehen in der Windows-Registry unter `HKLM\SOFTWARE\Native Instruments`. In Kontakt 8 hinzugefügte Ordner stehen in `%LOCALAPPDATA%\Native Instruments\Kontakt 8\user_config.db3`, die nur gelesen wird. Ordner, die Kontakt nicht kennt, lassen sich als [Suchordner](#suchordner) hinzufügen. Snapshots (`.nksn`) und Multis (`.nkm`) werden nicht aufgelistet. Nucleus behält seine bisherige Kennung in Templates und gespeicherten Zuständen. **Alle Instrumente** durchsucht das Plugin-Atlas-Inventar, die Kontakt-Bibliotheken, die Spitfire-Presets, die EastWest-Bibliotheken, Retrologue und eigene VST3-Presets gemeinsam. Mehrere Einträge mit Strg oder Umschalt markieren und über **Spuren hinzufügen** übernehmen oder zusammen in die Spurliste ziehen. Eine Aktion **Rückgängig** entfernt die gesamte Hinzufügung.

Von Spitfire Audio liest Composer Atlas die NKS-Presets (`.nksf`) von BBC Symphony Orchestra, Appassionata Strings, Symphonic Motions, Originals Cinematic Pads und Originals Epic Choir. Die Ordner stehen ebenfalls unter `HKLM\SOFTWARE\Native Instruments`. Die eigenen Formate der Player (`.zpreset`, `.zmulti`) sind verschlüsselt. Impressionism liefert nur diese und bleibt deshalb ein Eintrag aus Plugin Atlas.

Einträge mit **Bereit für XML-Export** verwenden einen zuvor zugeordneten Cubase-Spurzustand. Zur einmaligen Zuordnung die gewünschten VST3-Instrumente oder Nucleus-Patches auswählen und **Cubase-Spurarchiv zuordnen…** wählen. Gibt es mehrere Spuren für dieselbe VST3-Klasse, müssen die Spurnamen im Archiv den Katalognamen entsprechen. Die Zuordnung wird vor dem Speichern angezeigt und gilt für künftig eingefügte Spuren. Einträge mit **Wird beim Export geladen** brauchen keine Zuordnung. Der [Cubase-Export](009-cubase-export.md) lädt Plug-ins im Standardzustand und Nucleus-Patches fertig in Kontakt.

Kann Kontakt einen Patch nicht automatisch laden, erzeugt der Cubase-Export ein Setup-Paket mit einem Lua-Skript je Kontakt-Instanz. Die Skripte laden jeweils bis zu 16 Patches auf den angegebenen Kanälen. `Cubase-Setup.txt` enthält die Zuordnung für die MIDI-Spuren. Das Lua-Skript ist für eine leere Instanz vorgesehen und verwendet die dokumentierte Kontakt-API. [Native Instruments](https://docs.native-instruments.com/online-guides/kontakt-api-reference-manual/en/introduction-and-setup)
