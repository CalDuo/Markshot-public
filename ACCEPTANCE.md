# Markshot acceptance criteria

These are the behaviors to preserve when changing the Windows editor. See the [test plan](tests/ACCEPTANCE-PLAN.md) for ways to exercise them and the [preview results](CHECKPOINT.md) for historical evidence.

## Capture and edit

- Start in the Windows notification area. Register Ctrl+Alt+S by default and let users choose another Ctrl+Alt+letter. A conflict must leave tray capture available and preserve any working shortcut.
- Freeze the desktop and open the selected region directly in the editor. The same physical pixels should be selected in either drag direction at the current display scale.
- Support one active image, including file and clipboard imports. Offer **Keep editing** by default before replacing a session. Cancellation or failure must preserve existing work.
- Turn each rectangle, ellipse or freehand stroke into one numbered yellow mark. Focus its note after drawing. Keep canvas selection, list selection and the multiline Unicode note in sync.
- Preserve IDs, numbers and notes across edits, movement, deletion and undo/redo. Allow corner resizing for rectangles and ellipses. Move freehand strokes as a unit.
- Keep Finish and zoom available on narrow windows. N recalls the last shape. Allow ordinary clipboard, typing and undo shortcuts while editing notes.

## Share and protect

- Finish commits the current note and copies a full-resolution marked image with a separate notes panel. Use at least 18 px text. If the combined image is too large, offer the marked image and complete notes separately. Never silently shrink the screenshot or truncate notes.
- A failed copy leaves the session available for retry. Cancellation must leave the clipboard alone. Repeated Finish commands must never copy an older revision.
- Save PNG and Copy marked preserve the current image dimensions. Save bundle writes `marked.png`, `notes.md` and `manifest.json` together, reports the completed folder and omits the original file path. Retain the v1 shape format and v2 freehand fragments.
- Redaction covers underlying pixels with opaque black. Crop removes outside pixels, clips strokes without connecting separated fragments and warns before discarding a mark and its note. Every output uses the current cropped and redacted pixels. Undo may restore sensitive content in the open editor.
- Keep work local. No background uploads, telemetry, autosave, screenshot history, account or model API. Saving files and copying to the Windows clipboard are explicit actions.

## Editable reviews

- Import local findings with physical-pixel coordinates. Reject malformed input before writing any output. Never replace an existing review folder.
- Reopening a saved review restores only the current cropped or redacted image, the marks, decisions and next number. No prior pixels may be recovered through Undo.
- Pending and accepted marks appear in shared output. Rejected marks stay editable and are excluded from previews, clipboard images, copied notes and share bundles. The accepted JSON handoff contains only explicitly approved findings.
- Save commits the active note. While drawing or applying a privacy edit, block commands that could capture the pre-gesture image. Escape cancels.
