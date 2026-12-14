# Testing Markshot on Windows

Use synthetic content for captures and clipboard checks. The [acceptance criteria](../ACCEPTANCE.md) describe the expected behavior.

## Automated checks

From the repository root in PowerShell, run `.\scripts\build.cmd`. The Release checks use WPF and write synthetic images and bundles under `artifacts\checks\`. Inspect the reported output folder when a pixel or export check fails.

The suite covers physical pixel boundaries, source resolution, unchanged pixels, mark identity and history, Unicode notes, long-note fallback, crop and redaction, freehand clipping and hit testing, bundle contents and cleanup, keyboard shortcuts and sidebar focus. A passing suite alone does not verify the system hotkey, the desktop compositor or clipboard behavior in another app.

## Interactive checks

After building, open the editor on a synthetic image without capturing the desktop.

```powershell
if (Test-Path .\.tools\dotnet\dotnet.exe) {
    $env:DOTNET_ROOT_X64 = (Resolve-Path .\.tools\dotnet).Path
}
$checks = '.\tests\Markshot.Checks\bin\Release\net10.0-windows\Markshot.Checks.exe'
& $checks --editor-fixture
```

1. Draw a rectangle, ellipse and freehand stroke. Type multiline notes including `日本語` and literal shortcut letters. Check native text undo, then click another mark’s row once. Verify that the previous note was saved and the selected note appears.
2. Move a stroke by its line, resize a rectangle and delete a mark. Undo and redo. Inspect note associations and numbers. Narrow the window and check toolbar overflow, Finish and zoom.
3. Redact the synthetic secret and crop through a stroke. Check the warning before removing an entire mark. Inspect the saved PNG, bundle and pasted review separately. Check actual pixels, note text and manifest geometry.
4. Reopen the fixture and try an unbroken 12,000-character note. Finish should offer separate copies of the full-size image and all notes. Paste into a local image editor and a text editor to check both.

## Tray and portable checks

First run `.\Markshot.exe demo` in the portable folder. Accept one finding, reject another and edit the third. Save a review with Ctrl+S and reopen the manifest. Compare the preview with the editor, then run `.\Markshot.exe accepted <folder> | Out-Host` using the saved folder path. Only the first finding should appear. Start a redaction on synthetic data, hold the drag, and verify that Ctrl+Enter cannot copy pre-redaction pixels.

Launch the extracted portable app and run `& $checks --fixture` for a 900 × 480 capture target. Record the Windows version, scaling and display count.

- Press Ctrl+Alt+S. Select the same region in both directions. Check physical dimensions, then cancel a second capture and verify the first session and clipboard remain intact. Repeat with file and clipboard imports.
- In a separate PowerShell window, repeat the setup above through the `$checks` assignment. Run `& $checks --hold-clipboard` and try Finish. Expect an error with edits intact. Press Enter in the test window to release the lock and retry.
- Run `& $checks --hold-hotkey Q` with Q unused. Try switching the capture shortcut to Ctrl+Alt+Q. Verify that the original shortcut still works, then press Enter in the test window to release Q.
- Exit from the tray. Confirm the shortcut is available again. Record any scenarios skipped and keep physical display results separate from geometry simulations.
