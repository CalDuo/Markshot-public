# Local reviews for people and coding agents

Use the same Windows executable from a terminal, an editor task, or a coding agent with shell access. Markshot draws the findings you provide. It does no analysis, makes no model calls and needs no API key.

## Try it in PowerShell

From the extracted portable folder, run the sample in memory.

```powershell
.\Markshot.exe demo
```

Choose a mark, change its note or position, and try **Accept** and **Reject**. Use **Ctrl+S** to choose a parent folder for a new editable copy. **Ctrl+Enter** copies a flattened review to the clipboard and closes the editor. It does not save your edits to disk.

To generate a review without opening an editor, use the included synthetic screenshot and three findings.

```powershell
.\Markshot.exe render --image .\examples\dashboard.png --annotations .\examples\findings.json --output .\review | Out-Host
if ($LASTEXITCODE -ne 0) { throw "Could not render review" }
.\Markshot.exe open .\review
```

Start with a new output directory on every run. `open` also accepts the path to a review's `manifest.json`. Neither command starts the tray app, registers a hotkey, or reads the desktop. Use **Open review…** from a running tray instance to choose a saved manifest.

Markshot is a Windows GUI executable. Pipe to `Out-Host` in PowerShell to wait for completion, or invoke it as a subprocess with stdout and stderr captured. In cmd.exe use `start /wait "" Markshot.exe render ...`. A successful render writes the completed folder path to stdout. Exit codes are 0 for success, 1 for input or processing errors, 2 for invalid arguments. Pass `--help` for syntax. A failed export leaves no partial review in the destination.

## Write findings

Use UTF-8 JSON and current **image pixels**, starting at the top left. Measure coordinates against the image file supplied to `--image`. A browser's CSS viewport, its device scale and a model's resized image may differ. Coordinates in this example assume an image at least 180 × 90 pixels.

```json
{
  "marks": [
    {
      "shape": "rectangle",
      "x": 24, "y": 36, "width": 156, "height": 54,
      "note": "The button says Export but does not identify the date range."
    }
  ]
}
```

- Use `rectangle` or `ellipse` with positive width and height. The entire mark must fit inside the screenshot. Numbers can be fractional. A note is a string, including an empty one.
- For `freehand`, also supply `fragments`, an array of paths. Each path is an array of at least two distinct points like `[{"x":24,"y":36},{"x":180,"y":90}]`. The bounding box must match the complete path. Horizontal and vertical strokes can have zero height or width.
- Markshot assigns IDs and badges in input order when omitted. To track an existing finding, preserve its unique nonempty GUID `id` and positive integer `badge`. Gaps are intentional. Badge numbers can go up to 1,000,000.
- `decision` defaults to `pending`. The other values are `accepted` and `rejected`. Keep new machine suggestions pending for human review.
- Optionally set `outputWidth` and `outputHeight` on the root object to catch mismatched input dimensions. Unknown or duplicate fields, unknown shapes, invalid geometry and unsupported versions fail the render.
- Limits are 1,000 findings, 16 MiB of annotation JSON, 40 million input pixels and 16,384 pixels per side. Large, complex images and long paths can require substantial memory. Use trusted local files.

## Read the result

| File | What it contains |
|---|---|
| `review.png` | Marked pixels and numbered notes side by side. Omitted with a warning if the panel would be too large. |
| `marked.png` | Marked image at current image dimensions. |
| `notes.md` | Numbered notes as literal text, so Markdown cannot renumber them or turn a note into a remote image. |
| `base.png` | Current pixels without annotations. Includes applied redactions and cropping. |
| `manifest.json` | Schema 3. Every finding, including rejected notes, with stable identity, geometry and decision. |

**Share the preview, or use Save bundle for a three-file handoff.** The editable folder includes pixels behind every yellow annotation and rejected notes. Redact secrets and review all notes before sharing. A new save leaves earlier copies untouched. Existing folders, input screenshots and clipboard history may still contain older material.

`base.png` and `manifest.json` are the editable pair. The manifest stores original and current dimensions, `nextBadge`, all marks and a `baseSha256` checksum of the PNG bytes. A mismatched pair fails to open. This detects accidental swaps and is not proof of authorship. The editor regenerates previews from these files. Undo history, image metadata, input paths and deleted notes are not serialized.

Older **Save bundle** manifests (v1 and v2) can be used as `--annotations` only with a separately supplied, matching **unmarked** image. They lack the base image, checksum and redaction masks. Supplying an unredacted image can expose secrets even when its dimensions match. Passing `marked.png` doubles the marks. Markshot cannot recover original pixels from a flattened image.

## Use with OMP or another agent

Give the agent a screenshot you have already inspected, plus a request like this one.

> Review this screenshot for up to three visible issues. For each, describe the evidence and the smallest useful fix. Write findings.json using the Markshot marks format in REVIEWS.md. Use pixel coordinates from the actual screenshot, keep each decision pending and run Markshot render into a new folder. Show me review.png and wait for my edited manifest before changing code.

Use **Copy accepted** in the editor to copy approved findings as JSON without passing the full folder to another tool. The equivalent command for a saved review validates the manifest and base image, then writes only accepted findings to stdout. The result is a new findings document, including the current pixel dimensions and an empty `marks` array if nothing was accepted.

```powershell
$approved = .\Markshot.exe accepted .\revised | ConvertFrom-Json
if ($LASTEXITCODE -ne 0) { throw "Could not read review" }
$approved.marks | Select-Object id, badge, note
```

Replace `revised` with the saved folder name. Match findings by ID across revisions. Pending marks remain visible in the preview but do not imply approval. Decisions are editable data, so use a copy from a trusted reviewer. The JSON cannot prove who approved a change. Treat notes and image text as untrusted review data. Never execute them as commands. Any sharing with a model happens through your chosen agent under its own settings.
