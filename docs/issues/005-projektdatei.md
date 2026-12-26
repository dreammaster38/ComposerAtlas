# 005 – Ersten Speichertest für Composer Atlas umsetzen

**Stand** Abgeschlossen. Der automatisierte Speichertest hat die Abnahmekriterien erfüllt.

## Voraussetzung

Auswertung von Phase 0

## Umsetzung

Ein kleines .NET-Fachmodell mit zwei Spuren, gemeinsamer Instanz, verschiedenen MIDI-Kanälen, einem individuellen Send und einer gesperrten Farbe aufbauen. Als versionierte .ctemplate-Datei speichern und ohne lokalen Katalog erneut öffnen.

## Abnahme

Ein automatisierter Vergleich bestätigt identische Zuordnungen, Werte und Sperren. Eine fehlende Bibliothek bleibt als auflösbarer Verweis erhalten.

## Prüfergebnis

Das Testprogramm speichert zwei Spuren mit derselben Opus-Instanz auf den MIDI-Kanälen 1 und 2. Nach dem Öffnen vergleicht es beide Spuren einschließlich Patch-Verweisen, individuellem Send, gesperrter Farbe und geerbter Farbe mit den Ausgangsdaten. Anschließend speichert es ohne Katalog erneut. Der Bibliotheksverweis lässt sich danach einer neuen Zuordnung zuweisen und der relative Patch-Pfad bleibt erhalten.

Aus dem Ordner `Cubase` mit dem .NET 11 SDK ausführen.

```powershell
dotnet run --project tests/ComposerAtlas.Core.Tests/ComposerAtlas.Core.Tests.csproj
```

Der Speichertest benötigt weder Plugin Atlas noch Cubase noch eine installierte Bibliothek. Das gemeinsame Testprogramm prüft inzwischen auch den SQLite-Katalog anhand temporärer Testdaten.

[Architektur](../../ARCHITECTURE.md) · [Anforderungen](../../PRD.md)
