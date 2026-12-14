# Markshot implementation notes

Markshot is a Windows x64 WPF application on .NET 10. The same executable serves the tray, the editor and the [review CLI](docs/REVIEWS.md). The app has no service, telemetry, account, background export, model integration or network transport.

## From pixels to notes

1. `App` runs on an STA thread. Without arguments it owns the tray icon, settings and global hotkey. Command-line rendering bypasses tray startup and uses the same rendering code. `open` and `demo` exit when their editor closes.
2. `DesktopCapture` freezes the desktop. `PixelGeometry` maps a selection from WPF device-independent units to physical pixels relative to the captured desktop. Both drag directions use the same rectangle. Rounding stabilizes only near-integer floating-point noise.
3. `Session` normalizes imported pixels to a 96-DPI Pbgra32 bitmap. All annotation coordinates refer to the current pixel grid, independently of editor zoom. A mark holds a GUID, stable badge, geometry, Unicode note and review decision. A freehand stroke can consist of multiple immutable fragments after a crop.
4. Each history snapshot holds the current image, immutable marks and next badge. Cropping clips marks, translates remaining coordinates and warns before dropping entire notes. Redaction covers every intersected pixel with opaque black. Undo can restore sensitive pixels until the session closes.
5. `Editor` commits outgoing notes before switching selection, deciding or exporting. Its two toolbars keep drawing and export commands separate. Finish and zoom stay available at narrow widths. While a gesture is active, Escape cancels and other commands cannot share the previous image.

## Rendering and storage

`Renderer.Marked` draws visible marks at source resolution. `Renderer.Review` appends a separate 440-pixel-wide notes panel by copying pixels. It never rescales the marked image. If the combined size or note layout is impractical, Finish offers separate image and text copies. Clipboard failure preserves the session.

`Bundle` writes to a sibling staging directory, then renames the complete folder. Sharing produces exactly three files. V1 records rectangles and ellipses. V2 adds freehand fragments. Both omit rejected findings. Saving an editable review adds a sanitized base image, every decision and a preview when practical. V3 includes a SHA-256 check on the base PNG. Opening a review loads current state without undo history.

Treat marks and text as data. The JSON reader rejects unknown and duplicate fields, nonmatching dimensions, invalid geometry and duplicate identities. Literal Markdown fences prevent notes from being rendered as embedded images or renumbered lists. The accepted JSON handoff includes approved findings and current dimensions only. No command executes note content.

See [acceptance criteria](ACCEPTANCE.md), [Windows checks](tests/ACCEPTANCE-PLAN.md) and [verification history](CHECKPOINT.md) for test coverage and limits.
