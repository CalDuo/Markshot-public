MARKSHOT 0.2.0-preview.1  |  Windows x64 portable

START
Extract the complete ZIP to a new folder. Keep the files together. Run
Markshot.exe as a normal user. Look for the blue-and-gold M in the notification
area, including hidden icons. Right-click it and choose Try sample review.

No separate .NET installation, account, firewall exception or administrator
rights are needed. This preview is unsigned. Compare your ZIP with the checksum
from the same release. If Windows blocks it, leave protections on and check
with the maintainer.

CAPTURE
Press Ctrl+Alt+S and drag around a region. Escape cancels. Tray Settings lets
you change the letter if the shortcut is busy. You can also import a file or
clipboard image. Save settings writes settings.json beside Markshot.exe.

ANNOTATE
R rectangle, E ellipse, F free draw. Drag to make a numbered mark, then type
its note. N uses the last shape. V selects a mark to move. Drag the corner
grip to resize a rectangle or ellipse. Use Delete, Ctrl+Z and Ctrl+Y to edit.
Click the canvas to leave text entry. Fit shows the whole image.

REVIEW
Choose a mark in the sidebar. Edit the text, then Accept, Reject or leave
Pending. Ctrl+S saves a NEW editable review folder. To reopen it, choose
Open review in the tray and pick manifest.json. The folder holds your current
base image and all decisions, including rejected notes. Previous folders stay
unchanged. Only share this folder if the recipient needs its full contents.

SHARE
Ctrl+Enter copies one image with notes beside it and closes on success.
Save first if you want to edit again. Paste into the destination yourself.
Rejected findings are excluded from shared images, notes and bundles.
Copy accepted gives you only approved findings as JSON, with no image.
Copy marked and Save PNG omit the panel. Copy notes gives numbered text.
Save bundle creates a share folder with marked.png, notes.md, manifest.json.
For long notes, use the full marked image and complete text separately.
If the clipboard is busy, the editor stays open for retry.

COMMAND LINE
From PowerShell in this folder, run .\Markshot.exe demo or open REVIEWS.md
for the agent workflow with examples\dashboard.png and examples\findings.json.

PRIVACY
No accounts, network features, telemetry, screenshot history or autosave.
Redact (X) covers underlying pixels in black. Crop (C) removes outside pixels.
Yellow marks do not hide secrets. Undo can restore sensitive content in the
open session. Check pixels and notes before sharing. Saved folders are not
encrypted. Other apps, clipboard history and sync may retain copies.
Use trusted files. Images are limited to 40 megapixels and 16,384 px per side.

EXIT AND UPDATE
Exit from the tray. Closing an editor loses unsaved work. Extract new versions
into fresh folders. Mixed-DPI displays, multiple monitors and HDR have limited
test coverage. Protected windows may capture black.

SOURCE AND FEEDBACK
https://github.com/CalDuo/Markshot-public
Include version, Windows build, scaling and reproduction steps. Keep private
screenshots and security reports out of public issues.
See the corresponding source archive for this build, LICENSE.txt for the
GNU GPL version 3 and licenses/ for the bundled .NET runtime notices.
