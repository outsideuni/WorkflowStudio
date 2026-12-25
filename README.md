<img src="assets/icon.png" width="96" alt="Workflow Studio icon: a red dot inside a white circle with a red ring">

# Workflow Studio

Screenshots, scrolling screenshots and screen recording for Windows, all from one small floating circle.

**[⬇ Download the latest version](https://github.com/outsideuni/WorkflowStudio/releases/latest)** · Windows 10 (2004 or later) and Windows 11

![The floating circle with its control panel open on top of a web page](docs/overlay.png)

## Features

- **Floating circle:** click it to open the panel, drag it anywhere, right-click it for the menu.
- **Scrolling screenshot:** select an area, keep the mouse button held and turn the wheel. The page scrolls along and becomes one long image.
- **Screenshot:** select an area, then copy it or save it as a PNG.
- **Screen recording:** MP4 at 30 fps with system audio, optional microphone and highlighted mouse clicks.
- **Stays out of the picture:** the circle and the panel never show up in your recordings or screenshots.
- **Local only:** everything is saved to your Downloads folder. The app makes no internet connection.

## Scrolling screenshots

| 1. Select, hold and scroll | 2. Get one long image |
| :---: | :---: |
| <img src="docs/selection.png" width="520" alt="Selected area on a dimmed screen, with its size shown in the corner"> | <img src="docs/scrolling-screenshot.png" width="260" alt="The complete page as one long image"> |

Leave fixed headers and the scroll bar outside your selection. If the app reports that sections don't overlap, scroll back a little and continue in smaller steps.

## Quick start

1. Download the ZIP from the [latest release](https://github.com/outsideuni/WorkflowStudio/releases/latest) and extract the **whole folder**. The two NAudio DLLs have to stay next to the EXE.
2. Run `WorkflowStudio.exe`. The circle appears in the top right corner of your screen.
3. Only for screen recording: install [FFmpeg](https://ffmpeg.org/download.html) and add it to your PATH, or put `ffmpeg.exe` next to `WorkflowStudio.exe`.

> [!NOTE]
> The EXE is not code-signed yet, so Windows SmartScreen may warn you the first time you start it.

## Using the panel

The interface is currently in German. This is what the buttons do:

| Button | What it does |
| --- | --- |
| **Aufnehmen** | Starts recording the whole desktop. Click **Stopp** to finish. `Ctrl` + `Alt` + `F9` does both. |
| **Mikrofon zusätzlich zum Systemton** | Records your microphone as well as the system audio |
| **Kopieren** | Copies the selected area to the clipboard |
| **PNG in Downloads** | Saves the selected area as a PNG |
| **Scroll-Screenshot** | Takes a long screenshot and lets you keep scrolling before you copy or save it |
| **Downloads** | Opens your Downloads folder |
| **Beenden** | Quits the app. The X only closes the panel. |

Holding the mouse button and scrolling also works with **Kopieren** and **PNG in Downloads**. Press `Esc` to cancel a selection.

The full manual is available in German: [Anleitung.txt](Anleitung.txt).

## Requirements

- Windows 11, or Windows 10 version 2004 or later
- .NET Framework 4.8
- For screen recording only: FFmpeg with gdigrab, libx264 and libass

## Build from source

You don't need Visual Studio. The build uses the C# compiler that comes with .NET Framework 4.8.

```powershell
powershell -ExecutionPolicy Bypass -File .\Build.ps1
```

The result is in `dist\`.

<details>
<summary>Source files</summary>

| File | Purpose |
| --- | --- |
| `src/Overlay.cs` | Control panel and main flow |
| `src/Bubble.cs`, `src/RecordIcon.cs` | Floating circle and icon |
| `src/Screenshot.cs`, `src/SelectionWindow.cs` | Screenshots and area selection |
| `src/ScrollSession.cs`, `src/ScrollStitch.cs` | Follow the scrolling and stitch the images |
| `src/ScrollCapture.cs`, `src/SelectionFrame.cs` | Toolbar and frame for scrolling screenshots |
| `src/Recording.cs`, `src/AudioTrack.cs` | Video and audio |
| `src/Native.cs` | Windows API calls |

</details>

## Third-party software

[NAudio](https://github.com/naudio/NAudio) 2.2.1 is included in `lib/` under the MIT License. See [lib/NAudio-LICENSE.txt](lib/NAudio-LICENSE.txt).
