# DAWproject als Exportweg für Cubase Artist

Cubase Artist importiert keine Spurarchive, unterstützt laut Steinberg aber DAWproject. Der Cubase-Adapter schreibt deshalb für das Ziel Cubase Artist eine `.dawproject`-Datei. Für Cubase Pro bleibt das [XML-Spurarchiv](0005-cubase-spurarchive.md) der Exportweg, weil es Expression Maps, REVerence-Programme und MIDI-Kanäle überträgt.

Nur im DAWproject-Export ersetzt RoomWorks SE das Hall-Plug-in REVerence. Das gewählte Hallprogramm entfällt dort. Beide Wege verwenden dasselbe Template und dieselben gespeicherten Plug-in-Zustände. Ein Setup-Paket für nicht ladbare Instrumente gibt es nur für Cubase Pro. [Versuchsprotokoll](../research/dawproject.md)
