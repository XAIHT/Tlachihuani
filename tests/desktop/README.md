# Visible desktop checks

For the **[1.15.0](../../docs/releases/v1.15.0.md)** workspace, use
[the headed table/recovery harness](torrenter-table.md). Its 48 passing checks
are documented in the [10 November record](../../docs/verification/2026-11-10-torrenter-recovery.md).
It does not build or install the product.

## Open workspace sign-in

`workspace_signin.py` checks that XT's REST workspace **Open** (formerly **Open workspace**)
always reaches the
Tlamatini login page and that the queue then belongs only to the account that
signed in. It runs the source Tlamatini in-process with a throwaway database,
answers Jobs calls with a recorder, and serves the newly built launcher page with
`Tlachihuani.Jobs.exe --web`. It refuses ports 8000, 8052 and 12064. Build
`src/Tlachihuani.Jobs` first, then from a verified visible foreground console:

```powershell
python tests\desktop\workspace_signin.py
python tests\desktop\workspace_signin.py --tlamatini C:\Development\XAIHT\Tlamatini-Spanish\Tlamatini --port 8092 --launcher-port 12092
```

Results: [17 November record](../../docs/verification/2026-11-17-workspace-signin.md).

## xaiht.org link and Tlachihuani.log

`xaiht_link.py` sends messages from the real Tlamatini-RC page to the newly built
XT and checks that each one is written to Tlachihuani.log exactly once, that See
log shows it, that the page reports the computer online and offline, and that a
message sent while XT is closed arrives when it starts again. The page and the
`/api/rc` routes run from the XAIHT `web-app` source on port 8095
(`scripts/rc-local-server.ts`, memory store, one test user); XT runs with
`TLACHIHUANI_USER_DIR` under `artifacts/xaiht-link/user`, so the real log and key
are untouched. XT is driven through its own buttons. It refuses ports 8000, 8052,
12064 and 3000, and stops if another XT is running. Build `src/Tlachihuani.Tray`
(Debug) first, then from a verified visible foreground console:

```powershell
python tests\desktop\xaiht_link.py
```

Results: [19 November record](../../docs/verification/2026-11-19-xaiht-link.md).

## Gesture sequences, claw grab and Close

[HandGIGestureSequences.ps1](HandGIGestureSequences.ps1) exercises the library, matcher, settings, owned windows, claw, absolute placement and camera-off lifecycle. Leave its disposable windows in front. The [HandGI guide](../../docs/handgi.md#checks) lists optional fixtures and separate Explorer, video and first-run checks. [HandGIResizeVideo.ps1](HandGIResizeVideo.ps1) takes a local MP4 with four shrink-and-spread cycles and compares the visible window to the monitor. [Recorded results](../../docs/verification/2026-12-22-handgi-absolute-lock.md)

| Check | What it measures |
|---|---|
| `--tilt-checks` | Checks upright, tilted and horizontal palms, transitions from side hands, noise filtering, duplicate fingertip detections and shortcut delivery with simulated keys. |
| `--palm-replay <output> <device> --photos <paths...>` | Use `cpu` or `gpu` and the 43 photos in [capture order](../../docs/verification/2026-12-27-handgi-palm-directions.md#pictures-and-recordings). Repeat with `--noise`. Count misses and wrong signs separately for originals and reflections. |
| `--palm-replay <output> gpu --short-video` or `--long-video` | Pipe 509 or 1,179 packed BGRA frames at 1920 × 1080 through standard input. Compare the [labeled intervals and six older recordings](../../docs/verification/2026-12-27-handgi-palm-retraining.md#replaying-the-checks). The older clips require a separate per-frame comparison. |
| `--side-replay <output> <device> <input> <left...> <right...> <tilted...>` | Use `cpu` or `gpu` with the packed BGRA recording or `--noise` in place of the recording. Pass nine left, eight right and twelve tilted photos in [fixture order](../../docs/verification/2026-12-27-handgi-side-hands.md#repeating-the-checks). Keep private media outside Git. |
| `--real-hand-replay <output> <fixtures>` | Checks other gestures and empty pictures for false side-hand detections using [public hand photographs](../../docs/verification/2026-12-27-handgi-side-hands.md#compatibility-and-controls). |
| `--tab-sessions <output>` | Holds Alt or Ctrl while the other hand repeats or changes signs. Checks both side-hand names in the log and release after a palm turn, pause, stalled frames or identity loss. |
| `--tilt-ui <output> desktop` or `96dpi` | Checks sign icons, hand-specific key boxes, undo, redo, save and reopen. |
| `--tilt-photos <output> <backs...> <palms...>` or `--tilt-photos-cpu` | Optional local replay. Supply equal numbers of same-size right-hand images, backs first. The tracker also reads horizontal reflections. Keep the originals outside Git. [Scope and results](../../docs/verification/2026-12-22-handgi-tilt-tab.md) |
| `--gesture-runtime-regressions` | Stage locks, shared starts, branches, deadlines, ambiguous completions and repeat suppression. |
| `--gesture-video-repeat` | Decodes the measured signs from prepared video frames using the original timestamps. Each pass starts a fresh tracker and matcher. Desktop input stays off. |
| `--gesture-explorer-video <output> <frame-trace>` | Replays recorded hand observations through a resident HandGI run with Settings and Practice closed. Checks Alt+F4 against a dedicated Explorer window and verifies other Explorer windows survive. |
| `--claw-grab-regressions <output> [frames]` | With the camera off: the claw signs' joint evidence, the Lock rules, grab tracking, the camera map and absolute screen reach. Writes the sign pictures and lock shapes for review; the optional frames file replays the landmarks of claw photographs. |
| `--claw-grab-demo <output>` | Grabs one owned window with a scripted claw at camera pace so the lock shape can be watched. Writes `holding.txt` mid-grab and waits up to 60 s for `continue.txt` before letting go. |
| `--claw-editor-preview <output>` | Opens the gesture editor with a Claw open → Claw closed Move window gesture, Lock ticked and the sign list open. It stays open until `close-preview` appears in the output folder or two minutes pass. |
| `--hand-frame-regressions <output> [frames.jsonl …]` | With the camera off: the joint evidence of the four hand frames, which hand each one belongs to, the Lock rules, the two-hand preset, moving and stretching with both hands, Practice and the sign pictures. Then two pairs of scripted frames hold an owned window by opposite corners on every screen of the desk, a dialog, and a maximized window. Optional recorded-joint files are replayed through the same hold. |
| `--hand-frame-windows <output>` | The same owned windows for a program that follows each screen's scale, plus the gesture editor with the two-hand preset, at its normal and smallest size. Writes both editor pictures. |
| `--absolute-window-lock <output>` | Verifies physical placement, restore, minimum bounds and release on another window thread. `--windows-snap-drag` is a compatibility alias for this test. |
| `--sign-tuning-checks` and `--static-settings-ui <output>` | Exercise thresholds, profile inheritance, settings for ready-made and taught signs, save errors, reopen and cancellation. |
| `--motion-settings-ui <output> desktop` or `96dpi` | Check separate left and right settings, ranges, keyboard navigation, response plot, undo and reset. |
| `--grip-point-regressions` | Run synthetic placement across lockable signs, hand pairs, motion filters and calibrated metric constraints. |
| `--resize-video-live`, `--resize-video-noise`, `--reach-stress` | The visible video test measures a real test window. The other two use simulated displays for noise and timing variations. |
| `--release-settings <output>` | Applies a test release-settings file to an isolated HandGI folder with the camera off and checks the first-start choices, kept user settings and the standalone migration. |
| `--release-settings-package <file> <output>` | The same checks on a packaged `HandGI.ReleaseSettings.json`. `check_setup_payload.py` runs this form during a release build. |

See the [6–7 December recording results](../../docs/verification/2026-12-06-handgi-recorded-close.md) for the exact test inputs and outcomes.

## Services panel, Stop Services and HandGI

`ServicesAndHandGI.ps1` checks the Services window's sections, **Stop Services**, HandGI, its
windows and Flow Pills. It runs the unit checks (Stop Services against fake Windows services, and
process records against a real child process), a real HandGI and a real Flow Pills in test folders
of their own (`TLACHIHUANI_USER_DIR`; HandGI with its camera off), the native dialog audit and the
HandGI window audit (`Tlachihuani.HandGI.Checks.exe --layout`, camera off) at the desktop DPI and
at 96 DPI. The tests use stand-in Windows services and isolated HandGI and Flow Pills instances. They leave installed services and the user's running applications alone.
Tlamatini's Shoter agent takes a whole-desktop photo at each step, and the script refuses to run
while the screen is locked. Build the solution in Release first, then from a verified visible
foreground console:

```powershell
./tests/desktop/ServicesAndHandGI.ps1
```

Results go to `artifacts/verification/services-handgi-<date>-<time>/`: `run.log`, `photos/`
and the layout screenshots.

[TrayLifecycle.ps1](TrayLifecycle.ps1) checks aggregate startup, exit choices, restoring a hidden XT, cancellation and failure recovery. The exit dialog runs at desktop DPI and 96 DPI. Run it in a verified visible foreground console. See [the execution policy](../../docs/development-execution.md).

For the installer and uninstaller UI and their transactions (`SetupWizard.ps1`, `SetupTransactions.ps1`), use [the setup acceptance commands](../../packaging/setup/README.md#reproduce-a-build). [SetupFolderRelease.ps1](SetupFolderRelease.ps1) checks external and registered-MSI removal using a separately registered QA package and inert processes. It requires a verified visible administrator console. [Folder-release results](../../docs/verification/2026-12-06-installer-folder-release.md)

From a verified foreground PowerShell console, build the solution in Release, then run the native dialog audit at the desktop DPI and the Windows 96-DPI baseline. Both runs display the production forms, measure their controls at default and minimum size, and save screenshots. They also confirm that the overview's title names Tlachihuani's version in every service state. Credential and erasure views use fixtures.

```powershell
$checks = '.\tests\Tlachihuani.Checks\bin\Release\net10.0-windows\Tlachihuani.Checks.exe'
& $checks --tray-layout '.\artifacts\verification\dialogs' desktop
& $checks --tray-layout '.\artifacts\verification\dialogs' 96dpi
```
