# 002 – Zwei Violinen-Patches erfassen

**Stand** Abgenommen als lesender PowerShell-Prototyp. Die spätere Oberfläche ist in der Roadmap eingeplant.

## Voraussetzung

Zugriff auf Opus und Hollywood Strings Diamond

## Umsetzung

Eine minimale Auswahl für die lokal erkannten ersten Violinen bereitstellen. Zwei unterschiedliche Patches anhand ihres relativen Pfads unterscheiden. Einen fehlenden Bibliotheksordner als Fehlerfall prüfen.

## Abnahme

Beide Einträge sind eindeutig auswählbar. Bei fehlender Bibliothek erscheint eine nachvollziehbare Meldung. Die Auswahl verändert keine Bibliotheksdatei.

## Aufruf aus dem Ordner Cubase

```powershell
& ./tools/Get-OpusViolinPatches.ps1 | Out-GridView -PassThru
```

Die Ausgabe enthält pro Patch den Namen und einen eindeutigen relativen Pfad. Für Skripte oder Terminals ohne grafische Auswahl kann direkt nach `RelativePath` gefiltert werden. Der Parameter `-LibraryRoot` akzeptiert den Pfad zur Installation von EW Hollywood Strings Diamond.

[Prüfablauf](../opus-praxistest.md) · [Versuchsprotokoll](../research/opus.md)
