# Privacy in SnapStack

SnapStack has no accounts, telemetry, analytics, network client or background screen recorder. It never needs a camera or microphone. Windows registers one capture shortcut. All other application commands run in a focused SnapStack window.

## What stays in memory

When you request a capture, the visible virtual desktop is copied once into a temporary bitmap. SnapStack hides its visible controls before capturing. The overlay uses this frozen image, then keeps only the selected crop and releases the desktop bitmap. A cancelled selection adds nothing.

The active session includes each original, the current edits, previews and up to 64 undo steps. Removal can be undone, so removed originals may remain in memory until undo history is evicted. Hiding the dock or closing to the tray keeps the session. **Discard**, successful **Finish** and **Exit** release the session. Memory disposal does not guarantee forensic erasure from the operating system's memory, paging or diagnostics.

## What can leave the app

- **Copy image** or **Finish & copy** places a flattened PNG and a white-backed bitmap on the Windows clipboard. SnapStack asks Windows to exclude the item from clipboard history and cloud sync. Other applications may still access clipboard contents. Discarding a session does not erase the clipboard.
- **Save as** and **Finish & save** write a flattened PNG or JPEG to your chosen location. An existing file requires confirmation. A temporary file in that folder is used to complete the write. A crash or power loss can leave an incomplete temporary file.
- File selection and drag and drop can read paths that you choose, including network or synchronised folders managed by Windows. SnapStack does not initiate an upload.

## Redaction and editing

Use **Redact** for private information. Choose a solid colour, cover the entire sensitive area with a margin and click Apply. Check the composition at 100% or reopen the saved PNG. The renderer writes opaque replacement pixels into the image before composing and encoding a fresh result. It does not copy source metadata or editable layers into that result.

The original remains available within the active session for undo and reset. An imported source file is unchanged. Outlines, arrows and labels are annotations. Gap Cut omits a strip and marks internal joins. Describe important edits when context matters.

## Local preferences and removal

Preferences are stored in `%LOCALAPPDATA%\SnapStack\settings.json`. An unreadable file can be retained as `settings.json.invalid` when new settings are saved. These files contain preferences, not captures or a list of source files.

The optional startup control adds a per-user `SnapStack` entry under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` pointing to this executable with `--tray`. Turn it off before moving or removing the folder. Exit SnapStack from the tray before deleting the portable files. You may separately remove the preferences directory.
