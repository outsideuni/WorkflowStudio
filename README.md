<img src="assets/icon.png" width="96" alt="Workflow Studio Symbol: roter Punkt in weißem Kreis mit rotem Ring">

# Workflow Studio

Bildschirmaufnahme, Screenshots und Scroll-Screenshots für Windows, gesteuert über einen kleinen schwebenden Kreis.

- **Kreis-Overlay:** Klick öffnet die Bedienleiste, Ziehen verschiebt den Kreis, Rechtsklick zeigt das Menü.
- **Scroll-Screenshot:** Bereich aufziehen, Maustaste halten und das Mausrad drehen. Die Seite scrollt mit und wird zu einem langen Bild zusammengesetzt.
- **Aufnahme:** Desktop als MP4 mit Systemton, optionalem Mikrofon und markierten Mausklicks. Tastenkürzel: Strg + Alt + F9.
- **Unsichtbar in Aufnahmen:** Kreis und Bedienleiste erscheinen weder im Video noch im Screenshot.
- **Lokal:** Alle Dateien landen im Downloads-Ordner. Die App stellt keine Internetverbindung her.

Die ausführliche Bedienung steht in [Anleitung.txt](Anleitung.txt).

## Voraussetzungen

- Windows 11 oder Windows 10 ab Version 2004
- .NET Framework 4.8
- Für Videoaufnahmen: [FFmpeg](https://ffmpeg.org/) mit gdigrab, libx264 und libass im PATH oder neben der EXE

## Bauen

Der Compiler ist bei .NET Framework 4.8 schon dabei. Visual Studio ist nicht nötig.

```powershell
powershell -ExecutionPolicy Bypass -File .\Build.ps1
```

Das Ergebnis liegt in `dist\`.

## Aufbau

| Datei | Aufgabe |
| --- | --- |
| `src/Overlay.cs` | Bedienleiste und Ablaufsteuerung |
| `src/Bubble.cs`, `src/RecordIcon.cs` | Schwebender Kreis und Symbol |
| `src/SelectionWindow.cs` | Bereichsauswahl |
| `src/ScrollSession.cs`, `src/ScrollStitch.cs` | Scrollen verfolgen und Bilder zusammensetzen |
| `src/ScrollCapture.cs`, `src/SelectionFrame.cs` | Leiste und Rahmen beim Scroll-Screenshot |
| `src/Recording.cs`, `src/AudioTrack.cs` | Video und Ton |

## Fremde Bestandteile

[NAudio](https://github.com/naudio/NAudio) 2.2.1 liegt in `lib/` und steht unter der MIT-Lizenz, siehe [lib/NAudio-LICENSE.txt](lib/NAudio-LICENSE.txt).
