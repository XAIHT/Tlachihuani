# HandGI Alt+F4 and continuous feedback · 6 December 2026

Ángela reported that Close worked against HandGI's own window, but did nothing in
File Explorer and showed no recognition feedback. This repair preserves version
1.2.1, the saved gesture library, and the active-visible-window rule for Close.
No camera is started by the development checks.

## Evidence from the reported session

The installed HandGI DLL was the previous Close/notification repair, not an older
unpatched file. Its SHA-256 was
`D1AC2F504CA37ACA8C1DBB9E4714AFF3DFF8191AC9B5060E7B13D33211A791BE`.
The saved enabled Close sequence used left Indifferent, right Open hand then Closed
fist, 200 ms holds, 51% confidence and a one-second total window.

The existing application log records control turning on at 21:30:34, a completed
Close against HandGI at 21:30:39, and continuing inference at about 20 fps after
settings closed. Settings reopened at 21:31:30; another completed Close targeted
HandGI at 21:31:38. Inference again continued until XT explicitly stopped HandGI
at 21:32:35. There is no completed Close event against Explorer in those intervals.
Consequently these logs do not establish that Explorer rejected a Close request.

The previous notification appeared only after completion. It could not reveal an
unrecognized sign, insufficient confidence, an incomplete sequence, or the release
latch. Source review also found a repeat-recognition delay: after a completed
gesture, all non-final-pose frames were discarded for 250 ms, then the configured
first-stage hold started on a later frame. At 20 fps, repeating the 200 ms opening
stage could require about 500 ms. This is a concrete timing defect; it does not
prove the precise cause of every unrecorded live-hand failure.

## Implementation

Close uses one checked Windows `SendInput` batch for Alt-down, F4-down, F4-up and
Alt-up. It resolves the foreground HWND at completion and rechecks that it is active
and visible immediately before sending input. It does not resolve a parent, select
a saved target, or filter Close by title, ownership, tool-window style or elevation.
Modifier normalization and partial-injection recovery avoid leaving synthetic keys
held; recovery never sends another F4-down. Successful injection means the request
was sent, not that an application accepted closing or dismissed a save prompt.

The reference implementation inspected was
`C:\Development\XAIHT\Tlamatini\Tlamatini\agent\agents\keyboarder\keyboarder_input.py`,
called from `keyboarder.py`; Mouser was inspected as the mouse-specific reference.
Tlamatini was not modified. The native structure and keyboard event handling follow
[Microsoft SendInput](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput)
and [KEYBDINPUT](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-keybdinput).
Windows input integrity restrictions still apply; HandGI reports rejected/partial
injection instead of claiming the window closed.

The compact bottom-left display uses 11-point text and three lines: control/frame
status, both hands' raw sign/confidence, and sequence progress or action result.
It continues while the camera runs, independently of settings visibility, Practice
and the optional volume meter. It reports missing/unknown hands and stale frames.
Painting is bounded to ten updates per second. Native no-activation and layered
click-through styles preserve the foreground application.

Repeating a gesture observes a different first stage while the completion latch
is active. Its configured hold and original first-pair clock are retained; once
confirmed it releases the latch and advances normally. Returning to the completed
pose before confirmation clears provisional holds. Holding the final pose cannot
repeat the action. Neutral/passive release still takes 250 ms.

## Verification and installed delivery

Current work and transcripts are under `artifacts/handgi-alt-f4-live`.

The Release build completed with **zero warnings and errors** after a locked
restore. The builder's package cache had been removed; existing pinned packages
were copied back into the repository-owned cache before restoring. No dependency
or version change was made for this repair.

The visible batch `jobs/006-restore-and-build.ps1.log` records **109 passing
focused checks**:

| Coverage | Passed |
|---|---:|
| Temporal recognition, including repeated 20-fps Close with 200 ms holds and a one-second window | 32 |
| Production coordinator and Practice isolation | 10 |
| Native windows, including Alt+F4, dialogs, untitled/tool windows, focus changes and key cleanup | 20 |
| Compact live display, raw hands before completion, stale frames, focus and click-through | 13 |
| Resident service after settings close | 10 |
| Real File Explorer through the resident service | 10 |
| Real Chrome through the production coordinator | 14 |

The Explorer check opens its own new HWND at a unique empty folder, closes HandGI's
settings, feeds synthetic Open hand → Closed fist reports through the engine report
transport and the normal service timer, and verifies the Explorer HWND disappears.
The dispatch recorded **4/4 keyboard events**, native error **0**, and
`ClosedByGesture: true`, `ClosedByCleanup: false`. Existing Explorer windows and
their locations were unchanged. Raw Open hand feedback appeared before completion;
feedback and report processing continued after the action result expired.
The separate Chrome check also verified actual HWND disappearance before cleanup.
Neither fixture starts a camera, tracker or inference worker.

Evidence includes `explorer/close-dispatch.json`, `explorer/explorer-close-result.txt`,
`explorer/live-open-hand.png`, `explorer/live-close-result.png`,
`chrome/chrome-close-result.txt` and `hud/live-hands-before-completion.png`.
`git diff --check` passed in the completed test batch.

After every check passed, the batch's final hash command failed because
`Get-FileHash` was unavailable in that PowerShell session. This occurred after the
build and tests; their output and independent fixture receipts are retained.
The replacement staging check then found the installed HandGI folder absent.
Ángela confirmed she was rebuilding/reinstalling Tlachihuani, so no installed
file was changed and no full installer was built by this repair task. The tested
HandGI DLL is preserved in `install-payload/Tlachihuani.HandGI.dll`; the source
changes are ready for her full build. A further staging inspection was cancelled
to avoid overlapping that work.

These results establish keyboard delivery and service/HUD behavior with synthetic
reports, not successful recognition of Ángela's real hands. The new live display
provides the missing sign/confidence/stage evidence for that next live trial.
