# Markshot walkthrough

## 1. Start and capture

Use a portable build from [Releases](https://github.com/CalDuo/Markshot-public/releases) or [build from source](README.md#building-from-source). Verify a downloaded ZIP against its checksum and extract the complete folder. Run **Markshot.exe** as a normal user. The app starts in the Windows notification area. Look for the blue-and-gold M under the hidden-icons arrow if necessary. See the [unsigned-build precautions](README.md#download-and-run).

To try Markshot without capturing your desktop, choose **Try sample review** from the tray. It opens the included cycling dashboard with three pending notes.

![The Windows editor showing one accepted note, one rejected mark and the pending third note selected for editing](examples/editor.png)

Press **Ctrl+Alt+S**, then drag a region of the frozen screen. **Escape** cancels without changing the clipboard. Starting a replacement capture asks **Start new capture?**; **Keep editing** is the default. Cancelling capture or an unsuccessful import retains your previous session.

If the shortcut is unavailable, exit duplicate Markshot instances or choose another Ctrl+Alt+letter in tray **Settings**. You can also start captures and import images from the tray menu.

## 2. Annotate and write notes

Choose **Rectangle (R)**, **Ellipse (E)** or **Free draw (F)**, then drag. Each completed gesture becomes one numbered annotation and focuses its large multiline note editor. **New (N)** remembers the last annotation shape; initially Rectangle.

The right-hand panel lists the annotation number, type and a short preview. Select a row or a mark to edit its complete note. Unicode, blank lines and multiline notes are supported; list previews do not truncate stored notes.

While typing, ordinary letters, Delete, clipboard shortcuts and text Undo/Redo stay with the note field. Click the canvas or a tool before using single-letter tool keys. **Ctrl+Enter** can Finish directly from a note.

## 3. Select, move and undo

**Select (V)** uses an arrow; movable marks show a move cursor on hover. Drag a mark to move it. Rectangles and ellipses have a lower-right resize grip. Freehand strokes can move but cannot resize.

Outside note typing, **Delete**, **Ctrl+Z** and **Ctrl+Y** delete/undo/redo annotations. Numbers and notes stay associated with their marks. **Escape** cancels a gesture and returns to Select. Select freehand near its actual stroke or badge, not merely anywhere inside its bounds.

## 4. Decide and save

Click a mark or its row, then choose **Accept**, **Reject** or **Pending**. Rejected marks fade in the editor and stay out of shared images, notes and bundles. Use **Copy accepted** to put approved findings on the clipboard as JSON. It leaves the clipboard unchanged when no finding is accepted.

**Save review (Ctrl+S)** writes a new folder with the current image, all notes, decisions and geometry. Pick a parent folder and optionally copy the new path. Choose **Open review…** in the tray and select the saved `manifest.json` to keep editing. Your Undo history stays in the original session. See the [review format and CLI](docs/REVIEWS.md).

## 5. Finish and export

**Finish (Ctrl+Enter)** copies a full-resolution marked screenshot with a readable notes panel beside it and closes the editor after a successful copy. Save first if you want to revisit your decisions. Paste into your destination yourself. Markshot does not send messages or upload screenshots.

- **Copy marked:** marked image at its current source dimensions, without a notes panel.
- **Copy notes:** complete numbered text.
- **Save PNG:** marked image, without a notes panel.
- **Save bundle:** a new folder with `marked.png`, `notes.md` and `manifest.json`; its completed path is copied or shown. Attach the files through your destination's file picker. A copied folder path is not an uploaded attachment.
- **Long-note fallback:** explicitly copy the full-resolution marked image and complete notes in two separate pastes. No silent shrinking or truncation.

Bundles retain annotation geometry, numbers and notes but cannot be reopened as editable Markshot projects. Freehand bundles use manifest v2; rectangle/ellipse-only bundles use v1.

Finish, zoom and the percentage stay visible when you resize the window. Use the toolbar overflow arrow for other commands that no longer fit.

## 6. Protect private information

**Redact (X)** fills underlying source pixels black. **Crop (C)** removes outside pixels. Yellow annotation shapes are not redaction masks. Undo can restore sensitive content in the open session: inspect the final copied/exported image and notes before sharing.

There is no autosave. Closing the editor or exiting loses the active session; explicitly saved files remain on disk. Clipboard history, clipboard sync and receiving applications may retain copies outside Markshot's control. The app does not erase the clipboard on exit.

Share the flattened `review.png` or a share bundle when the recipient doesn't need the editable copy. The editable folder contains all rejected notes and the base image without any yellow marks. Only import files you trust. See [verification history](CHECKPOINT.md) for display coverage.

## 7. Try it and report problems

Use a synthetic screenshot first:

- Draw a rectangle, ellipse and freehand mark; add a multiline note to each.
- Switch between canvas marks and note-list rows; check numbers and notes match.
- Move a stroke, delete it, undo and redo; try N after switching shapes.
- Resize the window and find overflow, Finish and zoom.
- Redact a synthetic secret, save PNG/bundle, then inspect the exported pixels.
- Paste a review into your intended receiving app and inspect its size/readability.

For problems, include the release version, Windows version, display scaling, steps, expected and actual result in [Issues](https://github.com/CalDuo/Markshot-public/issues). Use synthetic/redacted examples only. Contact the maintainer privately for sensitive security issues.

To quit, use **tray → Exit**. For an update, exit the old instance and extract the new ZIP into a fresh folder; never mix files from different versions.
