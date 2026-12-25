# Testing SnapStack

## Safe default suite

Run on Windows x64 with the .NET 10 SDK.

```powershell
dotnet build SnapStack.slnx -c Release
dotnet run --project tests/SnapStack.Tests -c Release --no-build
```

The test executable returns a nonzero exit code on failure. The default suite draws its own images and uses a uniquely named temporary directory. It does not register a shortcut, read the desktop, change Windows startup settings or use the clipboard.

Coverage includes rectangle direction, clipping, empty and small selections, physical coordinates, scaling, negative monitor origins, exact crop pixels, all six layouts, output dimensions, padding, alignment, transparency, repeated edits, omission styles, opaque covers, annotation pixels, undo, removal, reordering, settings recovery, format round trips, filenames, overwrite protection, memory limits and repeated GDI resource use. Seeded layout checks exercise 1,440 arrangements.

## Optional interactive checks

Use a dedicated test desktop with no private content, close other SnapStack instances and leave the pointer and keyboard alone during each check. Use a new writable destination for the generated files. These are local Windows automation tests. They do not run in CI.

```powershell
$runner = '.\tests\SnapStack.Tests\bin\Release\net10.0-windows\SnapStack.Tests.exe'
$folder = '.\artifacts\interactive'
& $runner --ui-test $folder
& $runner --dialog-test $folder
& $runner --drag-test $folder
```

- **UI** opens the actual WPF views, invokes named controls, writes synthetic client screenshots and starts a fresh process to verify local preferences. It uses isolated settings and releases the shortcut before restarting.
- **Dialogs** drives the native Save As and Open dialogs with generated images. It tests custom PNG and JPEG names, independent reopening, close to tray and the tray menu commands.
- **Drag** moves the physical pointer within test windows, reorders thumbnails, checks Delete and Ctrl+Z, and drops a synthetic file. It aborts if another window obscures a target.

### Clipboard and capture checks

**All commands in this block replace the Windows clipboard with synthetic data.** Save any existing clipboard contents elsewhere before opting in. The capture tests also register Ctrl+Shift+Space, move the pointer and open separate synthetic fixture processes. Use an unobstructed primary monitor at 100% scaling with at least 960 × 600 physical pixels. If Windows denies focus, close the interfering window and retry. Leave Windows security settings unchanged.

```powershell
& $runner --clipboard-test-replace
& $runner --paste-test-replace $folder
& $runner --capture-test-replace $folder
```

The clipboard tests verify registered PNG, alpha, DIB row order, white fallback, lock recovery and timeout, standard Forms/WPF readers and an actual WPF RichTextBox paste. The capture test checks foreground ownership and occlusion before obtaining a bounded 820 × 472 image inside the opaque fixture. It uses the real global hotkey, overlay, screen copy, mouse handling, crop, dock and clipboard path. It compares every pixel with its generated source and verifies cancellation and repeated sessions. The production desktop bounds provider covers the entire virtual desktop.

### Reproduce the demonstration

The following first command also **replaces the system clipboard** and uses the physical pointer. The recording samples the live WPF client trees while the automated test performs real gestures, switches fixtures and pastes into a blank document. It adds captions and uses fixed holds. It is not a continuous recording of the whole desktop.

```powershell
& $runner --record-demo-replace .\artifacts\frames
./scripts/Encode-Demo.ps1 -FrameDirectory .\artifacts\frames -Destination .\artifacts\media
& $runner --examples .\artifacts\examples
```

FFmpeg is optional and used only by the encoding script. No multimedia tools are needed to run SnapStack. Use `./scripts/Build-Icon.ps1` to regenerate the PNG and ICO from the project's original icon geometry.

## Local 1.0.0 results

| Check | Result |
| --- | --- |
| Release build | 0 warnings and 0 errors |
| Deterministic test runner | 47/47 passed. GDI handle count stayed at 3 over 60 synthetic sessions. |
| Real registered shortcut and screen copy | Three fixture processes produced exact 620 × 234, 620 × 136 and 540 × 304 crops. Reverse drag, conflict, Escape, Enter and repeated sessions passed. |
| Editor and dock | All layout controls, swaps and label undo, native thumbnail drag, file drop, keyboard deletion/undo, edits, preview, draft protection, reset, theme and restart passed. |
| Output | PNG alpha, DIB, clipboard contention, WinForms and WPF reads, document paste, native dialogs, PNG and JPEG decoding passed. |
| Packages | Both archives were extracted, checked per file and launched. Duplicate activation and explicit exit passed. The tray menu's Open and Exit commands were invoked programmatically. |
| GitHub Actions | Workflow prepared. No remote run. |

The local test PC ran Windows 11 Pro x64 with 4 GB RAM and one 1366 × 768 display at 100% scaling. Other scales and monitor origins were tested mathematically. UI automation used synthetic fixtures exclusively.

### Manual release checklist

- [ ] On different physical monitors at 100%, 125%, 150% and 200%, check the selection dimensions and all four boundary pixels. Repeat with the secondary display to the left and above the primary.
- [ ] Try a full virtual desktop, monitor disconnect, unusual taskbar placement, keyboard-only navigation and a screen reader.
- [ ] Paste a transparent composition into the destination applications you use. Inspect a saved redacted file at 100%.
- [ ] On a disposable Windows profile, opt into Start with Windows, sign out and back in, then opt out. Verify that no startup entry remains.
- [ ] Try the self-contained ZIP on a clean Windows 11 x64 computer with no .NET installation. Verify the downloaded hash and launch the executable.

The optional startup registry change was deliberately left off on the development computer. Mixed-DPI hardware, full-desktop edge cases, other clipboard clients and the hosted workflow still need independent validation.
