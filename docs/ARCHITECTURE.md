# How SnapStack works

## Runtime

The Windows entry point starts a WPF dispatcher, a per-session named mutex, a wake event for a second launch and a WinForms notification icon. A message-only HWND handles the registered shortcut. Changing the shortcut registers its replacement before releasing the old one. No low-level keyboard hooks are installed.

`Controller` owns the session, settings and window transitions. The editor and dock share one model. Modal operations block a second capture. During selection the previous window is hidden, the compositor is allowed to update and the screen is frozen exactly once with GDI. WPF renders it in a borderless, per-monitor-aware window. Physical cursor coordinates are measured relative to the virtual desktop, including negative origins. The crop is made from the frozen bitmap before the desktop image is disposed.

## Ownership and undo

`CaptureSession` takes ownership after validating a new bitmap. Each `RegionFrame` owns its original and at most one current edited version. Changes store edit instructions or reversible list operations. Undo reconstructs the required result from the original. Removed regions are disposed when their history entry is evicted or the session clears. The session and history share a pixel budget for originals.

Thumbnails are bounded and cached per frame revision. The editor combines requests on the dispatcher and renders a smaller fit preview. Full-size output is checked before allocation. A live edit is a draft until Apply. Pending edits block export and switching away from the tool.

## Layout and rendering

`LayoutEngine` calculates integer rectangles and optional label/divider areas without allocating an output bitmap. Grid uses per-column and per-row maxima. Compact considers consecutive row widths and uses dynamic programming to minimise row height. Smart Stack compares those arrangements with aligned grids, weighting area and aspect ratio. Capture order is stable.

`CompositionEngine` renders the edited bitmaps and optional styling onto a new 32-bit image. Gap Cut copies the remaining pixel bands and inserts a narrow visible separator for an internal join. Solid covers replace pixels using opaque source-copy drawing. PNG keeps alpha. JPEG is composited over white before encoding.

## Export and storage

`ImageClipboard` prepares PNG and bottom-up 24-bit DIB buffers before opening the Windows clipboard. Temporary locks trigger bounded retries. Successfully transferred global allocations become Windows-owned. Imported PNG/JPEG/BMP data passes through a size check and is copied out of the decoder. A save writes a fresh image into the selected directory and then moves the completed file into place. Preferences use a small JSON file with validation and replacement on change.

The production project references the .NET Windows Desktop framework only. The independent test executable has access to internals for pixel tests and optional WPF automation. The Windows build job runs only the non-interactive suite.
