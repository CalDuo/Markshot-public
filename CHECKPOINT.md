# Verification history

## v0.2.0-preview.1

The Windows x64 Release build used SDK 10.0.405 and passed **37 of 37 checks** with zero build warnings or errors. The check runner uses synthetic data. It renders both wide and narrow editor windows, saves and reopens decisions, exercises bad inputs and checks that rejected findings stay out of share exports. It also verifies that approved findings retain IDs, badge numbers and Unicode notes.

The self-contained build used .NET 10.0.16. The published executable rendered the three-finding sample, reproduced the example PNG, rejected a repeated output path and returned exactly the approved JSON finding after a manifest edit. The standalone demo and review editor launched with the bundled runtime and closed cleanly.

This pass did not exercise live desktop capture, clipboard paste into another app, multiple monitors or a hosted CI run. The physical checks below describe the earlier build.

## v0.1.0-preview.1

This is a record of the earlier Windows preview and the editor builds leading up to it. Run the [acceptance plan](tests/ACCEPTANCE-PLAN.md) to evaluate a new build.

The preview used .NET SDK 10.0.403 and runtime 10.0.14. The Release build had zero warnings or errors and passed **27 of 27 checks**. The editor suite grew from 16 core checks to 18 with keyboard coverage, 26 with freehand geometry and rendering, and 27 with a WPF sidebar focus regression.

| Area | Observed behavior |
| --- | --- |
| Capture | Four forward and reversed selections of a stable 200 × 100 region produced identical 640 × 100 reviews at 150% scaling. Earlier inverse-DPI arithmetic had added one row. The regression checks preserve real fractional edges. |
| Editing | A single click on a different row committed the previous Unicode note and selected the intended mark. Both 1100 × 680 and 700 × 450 layouts kept Finish and zoom visible. Freehand paths retained their identities and notes through movement, crop and undo. |
| Privacy | Tests verified opaque redaction after PNG decoding, removal of cropped pixels, and a three-file bundle with no extra source image or source path. |
| Handoff | A 1901 × 1060 marked image became a 2341 × 1060 review with no changed pixels in the image area. The registered clipboard PNG matched the saved PNG byte for byte. The legacy Windows bitmap format preserved RGB but changed alpha from 254 to 255 on 94 antialiased badge pixels. |
| Recovery | A 38,399-character note triggered the separate-copy fallback and retained its full text. Clipboard contention preserved the session and existing clipboard content. Retrying succeeded. Canceling a replacement capture retained the session. |
| Packaging | All nine embedded icon sizes (16–256 px) decoded. The extracted unsigned x64 app launched with its bundled runtime. All 477 ZIP entries matched the published files by SHA-256. The archive included licenses and runtime notices and excluded settings, screenshots, SDK files and debug symbols. |

Physical testing used Windows 11 x64 with one 1920 × 1080 SDR display at 150% (144 DPI). The final branding pass exercised the published windows and tray with synthetic content. The physical interaction results came from the earlier editor builds. Other physical display scales, mixed-DPI setups, multiple monitors, HDR, protected windows, huge imports and other Windows versions remained unverified.
