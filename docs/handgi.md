# HandGI · hand gestures

HandGI lets a person control Windows with simple hand signs in front of a camera. Nothing has to
be set up or taught first: it comes with ready-made signs. It is part of Tlachihuani and runs as a
service of the signed-in user, because the camera, the sound volume and its keyboard shortcut
belong to that user's session (never Session 0).

## Using it

XT → **Show panel** → **Services…** → **Runtime** → **HandGI**:

| Button | What it does |
|---|---|
| **Start** / **Stop** | Starts or stops HandGI. Closing a HandGI window never stops it. |
| **Pause** / **Turn on** | Pauses hand control (HandGI still watches and shows what it sees, but changes nothing) or turns it back on. **Ctrl+Alt+H** does the same. |
| **Signs…** | What each sign does: volume up, volume down, mute, a volume lever, or nothing. Turn a sign off, or teach your own by showing it three times. |
| **Camera…** | Which camera, mirror the picture, the volume display, start paused, or turn the camera off. |
| **Try it…** | Shows the signs HandGI recognises, as you make them. |

Ready-made signs: **Thumb up** turns the volume up, **Thumb down** turns it down and a **Closed
fist** mutes or unmutes. **Open palm**, **Pointing up**, **Victory** and **I love you** do nothing
until you choose an action for them. HandGI works only on this computer; it never saves or sends
pictures of you. The expert view (from the Signs window) keeps the full engine tools and turns
the camera on.

The Signs page gives each sign's name and hint the lines they need and scrolls when the window
is small, so nothing is cut off. The volume display appears at the bottom of the main screen and
never takes the keyboard from the program you are using.

**Start Services** always attempts HandGI, preserving its camera and pause choices. The old
inclusion checkbox no longer gates this explicit command. **Stop Services** ends HandGI at
once, together with every other service. **Exit Tray… → Hide XT and keep running** preserves
HandGI; **End everything and exit** ends it and its resident threads.

## Camera and teaching reliability

Starting, stopping and changing cameras share one lifecycle. A later Stop cancels a camera
choice or enumeration that is still pending, including requests from Camera settings and Expert
view. Startup preserves the saved hand-control choice only after the current start succeeds.
A camera fault immediately disables actions. If a driver keeps the processing thread blocked
past shutdown's five-second wait, HandGI reports the problem and retains that worker's resources;
it does not start another worker over them. Retry once the worker exits, or close HandGI if its
driver remains blocked.

Invalid or incomplete frames, nonfinite recognition scores and invalid decision settings cannot
keep an earlier repeating action alive. A no-hand report clears the previous hand's coordinates
and scores. Changes to trained weights and their gesture/action mapping reach the processing
thread together.

**Teach a new sign** accepts one startup request at a time. Cancel closes the teaching operation
without adding a provisional sign or publishing a late training result. Training uses a separate
copy; editing or switching the active profile rejects an outdated result. Successful results are
saved before activation, and a failed save leaves the current profile in use. Replacing a ready-made
sign at the custom-sign limit leaves the original sign enabled if replacement cannot be added.
Profile loading checks sample/label alignment, finite weights and supported format versions.
Training rejects invalid settings before allocating GPU resources, preserves training examples
when choosing validation data, and honours a zero validation fraction.

Model recovery downloads are bounded by each pinned model's size and verified against its SHA-256
before writing. They use memory instead of shared `.partial` files. A power interruption during
the final write can still require downloading that model again; an incomplete model is rejected
when loaded. The engine's command-line `run` tool reports failure even after cleanup completes.

## What it needs

- A camera.
- An NVIDIA graphics card, GTX 1060 or newer (DirectX 12). HandGI runs its models on the card
  through DirectML; no CUDA installation is needed. **Automatic** picks the best supported card.
- On a computer without one, HandGI says so (*No supported NVIDIA GPU (GTX 1060 or newer) was
  found*) and does not start the camera. The expert view's setup can choose **CPU compatibility
  mode** instead: slower, at most four processor threads, and always one core left for the window.
- Its three models ship with it under the Apache License 2.0; see
  [assets/handgi](../assets/handgi/README.md) for their sources and hashes.

## How XT and HandGI work together

- **Folder:** `%LOCALAPPDATA%\XAIHT\Tlachihuani\HandGI\` holds `service.json` (the running
  process: PID, start time and executable), `settings.json` and the taught signs (`profiles\`).
  A standalone HandGI's settings and signs are copied there once, never moved or deleted.
- **Pipe:** one per user and session, which only that user can open. XT sends `status`, `arm`,
  `disarm`, `show signs|camera|try|expert` or `stop`; any other request is refused before it is
  sent. A reply counts only when the pipe's server is the process `service.json` names.
  A command canceled while waiting for the window thread is discarded. Once its handler
  has begun, cancellation cannot undo it; dispatch retains the handler's actual result.
- **Stop Services** ends the recorded process after checking its start time and executable, so a
  recycled PID or another program is never touched.
- **Command line:** `Tlachihuani.HandGI.exe [--service] [--camera-off] [--show signs|camera|try|expert]`.
  A second launch hands over to the running HandGI and leaves. The engine's own tools stay
  available: `selftest`, `gpus`, `cameras`, `formats`, `inspect`, `run`.
- **Log:** everything HandGI does is written to `Tlachihuani.log` as component `handgi`
  (its tools as `handgi-tool`). XT's **See log** shows it.
- **Installed** in `…\XAIHT\Tlachihuani\HandGI\` with its models. A development build of XT uses the
  HandGI build of the same configuration; `TLACHIHUANI_HANDGI_EXE` names another for tests.

## Checks

`tests\desktop\GestureControlAudit.ps1` is the complete source-audit runner. Run it from a
visible PowerShell window in the repository root:

```powershell
.\tests\desktop\GestureControlAudit.ps1
```

It compiles without restoring packages, runs decision, engine, startup, teaching and command-pipe
regressions, verifies the real camera-off HandGI process lifecycle, exercises the real CPU/GPU
models and training, and opens the HandGI and tray exit windows at desktop and 96 DPI. Evidence
uses the repository's `artifacts\verification` directory or an explicit `-Output` location. Individual
checks also use isolated directories beneath repository artifacts or their build directory;
all new verification and scratch storage stays outside Windows user profiles. No camera capture or
speaker-volume mutation is performed. `-SkipBuild` reuses compiled source; optional `-BaselineCore`
compares decision regressions against an original Core DLL in a separate copied test bundle and
expects that known-defective baseline to fail. That option is for reproducing this audit, not a
requirement for ordinary regression runs. See the [29 November audit](verification/2026-11-29-gesture-control-audit.md)
for exact evidence and coverage limits.

`tests\desktop\ServicesAndHandGI.ps1` runs, in a visible window, the unit checks for Stop Services,
a real HandGI and a real Flow Pills in test folders of their own (HandGI with its camera off), and
the layout audits of the Services panel and of HandGI's windows, at the desktop DPI and at 96 DPI.
Tlamatini's Shoter agent takes whole-desktop photos at each step. It refuses to run on a locked screen.

`Tlachihuani.HandGI.Checks.exe --layout desktop|96dpi` opens, on the main screen, Signs, Camera and
Try it at their usual and smallest sizes and again after being made smaller and bigger, Teach a sign
(also its camera-off note), the Remove question and the volume display, which must not take the
keyboard. They meet the rules XT's windows meet (`DesktopChecks.cs`): no cut
or covered text, check boxes and every drop-down choice shown in full, nothing scrolling sideways,
and at the usual size every sign showing without scrolling. The camera stays off: the check never
creates HandGI's engine and does not open the expert view, which turns the camera on.

Dated results: [27 November 2026](verification/2026-11-27-handgi.md) (the three window fixes, the
whole visible suite and the 1.0.1 package with HandGI).
