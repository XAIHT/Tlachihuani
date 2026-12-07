# HandGI active-window Close and gesture feedback · 6 December 2026

## Report and scope

Ángela reported that Close reached READY in Practice but did not close external
applications during live control. She requires Close to act on the active visible
window, including dialogs, tool windows and untitled windows, with no remembered
selection or redirection to an owner. She also requested an on-screen notification
for every recognized gesture, including unsuccessful action results.

This repair preserves source version 1.2.1. No commit, tag or publication is made.
All execution uses the verified visible development console. Camera capture is off
throughout these checks; synthetic hand observations are explicitly identified.

## Installed evidence

The installed log records Close requests to HandGI at 19:56:10 and 19:56:26, with
settings closing and the service continuing. At 19:56:15 a completed live gesture
was rejected by the old target filter. That log does not identify the rejected
window, so it does not establish that the rejected target was Chrome. Inference
continues at 20 FPS through 20:01:17, after the settings windows closed.

## Close behavior

Close now resolves the foreground HWND at completion and requires only an existing,
visible foreground window. It rechecks those conditions immediately before sending
the normal WM_CLOSE request. Parent/owner, window title, style, class, session and
process-metadata filters do not refuse production Close. Metadata is best effort
for diagnosis. A real Windows refusal is reported with its native error code.
The application still owns its save prompt and cancellation behavior.

Exact owned-window restrictions exist only in the test fixtures, so automated
checks cannot close unrelated user windows. Other window actions retain their
existing behavior.

## First corrected execution

Evidence: `artifacts/handgi-chrome-close/corrected/` and
`artifacts/handgi-chrome-close/jobs/010-active-visible.ps1.log`.

- Locked restore and Release build: zero warnings, zero errors.
- Original DLL comparison: reproduced the owned-dialog rejection; nonzero exit
  was expected and retained separately.
- Corrected native window checks: 19 PASS reports, including owned dialog,
  untitled window, tool window, foreground changes, normal close cancellation and
  accepted Close removing the exact HWND.
- Coordinator checks: 10 PASS reports. Runtime checks: 27/27.
- Real HandGI service message loop: 9 checks passed with synthetic engine reports
  after closing settings; no capture, tracker or inference worker was started.
- Actual installed Chrome executable, disposable profile: 12 assertions passed.
  Practice READY preserved Chrome. Armed Open hand → Closed fist replay through
  AppController completed and removed the verified external Chrome HWND before
  any cleanup. One preexisting Chrome window remained intact. The receipt records
  `GestureClosedWindow: true`, `CleanupCloseRequested: false`, `CameraStarted: false`.

The initial Chrome harness attempt failed because Chrome's nonfatal stderr reached
PowerShell's terminating-error pipeline. The harness now drains Chrome's stdout and
stderr into separate files. The initial disposable window was closed as cleanup;
that cleanup is not gesture evidence. The successful run above is separate.

## Final notification build

Final candidate: `artifacts/handgi-chrome-close/final-20261206-203548/bin`.
The Release build passed with zero warnings and errors. Coordinator checks passed
10 cases, notification checks 10, background service checks 10, and the actual
external Chrome check 14. The Chrome check now displays the real notification:
Practice leaves Chrome active and open; armed completion closes it; the result
notification stays visible without becoming the foreground target. The service
also continues reading reports after its settings, target and notification have
all closed or hidden. The volume-display preference was off during that test.

The colored overlay is reused, never activates, does not intercept mouse input,
and expires automatically. Recognition is reported for completed dynamic gestures
and stable static gestures, including paused control and disabled-gesture Practice.
The native result is sent after dispatch, and volume-repeat events are coalesced.
Notification screenshots were inspected, including the actual Chrome-result capture.

Retained intermediate failures: one notification test incorrectly tried to enable
a sequence without an action and was corrected to test the supported static-sign
case; one Chrome setup failed to acquire foreground before recognition and sent no
gesture action. Its corrected, bounded test-only activation verifies the exact
disposable HWND and records foreground diagnostics. Final tests all passed.
The final script's hash-printing command was unavailable in the console after all
tests passed; job 016 completed hashing and evidence preparation without rebuilding.
The whitespace check passed. The existing dirty tree was preserved.

Verified DLL SHA-256 values:

| File | SHA-256 |
|---|---|
| Tlachihuani.HandGI.dll | `D1AC2F504CA37ACA8C1DBB9E4714AFF3DFF8191AC9B5060E7B13D33211A791BE` |
| Tlachihuani.HandGI.Core.dll | `6E4AFDC4D3BD5F3210904440839FAD6B399E73536B4C450B30854B7BFB8223CF` |

## Installed delivery

The elevated visible repair completed at 20:38 local time on 6 December. Only
`Tlachihuani.HandGI.dll` and `Tlachihuani.HandGI.Core.dll` were replaced in the
installed HandGI directory. Final hashes match the values above and original ACLs
were retained. Original files and the completed receipt are under
`artifacts/handgi-chrome-close/installation/installed-patch-20261207-023819-0fc0cfd4/`.
No process, camera or service was started by the replacement; gesture settings,
process records, MSI metadata and registry data were unchanged.

The separate installed executable startup/lifecycle check (job 018) did not start:
its foreground-console guard timed out. The prepared camera-off check remains at
`artifacts/handgi-chrome-close/jobs/018-installed-camera-off.ps1` and must be queued
again after the user returns the original verification console to the foreground.
It uses isolated data and sends no camera-start request. Do not describe this
installed-startup check as passed until its receipt exists.

No live-hand recognition acceptance is claimed. These checks do not imply Windows
accepts every close request; the application can still cancel or request saving.
The background fixture verifies report transport and dispatch, not camera inference.

## Windows API references

- [Closing a window](https://learn.microsoft.com/en-us/windows/win32/learnwin32/closing-the-window):
  normal close requests preserve application handling and save prompts.
- [Layered windows](https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features#layered-windows):
  layered transparent overlays pass mouse input to windows underneath.
