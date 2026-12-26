<p align="center"><img src="assets/logo.png" width="80" alt="SnapStack icon"></p>
<h1 align="center">SnapStack</h1>

### Multiple screenshots. One clean image.

<p align="center">Select parts of different windows and paste one clean image.<br>Windows 11 x64 · C# and WPF · Offline · MIT</p>

[![Windows build and tests](https://github.com/aynsh-vnth/SnapStack/actions/workflows/windows.yml/badge.svg)](https://github.com/aynsh-vnth/SnapStack/actions/workflows/windows.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE) ![Windows 11 x64](https://img.shields.io/badge/platform-Windows%2011%20x64-blue)

[![Download for Windows 11](https://img.shields.io/badge/Download-Windows%2011%20x64-635BCE?style=for-the-badge)](https://github.com/aynsh-vnth/SnapStack/releases/download/v1.0.0/SnapStack-v1.0.0-win-x64.zip)  [Latest release and other downloads](https://github.com/aynsh-vnth/SnapStack/releases/latest)

![SnapStack demonstration](assets/SnapStack-demo.gif)

**Press Ctrl+Shift+Space, drag, switch windows and repeat.** Press Enter in the floating dock to copy the combined image. Paste it wherever you need it.

[Watch a 15-second demo](assets/SnapStack-demo.gif) · [Get started](#get-started) · [Build from source](#build-from-source) · [Privacy](PRIVACY.md)

![SnapStack editor showing the selected code and its error stacked in one image](assets/screenshots/editor.png)

*The running editor with two built-in samples. The [demo](assets/SnapStack-demo.gif) uses an automated capture session with synthetic windows and a real clipboard paste. It has captions and edited timing.*

## Get started

1. **Choose a package.** For most PCs use `SnapStack-v1.0.0-win-x64.zip`. It includes the Windows Desktop runtime. The [build instructions](#build-from-source) also produce a smaller framework-dependent archive for machines with the x64 [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0).
2. **Extract the entire ZIP** to a folder you can write to. Keep all files together. Open `SnapStack.exe`. No installer or administrator account is needed for ordinary use.
3. **Try a local demo** on the welcome screen to explore layouts without taking a screenshot.

These portable builds are unsigned. Windows may display an unknown-publisher warning. Check the source and compare the ZIP with a trusted copy of `SHA256SUMS.txt` using `Get-FileHash -Algorithm SHA256`. Leave Windows security protections enabled.

### Your first capture

| Step | Action |
| --- | --- |
| 1. Select | Press **Ctrl+Shift+Space**, then drag over the area you want. |
| 2. Add | Switch to another app. Use the shortcut again or click **Add** in the dock. |
| 3. Share | With the dock focused, press **Enter**. Paste the result with **Ctrl+V**. |

![Floating dock with two live captures, reorder controls and Finish and copy](assets/screenshots/captured-dock.png)

Drag thumbnails to change their order, or use the arrows. The grip at the left of the dock lets you move it. **Edit** opens the full preview. **Copy image** and **Save as** keep the session open. **Finish** clears it after a successful copy or save. **Discard** clears it without creating a new output.

Double-click the system tray icon to reopen the app. Right-click for Capture, Settings, Help and Exit. If the shortcut is busy, open Settings, focus the shortcut field and press a new combination. Startup with Windows is off by default.

## What you can make

- **A useful bug report.** Select a function and the corresponding console error in two windows. Smart Stack fits the pieces together in reading order. [See the output](assets/examples/code-and-error.png).
- **A before-and-after comparison.** With exactly two regions, choose Compare, edit the labels, swap sides or stack vertically. No stretching is required.
- **A shorter conversation.** Select a region and open Gap Cut. Drag across the rows or columns to omit, adjust the pixel boundaries, review and apply. A dashed line, zigzag or ellipsis marks an internal join. Make omissions clear when sharing.
- **A visual explanation.** Add a screenshot, drag in PNG, JPEG or BMP files, or paste an image in the editor. Use the pencil for a box, arrow or text label. Use **Redact** to cover private details with an opaque colour.

![Sample comparison of two layouts for a share button](assets/examples/compare.png)

![Original sample conversation and a shorter version with a visible omission marker](assets/examples/gap-cut.png)

*These two illustrations are exported compositions made from synthetic images. [View the actual Gap Cut editor](assets/screenshots/gap-cut-editor.png) or [the dark theme](assets/screenshots/editor-dark.png).*

## Layout and export

Smart Stack weighs whitespace and overall shape. Vertical and Horizontal explicitly set the reading direction. Grid aligns cells. Compact looks for a tight set of rows while preserving order. Compare uses two balanced areas.

Adjust padding, spacing, alignment, corner radius, borders and scale. Choose light, dark, transparent, custom hex or the first edited pixel as the background. Native size is the default. PNG preserves transparency. JPEG and legacy clipboard bitmap formats use white behind transparent pixels. The destination chooses which clipboard format it accepts.

## Keyboard controls

| Keys | Where they work |
| --- | --- |
| Ctrl+Shift+Space | Globally starts or continues capture. Customisable. |
| Drag, or arrows → Space → arrows → Enter | Select a rectangle on the overlay. Shift moves the crosshair 10 pixels at a time. |
| Escape | Cancel selection, cancel a draft, leave the region tool or hide the dock. |
| Enter | Finish in the dock. On a focused button, activate the button. |
| Ctrl+Z / Delete | Undo a session change / remove the selected region. |
| Ctrl+Up / Ctrl+Down | Move the selected region earlier / later. |
| Ctrl+O / Ctrl+V | Import files / add a clipboard image in the editor. |
| Ctrl+C / Ctrl+S | Copy the composition / save as PNG or JPEG. |
| F1 | Open help. |

Except for the registered capture shortcut, commands are local to SnapStack. Text fields retain their normal editing shortcuts.

## Privacy and limits

SnapStack captures the visible desktop only when requested. It keeps selected regions, originals and undo data in memory. It does not upload captures, watch your clipboard, record typing, collect analytics or save a history. A hidden session is still active. Use Discard or Exit to clear it. Exported files and clipboard content can outlive the session. [Read the privacy notes](PRIVACY.md).

- Windows 11 x64 is the target. Real multi-monitor and mixed-DPI hardware still need broader testing. Confirm the selected boundaries on your displays before sharing.
- Protected windows, secure desktops, overlays and some accelerated content can be blank or unavailable. Display changes can cancel an active selection.
- Each source can contain up to 16 megapixels. The session holds up to 24 regions and 32 megapixels of originals. Output is limited to 24 megapixels. Each side is capped at 16,384 pixels. Reduce the scale or split a large job.
- Only flattened images are exported. There is no persistent editable project. An unapplied edit must be applied or cancelled before export. Edge trims leave no internal join to mark.
- Compare labels that exceed their available width are shortened. Review the preview at 100% before sharing sensitive material.

## Build from source

Use Windows x64 and a .NET 10 SDK with Windows Desktop support. No third-party application packages are required. The first self-contained publish may download Microsoft runtime packs.

```powershell
dotnet restore SnapStack.slnx
dotnet build SnapStack.slnx -c Release --no-restore
dotnet run --project tests/SnapStack.Tests -c Release --no-build
dotnet run --project src/SnapStack -c Release --no-build
```

For both release ZIPs and checksums, run the following in PowerShell 7 from the repository root. Use a fresh output directory for each build.

```powershell
./scripts/Package.ps1 -Destination ./artifacts/v1
```

The default tests use synthetic fixtures without accessing the screen or clipboard. [Testing instructions](docs/TESTING.md) cover the separate opt-in desktop checks. [Architecture](docs/ARCHITECTURE.md) describes the capture, rendering and clipboard paths.

## Contribute

See [Contributing](CONTRIBUTING.md), [security reporting](SECURITY.md) and the [code of conduct](CODE_OF_CONDUCT.md). Share reproduction steps and synthetic examples only.

[MIT licence](LICENSE) © 2026 SnapStack Contributors. Bundled Microsoft runtime components retain their own notices.
