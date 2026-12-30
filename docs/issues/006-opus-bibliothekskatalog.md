# 006 – EastWest-Bibliotheken durchsuchen

Der Katalog liest alle Bibliotheken aus den Ordnern der EastWest-Konfiguration `LibraryFolders.json`. Dazu kommen die Bibliotheken aus den [Suchordnern](007-katalog-speichern.md#suchordner) der Einstellungen. Nicht verbundene Laufwerke werden übergangen. Ein expliziter Bibliothekspfad unterstützt abweichende Installationen. Die Suche gleicht Wörter ohne Beachtung der Groß- und Kleinschreibung mit den relativen Pfaden der nativen Opus-Patches ab. So lassen sich Patchnamen und Ordner wie `1st Violins` kombinieren. Auch der Bibliotheksname wird durchsucht. Die relativen Pfade beginnen im Instrumentenordner der Bibliothek, etwa `Hollywood Strings Opus Instruments`, und entsprechen den Patch-Verweisen in `.ctemplate`. Gleiche Pfade in zwei Bibliotheken bleiben getrennte Einträge.

Der Katalog listet einzelne `.oib`-Instrumente. Enthält eine Bibliothek keine, listet er ihre älteren PLAY-Instrumente (`.ewi`), etwa bei Stormdrum, Ra und Silk. Opus-Performances (`.opb`) sind ausgenommen, deshalb fehlen Hollywood Orchestrator und Hollywood Fantasy Orchestrator. Es werden Dateinamen und Verzeichnisse gelesen. Der Katalog lädt die Patches nicht zur Wiedergabe.

## Ohne Plugin Atlas

Im Projektordner ausführen. Ohne Suchbegriff gibt der Befehl alle Einträge aus.

```powershell
dotnet run --project src/ComposerAtlas.Cli -- catalog --search '1st violins RRx14'
```

Mit `--library-root` kann ein einzelner Bibliotheksordner wie `EW Stormdrum 3` direkt angegeben werden. `--library 'Stormdrum 3'` begrenzt die Ausgabe auf eine Bibliothek. `--json` liefert die Suchergebnisse einschließlich der relativen Patch-Verweise als JSON. Die lokale Opus-Erkennung sucht das Modul im Windows-Standardordner für VST3.

## Mit Plugin Atlas

Für eine lokale Installation den Plugin-Atlas-Scanner mit dem Opus-Modul aufrufen. Der Pfad im Beispiel gilt für den Scanner aus dem gemeinsamen Workspace nach dem nativen Build.

```powershell
$opus = Join-Path ([Environment]::GetFolderPath('CommonProgramFiles')) 'VST3\Opus.vst3'
$report = Join-Path (Get-Location) 'opus-plugin-atlas.json'
& ../VST/PluginManager/src/PluginAtlas.App/Native/PluginAtlas.Scanner.Native.exe --plugin $opus --output $report
dotnet run --project src/ComposerAtlas.Cli -- catalog --plugin-atlas-report $report --search '1st violins RRx14'
```

Der Report liefert die VST3-Klassen-ID und Version. Die Patch-Liste stammt weiterhin aus der EastWest-Bibliothek. Bei fehlendem oder ungültigem Report fällt der Befehl mit einer Meldung auf die lokale Erkennung zurück.

Der lokale Scanner meldete Opus 1.6.7. Composer Atlas erkannte den Bericht als Quelle und fand damit bei der Suche nach `18V Marc Sus LITE` einen Treffer in 751 Einträgen aus Hollywood Strings Diamond.

## Tests

```powershell
dotnet run --project tests/ComposerAtlas.Core.Tests/ComposerAtlas.Core.Tests.csproj
```

Der Test prüft Bibliothekserkennung, Suche, portable Patch-Verweise, das Weglassen von Performances und das Plugin-Atlas-Reportformat mit einer Testdatei.

In der lokalen Installation wurden 751 native Patches gefunden. Die Suche nach `1st violins RRx14` lieferte in beiden Modi dieselben drei Treffer. Für den Plugin-Atlas-Modus kam ein Testreport zum Einsatz. Im Live-Versuch mit dem nativen Scanner lag innerhalb von 15 Sekunden kein Report vor. Der Rückfall auf die lokale Erkennung bei fehlendem Report wurde geprüft.

Die Suche verwendet jetzt die [SQLite-Datenbank mit Favoriten und eigenen Einträgen](007-katalog-speichern.md). Beim ersten Aufruf wird die Bibliothek erfasst. Weitere Aufrufe lesen den gespeicherten Katalog. Änderungen an der Bibliothek übernimmt `--refresh`.
