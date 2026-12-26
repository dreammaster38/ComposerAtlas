# Windows-Anwendung mit portablen Template-Dateien

Wie Plugin Atlas verwendet der Generator C# und .NET mit WinUI 3 und MVVM. Damit ist die Oberfläche auf Windows ausgerichtet. Die [Anbindung an Plugin Atlas](0001-eigenstaendige-anwendung.md) ist optional. Austauschbare Adapter übernehmen die Herstellerintegration und den Cubase-Export.

Der lokale Katalog liegt in SQLite. Templates erhalten ein eigenes lesbares, versioniertes JSON-Format mit der Endung `.ctemplate`, damit sie unabhängig von der lokalen Katalogdatenbank ausgetauscht werden können.
