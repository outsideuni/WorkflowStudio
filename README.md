<img src="assets/icon.png" width="96" alt="Workflow Studio Overlay App icon: a grey camera inside a white circle with a grey ring">

# Workflow Studio Overlay App

Make screenshots and paste them into chat in seconds! Created while troubleshooting to enhance speed and productivity. make screenshots of a certain part of your display, add drawings or text (optional) and paste it to your workstation. [Download here](https://github.com/outsideuni/WorkflowStudio/releases/latest). Demo video uses own Whiteboard app.

[<img src="docs/workflow-studio-overlay-demo.gif" width="800" alt="Demo: a part of the screen is copied, marked with Quick Draw and pasted into a whiteboard">](https://cdn.jsdelivr.net/gh/outsideuni/WorkflowStudio@ed7f0f9f516fb56f3793b9ac882cd31b0f12859f/docs/workflow-studio-overlay-demo.mp4)

**[▶ Watch the demo video with sound](https://cdn.jsdelivr.net/gh/outsideuni/WorkflowStudio@ed7f0f9f516fb56f3793b9ac882cd31b0f12859f/docs/workflow-studio-overlay-demo.mp4)** (51 seconds)

For Windows 11 and Windows 10 (version 2004 or later), and as an [APK for Android 10 or later](#android).

<img src="docs/overlay.png" width="640" alt="The floating circle turning into its control panel">

## Features

- **Floating circle:** click it and the panel opens to the lower right, with the icon in its upper left corner. Drag it anywhere, right-click it for the menu.
- **Quick Draw:** draw on the screen with a pen, arrows and text to explain something, also while you record.
- **Your own shortcuts:** choose the keys for recording, screenshots and Quick Draw.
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

## Quick Draw

<img src="docs/quick-draw.png" width="640" alt="A red circle, an arrow and the text Use port 443 on the screen, with the Quick Draw toolbar above">

Choose **Text** (the **T**), click where the text should go and type. `Enter` finishes it, `Shift` + `Enter` starts a new line. Click a text to change it, or drag it to move it.

The drawing shows up in recordings and screenshots, the toolbar doesn't. Choose **Mouse** to use the programs below while the drawing stays. `Esc` ends Quick Draw.

## Quick start

1. Download the ZIP from the [latest release](https://github.com/outsideuni/WorkflowStudio/releases/latest) and extract it.
2. Run `WorkflowStudio.exe`. The circle appears in the top right corner of your screen.
3. Only for screen recording: install [FFmpeg](https://ffmpeg.org/download.html) and add it to your PATH, or put `ffmpeg.exe` next to `WorkflowStudio.exe`.

> [!NOTE]
> The EXE is not code-signed yet, so Windows SmartScreen may warn you the first time you start it.

## Android

The same floating circle for your phone: screenshots of a selected area, scrolling screenshots, screen recording and Quick Draw with pen, arrows and text.

1. Download `WorkflowStudio-….apk` from the [latest release](https://github.com/outsideuni/WorkflowStudio/releases/latest) on your phone and open it. Android asks you to allow installing apps from your browser.
2. Allow the app to display over other apps, then tap the circle.
3. Optional: turn on its accessibility service, and Android no longer asks before every screenshot (Android 11 or later). The service doesn't read any content from other apps.

The app has no internet permission. Everything stays on your phone.

> [!NOTE]
> The Android version is new, and version 1.4.0 has not been tested on a phone yet. If something doesn't work, please [open an issue](https://github.com/outsideuni/WorkflowStudio/issues).

## Using the panel

| Button | What it does |
| --- | --- |
| **Change** | Sets a new shortcut for the function selected next to it. Press the keys you want, `Del` to remove the shortcut or `Esc` to cancel. |
| **Record** | Starts recording the whole desktop. Click **Stop** to finish. `Ctrl` + `Alt` + `F9` does both, unless you change it. |
| **Record microphone with system audio** | Adds your microphone to the recording |
| **Copy** | Copies the selected area to the clipboard |
| **Save as PNG** | Saves the selected area to your Downloads folder |
| **Quick Draw** | Lets you draw and write on the whole screen |
| **Scrolling screenshot** | Takes a long screenshot and lets you keep scrolling before you copy or save it |
| **Downloads** | Opens your Downloads folder |
| **Quit** | Ends the app. A click on the icon or `Esc` only closes the panel. |

Holding the mouse button and scrolling also works with **Copy** and **Save as PNG**. Press `Esc` to cancel a selection.

For more details, see the [manual](Manual.txt).

## Requirements on Windows

- Windows 11, or Windows 10 version 2004 or later
- .NET Framework 4.8
- For screen recording only: FFmpeg with gdigrab, libx264 and libass

## Build from source

This repository contains the Windows version.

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
| `src/Overlay.cs` | Buttons of the panel and main flow |
| `src/Bubble.cs`, `src/RecordIcon.cs` | Floating circle, its animation and the icon |
| `src/Theme.cs` | Colors and controls |
| `src/Shortcuts.cs` | Keyboard shortcuts |
| `src/QuickDraw.cs`, `src/DrawingCanvas.cs`, `src/DrawingBar.cs`, `src/TextInput.cs` | Drawing and writing on the screen |
| `src/Screenshot.cs`, `src/SelectionWindow.cs` | Screenshots and area selection |
| `src/ScrollSession.cs`, `src/ScrollStitch.cs` | Follow the scrolling and stitch the images |
| `src/ScrollCapture.cs`, `src/SelectionFrame.cs` | Toolbar and frame for scrolling screenshots |
| `src/Recording.cs`, `src/AudioTrack.cs` | Video and audio |
| `src/Native.cs` | Windows API calls |

</details>

## Third-party software

[NAudio](https://github.com/naudio/NAudio) 2.2.1 is included in `lib/`, embedded into the EXE and licensed under the MIT License. See [lib/NAudio-LICENSE.txt](lib/NAudio-LICENSE.txt).
