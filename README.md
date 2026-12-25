<img src="assets/icon.png" width="96" alt="Workflow Studio icon: a grey camera inside a white circle with a grey ring">

# Workflow Studio

Screenshots, scrolling screenshots and screen recording for Windows, all from one small floating circle.

**[⬇ Download the latest version](https://github.com/outsideuni/WorkflowStudio/releases/latest)** · Windows 10 (2004 or later) and Windows 11

<img src="docs/overlay.png" width="560" alt="The floating circle with its control panel open">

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

Leave fixed headers and the scroll bar outside your selection. If the app reports no clear overlap, scroll back a little and continue in smaller steps.

## Quick start

1. Download the ZIP from the [latest release](https://github.com/outsideuni/WorkflowStudio/releases/latest) and extract it.
2. Run `WorkflowStudio.exe`. The circle appears in the top right corner of your screen.
3. Only for screen recording: install [FFmpeg](https://ffmpeg.org/download.html) and add it to your PATH, or put `ffmpeg.exe` next to `WorkflowStudio.exe`.

> [!NOTE]
> The EXE is not code-signed yet, so Windows SmartScreen may warn you the first time you start it.

## Using the panel

| Button | What it does |
| --- | --- |
| **Record** | Starts recording the whole desktop. Click **Stop** to finish. `Ctrl` + `Alt` + `F9` does both. |
| **Record microphone with system audio** | Adds your microphone to the recording |
| **Copy** | Copies the selected area to the clipboard |
| **Save as PNG** | Saves the selected area to your Downloads folder |
| **Scrolling screenshot** | Takes a long screenshot and lets you keep scrolling before you copy or save it |
| **Downloads** | Opens your Downloads folder |
| **Quit** | Ends the app. The X only closes the panel. |

Holding the mouse button and scrolling also works with **Copy** and **Save as PNG**. Press `Esc` to cancel a selection.

For more details, see the [manual](Manual.txt).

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
| `src/Program.cs` | Entry point, loads the embedded libraries |
| `src/Overlay.cs` | Control panel and main flow |
| `src/Bubble.cs`, `src/RecordIcon.cs` | Floating circle and icon |
| `src/Screenshot.cs`, `src/SelectionWindow.cs` | Screenshots and area selection |
| `src/ScrollSession.cs`, `src/ScrollStitch.cs` | Follow the scrolling and stitch the images |
| `src/ScrollCapture.cs`, `src/SelectionFrame.cs` | Toolbar and frame for scrolling screenshots |
| `src/Recording.cs`, `src/AudioTrack.cs` | Video and audio |
| `src/Native.cs` | Windows API calls |

</details>

## Third-party software

[NAudio](https://github.com/naudio/NAudio) 2.2.1 is included in `lib/`, embedded into the EXE and licensed under the MIT License. See [lib/NAudio-LICENSE.txt](lib/NAudio-LICENSE.txt).
