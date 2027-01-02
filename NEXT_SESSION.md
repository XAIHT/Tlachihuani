# Tlachihuani handoff · 1 January 2027

**[Tlachihuani 1.15.1](docs/releases/v1.15.1.md)** was released on 1 January 2027. The following dated entries record the behavior and test results at each checkpoint. The [build guide](docs/release-building.md) records the 7 December audit of 56 internal dependency ranges set to the December preview in 12 lockfiles at that time. The 1.15.1 builder also stamps these ranges.

## Torrenter file erasure · 1.15.1 · 1 January 2027

Review the [erasure guide](docs/torrenter.md#erase-files) and [dummy-file checks](docs/verification/2027-01-01-documentation-audit.md#torrenter-erasure-follow-up) before changing delivery or file removal. Preserve the approved absolute paths, creation evidence for delivered copies and the checks on open Windows handles. Use [test_erasure.py](tests/integration/test_erasure.py) with the private Jobs runtime and disposable files under `artifacts/verification`.

## The door for Tlamatini · 1.15.0 · 29 December 2026

`Tlachihuani.Control.exe --api` lets Tlamatini's agent Tlachihuani-Controller explain and control HandGI, Flow Pills, XT and the phone connection. It came with 1.15.0. On 30 December all eight read-only guide and search flows passed with the installed 1.15.0, four per Tlamatini edition. Installed changes, permission windows, service control and running a Flow Pill through the agent still need separate checks. Read [the door](docs/controller-door.md) and the [checks and limits](docs/verification/2026-12-29-controller-door.md). Still to do with a person: connect a phone from zero to **Online** with a test account, using the agent's guide.

## HandGI palm recognition and release timing · 1.14.2 · 29 December 2026

Read the [timing checks](docs/verification/2026-12-29-handgi-stability.md), [flat-hand checks](docs/verification/2026-12-29-handgi-flat-palms.md) and [25-recording comparison](docs/verification/2026-12-29-handgi-palm-continuity.md) before changing HandGI. Keep tracking, sign readings and completed actions separate. Use [Practice](docs/handgi.md#palm-up-and-palm-down) with explicit palm bindings to check repeats. The factory and saved libraries in the comparison do not bind the four palm directions.

The final adjustment reduced extra four-direction completions from 25 to 17 on three left-hand sweeps over six schedules. Left-down readings rose from 2,899 to 2,906 of 3,965. The 263 missing left tracks remain the main gap in those intervals. The 25 videos include calibration material from one presenter. Check fresh recordings with marked releases and intentional open claws before drawing conclusions about other people. Keep recordings and capture logs local.

## Several xaiht.org accounts at once · 1.14.1 · 28 December 2026

Angela connected a computer with one Google account and then her phone with another, and the computer went offline: XT kept one key and the second replaced the first. [1.14.1](docs/releases/v1.14.1.md) keeps [one connection per account](docs/xaiht-link.md#several-people-on-one-pc). The [checks](docs/verification/2026-12-28-several-accounts.md) used a local copy of the website. After installing 1.14.1, connect the first account again with a new key, because the second one's key replaced it on her PC. Two real Google accounts, an installed 1.14.1 and a physical phone have not been tried together yet.

## Old connections and accounts · 1.14.0 · 28 December 2026

[1.14.0](docs/releases/v1.14.0.md) makes Remote-Controller erase [replaced accounts and revoked permissions](docs/xaiht-link.md#old-connections-and-accounts) by itself, and adds **Erase old accounts…** to **Accounts…**. The [checks](docs/verification/2026-12-28-rc-old-data.md) used isolated data. At this checkpoint the installed Remote-Controller held 12 accounts, one in use. Recheck **Accounts…** with Angela before erasing anything. xaiht.org already has the matching step-by-step guide at `/guide` for signed-in people and erases a PC's replaced connection. Google sign-in, an installed 1.14.0 and a physical phone have not been tried with it.

## HandGI palm directions and picture noise · 1.13.0 · 27 December 2026

HandGI 1.13.0 adds [four palm directions](docs/handgi.md#palm-up-and-palm-down), for 22 built-in signs and 15 choices per hand in Dynamics. The new signs start disabled in Statics. The [camera-off checks](docs/verification/2026-12-27-handgi-palm-directions.md) cover the two fitted classifiers, adaptive median filter, earlier recordings, settings and desktop integration. The [retraining results](docs/verification/2026-12-27-handgi-palm-retraining.md) cover the additional public images and earlier clips. DirectML acquired 35 of 42 original poses, including seven of nine left palms down. The two palm videos gave 850 correct readings, 328 misses and 10 tilts in 1,188 labeled frames. Both hands’ sign names agreed with the first fit on all 4,057 older frames. Cropped hands and heavy noise still cause errors. Keep a separate live check for two simultaneous palms and actual shortcut delivery.

## HandGI side hands and camera noise · 1.12.0 · 27 December 2026

The [side-hand changes](docs/handgi.md#side-hands) add two optional signs, reduce bright and dark specks before recognition and exclude weak hand detections from training and new sign decisions. The [replay notes](docs/verification/2026-12-27-handgi-side-hands.md) include the calibration, remaining misses and camera-off checks. Both processors recognized 17 of 17 original calibration photos in all four readings and all 32 labeled side-hand frames. The 960 additional control frames triggered no side signs. Grip-point regressions passed. The next hands-on check covers simultaneous two-hand use and keyboard delivery on an installed system. See [H17–H19](docs/verification-plan.md).

## HandGI keeps running when the camera is changed · 1.11.1

[1.11.1](docs/releases/v1.11.1.md) fixes HandGI ending when the camera is changed in **Camera** settings or turned off from a HandGI window. `CameraCapture` opens and closes Windows' camera object on pool threads instead of a window's thread. Gestures and settings are unchanged. [Camera and teaching reliability](docs/handgi.md#camera-and-teaching-reliability)

The [camera-off checks](docs/verification/2026-12-24-handgi-camera-change.md) closed an unopened camera object from a real window thread twelve times with the fix, and twelve times with the installed 1.11.0 engine as a control. A change to a second camera with a live picture still needs a hands-on try. `--grip-point-regressions` failed in its own setup at this checkpoint. The 27 December side-hand checks later passed it.

## HandGI holds through unclear pictures · 1.11.0

[1.11.0](docs/releases/v1.11.0.md) keeps **Move window** and **Resize window** locked through unclear pictures and brief hand losses. An unclear picture pauses the hold. A clear hand that returns near its last contact continues it under a new identity. The tracker retries the last position of a missed hand for up to six pictures. Gestures, settings and the 0.4 second lost-hand wait are unchanged. [What changed](docs/handgi.md#grab-a-window-with-the-claw)

The [camera-off checks](docs/verification/2026-12-23-handgi-hold-noise.md) replayed a local 1,110-picture resize recording through the real tracker in thirteen noise variants and ran a control with each rule switched off. A hand crossing the face in front of a live camera still needs a hands-on try. `--grip-point-regressions` fails in its own setup and is not fixed. Do not include user recordings in the repository.

## HandGI tilted signs and shortcut holds · 1.10.0

[1.10.0](docs/releases/v1.10.0.md) adds four tilted signs. Open hand now requires upright fingers. In **Dynamics**, a finish sign can keep Alt or Ctrl down while the opposite hand presses Tab once per new sign. In **Statics**, each shortcut is a complete chord. Existing libraries and the seven-gesture release master remain intact. [Configuration examples](docs/handgi.md#cycle-through-applications-or-tabs)

The [camera-off checks](docs/verification/2026-12-22-handgi-tilt-tab.md) include the original photos and their reflections, simulated keystrokes, safe release and editor round trips at two scales. Left-hand samples captured independently, live task switching and installation on clean Windows still need hands-on checks. Do not include user photographs in the repository.

## HandGI absolute placement and sign controls · 1.9.0

[1.9.0](docs/releases/v1.9.0.md) supersedes the pointer drag and relative two-corner placement described below. A locked Move uses the first contact, and Resize uses both lock positions. A restored window may need more than one frame to settle. Both actions retain the original contacts. Static and taught sign controls are saved in the profile. Dynamic sign settings belong to each hand in each stage. Keep the master in `config/HandGI.ReleaseSettings.json` unless Ángela requests a capture.

[Recorded verification](docs/verification/2026-12-22-handgi-absolute-lock.md) covers an owned test window and simulated variants with the camera off. Repeat live camera and installation checks separately. The [Spanish manual](output/pdf/HandGITlachihuaniTechnicalDesign_Spanish.pdf) includes the code reference.

## HandGI hand frames and the two-hand hold · 1.8.0

Released in [1.8.0](docs/releases/v1.8.0.md). Four new signs, two for each hand, frame a corner of a window: **Front Left Hand Frame** (upper left), **Back Left Hand Frame** (lower left), **Front Right Hand Frame** (upper right) and **Back Right Hand Frame** (lower right). Two locked frames on opposite corners hold the active window: both hands together move it, apart or closer they resize it, and opening either hand lets it go. The gesture uses its own action, **Resize window**; a two-hand gesture saved with Move window changes to it by itself. The preset **Move and resize with both hands** is in the gesture menu and starts Off; new users also get the gesture **Resize Window**, switched on, from the release master. On 16 December the new visible checks passed with the camera off on a 2560 × 1600 screen at 150 % and a 1920 × 1080 one at 100 %, and replays of Ángela's photographs and videos gave one hold per two-hand video. Ángela confirmed the hold in her installed HandGI before Resize window became its own action. [Checks and limits](docs/verification/2026-12-16-handgi-frame-signs.md) · [Using it](docs/handgi.md#move-and-resize-a-window-with-both-hands)

## HandGI claw snaps like the mouse · 1.8.0

Released in [1.8.0](docs/releases/v1.8.0.md). The claw now holds a window through Windows' own drag: HandGI puts the pointer on the window's title bar, presses the left button and moves the pointer with the hand, so Windows shows its snap layouts at the top of the screen and maximizes the window there, and snaps it into a quarter at a corner and a half at a side. Afterwards the pointer goes back where it was, and moving the mouse takes over at once. On 16 December the new visible check `--windows-snap-drag` passed every case on one 2560 × 1600 screen at 150 % with the camera off, and the window-action and claw checks still pass. Not tried yet: a real hand with the camera, two screens, and dragging other applications. [Checks and limits](docs/verification/2026-12-16-handgi-windows-snap.md) · [Using HandGI](docs/handgi.md#grab-a-window-with-the-claw)

## Version in the main window · 1.7.1

[1.7.1](docs/releases/v1.7.1.md) is released. XT's main window shows Tlachihuani's version beside **Service overview**, also while every service is stopped. The card that reads the primary service's version is now **Service version**. The layout check passes all 31 windows at 150 % and all 31 at 100 %.

## HandGI on any computer and steadier recognition · 1.7.0

[1.7.0](docs/releases/v1.7.0.md) is released. Practice and live control began evaluating observations before display updates. Recognition can still miss gestures, as the later [25-video comparison](docs/verification/2026-12-29-handgi-palm-continuity.md) documents. HandGI averages the camera picture before its models read it, and chooses its device: an NVIDIA card, another DirectX 12 chip that has proved itself, or the processor. All 20 HandGI check groups pass on the main screen with the camera off. Angela then tested the installed build with her camera: all 22 recognized gestures in Practice showed their action, and the claw, Page Up, Page Down, Minimize Window, Open Start and the volume worked live, with no warning or error in HandGI's log. No other real computer and no AMD chip have been tried yet. The claw now puts the window of an older program, one that Windows scales itself, where the hand holds it on screens with different scales; three kinds of such windows pass on two real screens. Open: other windows jump 160 units when the claw carries their corner over the edge between two screens, and **Last signs** keeps the main screen's line height on a second screen with another scale. [Measurements and limits](docs/verification/2026-12-15-handgi-response-noise-devices.md) · [Using HandGI](docs/handgi.md)

## HandGI static signs, lock and page keys · 1.6.0

[1.6.0](docs/releases/v1.6.0.md) gives Statics eight ready-made signs: Thumb up, Thumb down and Peace and love (mute) start on; Open hand, Back of the hand, Closed fist, Claw open and Claw closed start off with no action. Page Up and Page Down are new actions for both static signs and Dynamics gestures. A sign used by an enabled Dynamics gesture is locked (🔒) in Statics. Back of the hand is a sign choice in Dynamics, and Statics and Dynamics share the Gestures page evenly. The source builds cleanly and eight HandGI check groups, the visible layout check, the gesture editor's 180 checks and the window-action checks pass with the camera off; recognizing Back of the hand with a live camera has not been tried yet. [Using HandGI](docs/handgi.md)

## HandGI capture after uninstall · 1.5.2

Use the [capture launcher](Build-Release-With-Installed-HandGI.cmd) only to replace the master from saved HandGI data. After removal it waits for the newly built reader. Missing data and partial installations fail explicitly. Keep the ordinary build on the versioned master.

## Torrenter responsiveness and shutdown · 13 December

[1.5.1](docs/releases/v1.5.1.md) limits repeated libtorrent alert messages and queues trace writes without blocking the worker. The [XT panel](docs/panel-and-tray.md) distinguishes slow transfer counts from an unavailable provider or REST listener. Keep the lightweight status request for opening the workspace. During shutdown, Jobs gets extra time to checkpoint while Windows reports `stop_pending`. XT rechecks the service states before confirming shutdown. See [Torrenter](docs/torrenter.md) and the [service lifecycle](docs/lifecycle.md).

## HandGI claw grab and Try it list · 12 December

1.5.0 adds **Claw open** and **Claw closed**, **Lock** on the finish stage of a **Move window** gesture, and the grab that moves the active window while the claw stays closed. The camera's edges reach the screen's edges, the window glides at an edge, and a camera map made of shapes shows the hand; the camera's picture is never drawn. **Try it → Last signs** lists every sign, Present and Not present for each hand, never Indifferent, one line per settled change. The release master, captured from the installed operator on 12 December, gives new users four enabled gestures: **Close**, **Maximize-Window**, **Open Start** and **Move Window**. In 1.5.1, **Minimize Window** replaced Close for new profiles. All checks ran with the camera off; live use with the camera has not been tried yet. [Release notes](docs/releases/v1.5.0.md) · [Checks](docs/verification/2026-12-11-handgi-claw-grab.md)

## HandGI first-use configuration · 10 December

The 1.4.0 master initializes Close, Maximize-Window and Open Start for new users. Existing gesture libraries take precedence. The normal build reads the versioned master. The separate `Build-Release-With-Installed-HandGI.cmd` launcher captures from the installed operator before building. [Release notes](docs/releases/v1.4.0.md) · [Build guide](docs/release-building.md)

## HandGI gesture denoise · 8 December

Angela reported HandGI as unstable and supplied six recordings of her own gestures (four Close, two Maximize). The sign model was right on about 93% of frames; the losses came from the rules around it. HandGI now locks a stage only when two readings in a row agree (the hold counts from the first), keeps a held sign on weaker evidence than it needs to start one (a Schmitt-trigger hold), lets the finger joints overrule a contradicting sign, keeps each hand's identity through unclear left/right labels, accepts an open hand with its wrist just outside the picture and cancels an attempt after 500 ms without a needed hand. Practice brings the sample window back when the next attempt starts.

Replaying the six recordings, all seven actions completed at lock times of 100, 125 and 150 ms, with none missed and no false action. On the final source with the camera off: gesture rules 51/51, Practice 55/55 at 144 and at 96 DPI; the Practice check failed with its fix switched off. The HandGI UI regression check, which needs an unlocked screen, was not rerun. See the [1.3.0 notes](docs/releases/v1.3.0.md) and the [HandGI guide](docs/handgi.md).

## HandGI recorded Close and Explorer checks · 6–7 December

The **Close with right hand** preset follows an open right palm with a right fist. The other hand is indifferent. The preset uses 51% sign confidence, a 200 ms hold per required sign and an option to pause the deadline while the opening pose is held. With live control enabled, Close sends Alt+F4 to the active visible window at completion. Practice displays simulated results.

Five supplied recordings each produced exactly one eligible Close in all 100 full-video replays. The preset also passed 735 timing variations. In five separate resident-process checks, replayed observations closed five disposable Explorer windows. These checks used recorded input with the camera off. See the [measurements and limits](docs/verification/2026-12-06-handgi-recorded-close.md) and the [gesture guide](docs/handgi.md).

## Setup removal and folder locks · 6 December

Current removal code closes verified installed resident applications before file removal.
Tray releases its inherited working directory at startup and handles confirmed Windows
Restart Manager shutdown even when its overview was never opened. Ordinary Close and Hide
still preserve background activity.

Abort restores installation changes, including newly created identity folders. It does not
restart applications that exited during removal preparation. The result distinguishes those
shutdown requests from file rollback, including partial cancellation or a lost helper.
Keep this distinction in current setup wording; dated transaction evidence below remains
historical. See the [setup guide](packaging/setup/README.md) for verification requirements
and the [folder-release investigation](docs/verification/2026-12-06-installer-folder-release.md)
for the measured recovery, both completed isolated MSI removal cycles and the
verified full 1.2.1 installer. The operator can reinstall using
`dist/Tlachihuani-1.2.1-windows-x64.zip`. The camera stayed off during all checks.

HandGI's profile self-tests now exercise the production JSON codec in memory. They create
no scratch files; the separate file-persistence regression checks remain in place.

## HandGI Close and on-screen feedback · 6 December

Close resolves only the active visible HWND at completion; owned dialogs, untitled
windows and tool windows are eligible, and metadata failures do not block it.
Close now uses actual Alt+F4 through checked Windows SendInput. Other actions
retain their existing eligibility checks. A compact, nonactivating live display
shows both hands' raw signs/confidence, control state, stage progress and action
results independently of settings visibility and the volume meter. Repeating a
gesture counts its different first-stage hold immediately rather than discarding
the first 250 ms. Read the [Alt+F4 and live-feedback evidence](docs/verification/2026-12-06-handgi-alt-f4-live.md)
for current verification and installed delivery status; the [previous WM_CLOSE
repair](docs/verification/2026-12-06-handgi-close-feedback.md) is historical.
Camera-off replay does not establish live-hand recognition acceptance.

## HandGI stage locking and individual sign holds · 6 December

Confirmed stages now survive intermediate sign noise while only stable expected
continuations advance/prune shared-prefix paths. The fixed deadline starts with
the first actual-sign pair, including its hold; it never restarts on noise.
Each stage has independent left/right hold times (1–10,000 ms, default 200 ms).
Confidence accepts 25–99%; total time accepts 0.1-second steps below one second.
The existing QPC clock's 100 ns timestamp units reach the matcher without integer
millisecond truncation; they do not guarantee camera or scheduling accuracy.

Source, native owned-window, 96/144 DPI UI and actual packaged-process checks
passed with the camera off. A separate self-contained HandGI candidate preserves
the current source version 1.2.1; no installation, version stamp, commit or
publication was performed. The package, precise test counts, Windows timing
research and limitations are recorded in the
[6 December stage-locking evidence](docs/verification/2026-12-06-handgi-stage-locking.md).
Ángela's live-hand acceptance of these changes remains outstanding.

## HandGI active-window correction · 6 December

Ángela requires window gestures to target the active application when the gesture
completes, with no remembered selection. The selector and first-stage target
capture are removed; camera-off native and UI checks passed. The absent-hands
preparation correction is included. Read the [current evidence](docs/verification/2026-12-06-handgi-active-window.md)
for installed delivery status and the distinction between recognition and Practice.
At that checkpoint the checkout declared 1.2.0.

## Startup and tray-exit repair · 5 December

The installed 1.2.0 build exposed a tracing bug that overwrote Windows process
errors, preventing HandGI startup and XT exit. The tested tracing correction has
been applied to the six installed Contracts DLLs with original-file backups and
permission verification. Read the [repair evidence](docs/verification/2026-12-05-startup-trace-error.md)
for installed acceptance and corrected package status before reusing an older
installer. No gesture-recognition behavior or version number was changed by this
repair.

## Historical standalone HandGI preview · 5 December 2026

The [1.3.0-preview.1 HandGI experiment](docs/releases/v1.3.0-preview.1.md) produced a standalone ZIP. The [5 December verification](docs/verification/2026-12-05-handgi-sequences.md) records 960 public-photo replay frames on CPU and GPU, package integrity and process lifecycle. The verification used the camera-off preview. The 6–7 December record above covers the later Close gesture tests.

## 1.2.1 · setup transactions · 6 December 2026

The `v1.2.1` tag marks the commit that declares 1.2.1. It carries `31e248f`: Installer.exe and
Uninstaller.exe run Windows Installer as one transaction with Abort, real progress and
plain-language results, and undo the identity folders a transaction created. It also carries
`f871741` (the release compiler-marker repair) and `d90d0b0` (a HandGI guide correction). Read the
[1.2.1 notes](docs/releases/v1.2.1.md) and the [setup guide](packaging/setup/README.md). On
6 December 2026 Angela asked for the complete documentation to treat 1.2.1 as released; she
generates the GitHub release herself.

## 1.2.0 · approved website access · 30 November 2026

The `v1.2.0` tag (`59b4c0c`) makes XT follow the website's access decision: a key
waiting for approval keeps its local account grants, and a revoked or removed key
withdraws them through Remote-Controller. It carries 1.1.1 (`415eac8`: the HandGI
Gesture Control audit, the audit repairs and the tray exit window) and 1.1.0
(`d135256`: HandGI and Stop Services). Read the [1.2.0 notes](docs/releases/v1.2.0.md)
and [xaiht.org link](docs/xaiht-link.md). On 30 November 2026 Angela asked for the
complete documentation to treat 1.2.0 as released; the sections below keep their dates.

## HandGI, Stop Services and the 1.0.1 package · 27 November 2026

**This section is committed** as `41b045a` on `main`, the commit after `35504f5`.

- **HandGI** (`src/Tlachihuani.HandGI`, `src/Tlachihuani.HandGI.Core`): hand signs in
  front of a camera control the sound volume. XT controls it from **Services… →
  Runtime → HandGI**. **Start Services** starts it only when its Camera settings say
  **Start with the other services**, which is off by default. Read [HandGI](docs/handgi.md).
- **Stop Services** ends every service at once (`ForcedStop`). Every **Services… →
  Runtime** section now has the same light, status line and buttons, and Flow Pills
  has a **Stop** there. Read [panel and tray](docs/panel-and-tray.md) and
  [Flow Pills](docs/flow-pills.md).
- **Layout checks** for HandGI's windows found three problems. All three were fixed and
  the visible suite passed (run `services-handgi-2026-11-27-h`). Read the
  [27 November verification](docs/verification/2026-11-27-handgi.md).
- **The 1.0.1 package with HandGI** was built from the working tree before that commit
  (`20261127-222520-d6ba8cb5`) and installed on Angela's computer. Its restore first
  stalled, because the builder's own package cache had never held HandGI's packages;
  copying them from the developer NuGet folder fixed it. See
  [When restore stalls](docs/release-building.md#when-restore-stalls).
- **The ZIP in `dist` is that working-tree build** (27 November, 16:28). It replaced the
  ZIP built from the clean `v1.0.1` tag, so it carries the HandGI work that the tag does
  not have. Do not publish it as the tagged 1.0.1.
- **Still open:** Angela's own check of the three fixes in the installed HandGI (she
  stopped at the first step), real hand signs on the installed package, and a computer
  without a supported NVIDIA graphics card.
- **Do not resume the tests on your own.** Angela stopped them to get back to
  implementation.

## 1.0.1 · fix release · 26 November 2026

The `v1.0.1` tag (`4ef6b61`) stops Jobs from restarting a busy Torrenter engine: a
15-second timeout now means busy, and the engine is restarted only after a reply has
been owed for 3 minutes. Read the [1.0.1 notes](docs/releases/v1.0.1.md) and
[A busy engine](docs/torrenter.md#a-busy-engine).

## 1.0.0 · first official release · 25 November 2026

Angela committed the Flow Pills work as `a7bd0df`, tagged it `v1.0.0` and ran the
release builder, which passed its checks and wrote `dist/Tlachihuani-1.0.0-windows-x64.zip`
with its `.sha256`. The documentation now names 1.0.0 as the first official release.
That first ZIP was built before the 1.0.0 wording of `START-HERE.html`; rebuild it with
`Build-Release.cmd` before uploading. Still open: a clean-Windows installation and reboot
of the 1.0.0 package, a flow pill answered by a real Ollama model, Terminater steps, and
real-phone denial and cancellation of website prompts.

## Flow Pills · 25 November 2026

Angela asked for a Flow Pills Service in Tlachihuani that loads, draws and runs Tlamatini's
`.flw` and `.fpmt` files, many at once, each with its own logs. It is implemented as XT's
`--flow-pills` window; read the [Flow Pills guide](docs/flow-pills.md). It ships in 1.0.0
and is verified from source; it has not been installed yet.

## Documentation handoff · testing stopped on 23 November

The actual phone passed prompt/answer, same-account reload and display of an
Executer approval. **Do not resume functional tests automatically.** Angela stopped
them before denial/no-execution and cancellation were established. Netstat ran
under its intended read-only exemption; the request retained Ask Execs true.

Website source now explains **Ask before protected actions** in English/Spanish.
Its separate cloud candidate completed but was not promoted; the earlier website
deployment remains the active recorded one. New executor/alias tests were saved
but never run and no runtime fix was made. See the
[closeout record](docs/verification/2026-11-23-hosted-prompts.md#documentation-closeout-after-tests-were-stopped).

The current task updates documentation only. Do not bump versions, alter private
configuration, restart installed applications, build executables, deploy or write
Git until Angela requests the corresponding work.

## Website prompts through XT · 23 November 2026

The signed-in website now submits typed prompts to an explicitly approved local
English or Spanish Tlamatini account through the existing outgoing XT connection.
Answers, progress, approval decisions, cancellation and full-response retrieval
use the existing account adapter and chat engine. Diagnostic messages stay inert.
Read [the setup guide](docs/xaiht-link.md) and
[dated verification](docs/verification/2026-11-23-hosted-prompts.md).

Final visible source acceptance passed 76/76 checks, including one genuine model
answer per edition and separately labelled deterministic control/storage cases.
Native core passed 318, XT passed 11, website passed 203, and the seven opt-in
SQL persistence tests subsequently passed 7/7 against real isolated MySQL 8.4.13.
Existing EN/ES adapter regressions passed 309/311. The reproducible
headed harness is `tests/integration/rc_hosted_prompts.py`; final evidence is
`artifacts/rc-prompts-live-20261123-05`. All 558 checked configuration files
remained byte-identical in the final run. Earlier fixture-induced MCP seed entries
were restored exactly and mutable test catalog/cache paths now stay in artifacts.
The source and SQL acceptance did not change an installed service, normal account
or model configuration, and made no commits, pushes or deployment;
preexisting 0.39.0/readiness edits remain intact.

MySQL used loopback port 13316 and artifact-owned data/tmp/export directories.
The server shut down successfully and left no test schemas. The [MySQL acceptance record](docs/verification/2026-11-23-hosted-prompts.md#real-mysql-persistence-acceptance) describes all seven checks and identifies their original evidence files.
The production database was not used.

The subsequently authorized deployment completed on 23 November local time
(24 November 02:48 UTC). The website receipt is `PRODUCTION_VERIFIED`: Cloud Build
`b0ba924a-2c59-4deb-8150-ba65b1b66984` built source-manifest SHA-256
`8f871649fababbcfa2b5fbb449a4f9b5e1ca127c0afe0c91c46869876ba8ff29`;
running image digest
`sha256:6c2229b1409a9caeb0a82b3fab20c39eb46831273ba93978bfc3e25e6ff89ae9`
matches the accepted candidate. Public HTTPS HTML matched its SHA-256, and the
anonymous result endpoint returned 401/Bearer/no-store. The previous image digest
and candidate cleanup are recorded for rollback. The subsequent headed anonymous
production check passed **30/30**, with four English/Spanish screenshots at
390px/320px, matching served HTML and JS/CSS hashes, expected sign-in gates and
no horizontal overflow or uncaught JavaScript errors. Google sign-in was not
performed; no user cookies, authenticated account or physical phone were tested.
Evidence: `rc-rollout-20261123\website-visible-01\results.json` under the shared
artifacts directory. These results are separate from the 76-check source harness.

The installed Tray/RCServer update verified **676 files** against fresh Release
self-contained manifests, retaining existing product version **0.39.0**. Update
ID: `9f9f76a3ddfc486da1a62d4b81128959`. Account state/bindings, installation
identities, website key, Windows registration and Jobs queue/downloads were
preserved. Previous payloads plus protected RC-state/ACL backup remain available;
restore both together if rollback is necessary. All services remained Stopped /
Manual. XT was launched unelevated and its startup trace records its overview
shown; `ShowInTaskbar=false` explains why a process/window-list probe can miss it.
No additional version bump, commit or push was made.

See [the detailed rollout evidence](docs/verification/2026-11-23-hosted-prompts.md#authorized-website-and-native-rollout)
and `C:\Development\XAIHT\artifacts\rc-rollout-20261123\website-rollout.json`.
Angela has now selected **XT → Services → Remote-Controller → Start server**.
The authenticated native observation at 02:52:01 UTC confirmed Running/ready,
listener true, zero pending operations and an unchanged website-key fingerprint.
All 11 preserved account bindings were present but their Tlamatini adapters were
offline; the main and Jobs services remained stopped. After Angela opened the
installed English chat, the **02:53:35 UTC** observation confirmed **angela /
English ready**, with the other ten bindings offline and the website key still
unchanged. Angela then selected that ready account and **passed a genuine physical-
phone prompt/answer and reload of the same conversation**. Reuse the artifact's
`inspect-installed-rc.ps1` during the remaining coordinated tests.
The final rollout audit also records unchanged HEADs and whitespace exit 0 for
website/service/English/Spanish; no commits occurred. See
`rc-rollout-20261123\final-rollout-audit.json` in the shared artifacts directory.
At 21:06:28.970 local time, the exact Monitor Netstat connection-count prompt ran
without approval despite the phone checkbox being checked. Installed trace
confirmed Ask Execs true and a registered broker; native forwarding preserves
that boolean. The existing Python policy exempts this read-only Netstat operation,
so the flag was not lost. The phone label overpromised the selective policy.
Next: clarify that scope and test a genuinely gated operation, including denial
with no execution and cancellation. Those real control-path tests remain pending;
the deterministic fixture is not proof that every real tool requests approval.
HTTPS relay is not end-to-end/PQ encryption.

## Service readiness and diagnostic reports · 22 November 2026

Angela reported the generic "services have not reached API readiness" popup
after installing 0.39.0. Read-only inspection observed installed product
`0.39.0+ea04ccda990aba2c35a4e0dcc789fe7b8dd16a42`. The startup trace established
the cause: Jobs and RC reached readiness, then XT's redundant final Jobs status
request timed out at three seconds while the provider status path included
transfer statistics. XT reported failure at 21:12:20 and all services ready at
21:12:22; the second startup repeated this at 21:12:49/52. This was a false
startup-failure verdict, not evidence that all services failed to start.

Source now uses authenticated `status` with `include_impact=false` for readiness.
The Jobs handler answers it without waiting on the provider lifecycle lock or
requesting a transfer inventory. Normal status/catalog still include impact.
The real HTTP health check remains required, with its own bounded deadline.
Start confirms the whole group with bounded retries and returns that snapshot;
the tray does not replace it with a second one-shot probe. Main health and RC's
optional/off policy are checked explicitly, including configuration failures.

Probe records retain observed times, durations, SCM states, PIDs/native exit
codes, provider fields, HTTP status/body (4096-byte limit), exceptions and stack
traces. Service action failures offer a resizable report and **Copy report**.
The last redacted report is saved beside Tlachihuani.log as
`Last-service-error.txt`; original failures survive subsequent refresh failures
or recovery. Services and Remote-Controller action dialogs use the same report.
Credentials, private-key blocks and escaped JSON secret values are masked.

Run `scripts/Test-ServiceReadiness.ps1` visibly for the focused regressions and
native report/copy checks, followed by the existing lifecycle/IPC suite. Evidence
is under `artifacts/service-readiness-*`; original installed observations and
the precise startup timeline are under `artifacts/readiness-investigation`.
Final run `service-readiness-20261122-213315-1607ad` passed 14 focused checks and
10 existing lifecycle/IPC checks, with zero build warnings/errors, locked restore,
NuGet audit and whitespace validation passing. The native report screenshot is
`fixtures/service-error-report.png` within that run; `result.json` reports exit 0.
Keep failed harness attempts as evidence: early launches lacked PATH, one test
had a nullable compile error, and regenerated lockfile CRLF failed whitespace
validation. Those issues were corrected. No installed service or download was
changed; all three services were observed stopped at 21:31. The current 0.39.0
version edits were preserved. Source verification does not certify the installer:
Angela still needs to rebuild/install, then repeat Start Services step by step.

## Stable log browsing · 22 November 2026

Angela's production walkthrough reached website receipt **message #1 written**
for `RC-TEST-001`, but manual confirmation in the log is still pending. The old
viewer snapped to the end when scrolling left the caret at EOF, and its paused
append path had no memory bound.

The viewer now pauses on browsing intent, reads 256 KiB pages from disk, searches
in cancellable chunks and keeps the same opened file through rotation. **Follow
live** explicitly returns to the current file. **Search all log files**, enabled
by default, scans current/retained files with up to four parallel workers,
progress, cancellation, ordered results and explicit incomplete-coverage notices.
Clear it to search just the selected file. It does not trace its own UI updates.
See [the guide](docs/log-viewer.md) and
[focused evidence](docs/verification/2026-11-22-log-viewer.md).

Version remains **0.38.0**. Installed XT and the live connection are untouched.
Next: open the rebuilt read-only preview with `scripts/Open-LogViewer.ps1`, then
guide Angela one step at a time to find `RC-TEST-001`. A later package update is
needed to replace the installed viewer. Do not resend the first test message or
claim installed acceptance from the synthetic checks.

## Verbose trace log, quiet idle loops and 0.38.0 · 21 November 2026

Every Tlachihuani process now writes a statement-level trace log. Product
projects are compiled from traced copies of their sources
(`tools/Tlachihuani.TraceWeaver`, wired in by `Directory.Build.targets`); the
Torrenter engine uses `workers/torrent/tracing.py`, setup logs each step and the
scripts use `scripts/script_trace.py` or `scripts/Trace-Script.ps1`. The services
write under `%ProgramData%\XAIHT\<service>\logs`, and XT copies their lines into
`Tlachihuani.log` (256 MB per file, 40 kept), so **See log** shows everything.
Polling loops run each pass inside `TraceLog.Pass` (`tracing.pass_scope` in the
engine): an identical pass is not written, so an idle loop writes one line every
ten minutes. Files marked `// tlachihuani:trace-off`, including XT's window
painting in `StudioForm.cs`, are not woven. See the
[0.38.0 notes](docs/releases/v0.38.0.md).

`Directory.Build.props` and the internal lock references now declare **0.38.0**,
matching the `v0.38.0` tag, and every current documentation pointer names 0.38.0.

Next: build and install a 0.38.0 package (uninstall the current Tlachihuani first;
downloads and identities stay) and confirm that an idle Tlachihuani.log grows by
only a few lines. Only a Debug build of XT was compiled for this version.

## xaiht.org link, Tlachihuani.log and 0.37.0 · 19 November 2026

XT now writes **Tlachihuani.log** (`%LOCALAPPDATA%\XAIHT\Tlachihuani`) and shows it
with **Services → See log**. A new **xaiht.org** tab connects the computer to the
**Tlamatini-RC** page on xaiht.org with a one-time `xrc_` key; XT asks xaiht.org
for messages over outgoing HTTPS (25-second long polling), so the page shows the
computer online from any network, and each JSON message sent with **SEND** is
written to the log and acknowledged. Messages are only logged. The website side is
in the XAIHT `web-app` repository. The visible end-to-end check passed **21/21**,
twice, against the real page served locally with a memory store. See the
[guide](docs/xaiht-link.md) and the [19 November record](docs/verification/2026-11-19-xaiht-link.md).

`Directory.Build.props` and the internal lock references now declare **0.37.0**,
matching the `v0.37.0` tag, and every current documentation pointer names 0.37.0.

Next: deploy the web-app to xaiht.org and test SEND against the real site (its
Cloud SQL tables have not been exercised yet). Build and install a 0.37.0 package:
the installer does not install over 0.36.0, so uninstall the current Tlachihuani
first (downloads and identities stay).

## XT workspace sign-in and 0.36.0 · 17 November 2026

XT **Services → Runtime → Open workspace** now opens `127.0.0.1:12064/?signin=1`,
and the Jobs launcher sends the browser to the edition's login page before the
workspace. The queue shown therefore belongs only to the account that just
signed in; **Open downloads** keeps the current login. Headed source checks
passed **20/20 English and 20/20 Spanish** on isolated ports. See the
[17 November record](docs/verification/2026-11-17-workspace-signin.md).

`Directory.Build.props` and the internal lock references now declare **0.36.0**,
matching the `v0.36.0` tag, and every current documentation pointer names 0.36.0.
The installed XT and Jobs still run their previous build until a package with this
change is installed.

Next: build and install a 0.36.0 package with this change when Angela authorizes it
(installing Jobs restarts it and checkpoints active transfers), then click
**Open workspace** in the installed XT.

## Approval synchronization and latest predeployment scope · 15 November 2026

Angela found a real installed failure: approving RC-TEST-02 in RC completed the
command but left the main chat approval modal open until Ctrl+R. Development fixes
now synchronize the exact request across main English, main Spanish and RC, make
answers atomic, and prevent stale prompts/receipts from affecting newer approvals.
The canonical client and packaged mirrors use shell cache v13.

Final checks: 307 English, 309 Spanish, 294 RC core, 41 headed approval UI,
15 client, 89 hosted relay/browser, 25 real OIDC and 8 Linux-container checks.
All 18 packaged assets match canonical/source/built Windows/built cloud copies.
See [correction and complete evidence](docs/verification/2026-11-15-approval-sync.md)
and [the full predeployment checklist](docs/remote-control-predeployment-checklist.md).
Initial failures and corrected final runs are retained. No installed application,
release version or production deployment was changed; no commit/tag/push.

Angela will rebuild/reinstall both main editions and then Tlachihuani. Verify the
exact installed payloads against those builds before resuming with RC-TEST-02 in
both windows, then denial/cancellation and the remaining local/hosted checks.
The prior walkthrough only covered the local installed connection. The latest
cloud code still accepts only development-loopback and rejects public origins;
xaiht.org deployment and real external-phone acceptance remain explicit gates.

All owned test processes/containers are closed, test ports are free, compiler
servers are stopped. Other containers were running, so Docker Desktop was left
on. The approval console stays open and its queue ends with finish.ready; do not
restart it. Artifacts: rc-approval-sync-20261115 and hosted validation
20261115-195008-4d96aa8e.

## Hardening review and revised videos · 15 November 2026

Reviewed the new RC queue, connector, revocation and execution-mode changes.
Fixed two reproducible defects in development: exponential retry overflow after
1,024 failures in both main editions, and receipt wording that could conceal an
unknown execution outcome. Canonical/client mirror assets match; shell cache v12.
Final regression stages passed 1,013 checks; the initial OIDC foreground failure
and its successful 25/25 retry are both retained. No installed update or deployment.

Revised EN/ES videos are in `artifacts/rc-hardening-review/watch/Watch.html`,
with 12 chapters each, narration/captions, and 36 recorded assertions. They show
expanding execution modes, Multiturn dependencies, uncertain results and late
completion without resubmission. Prior videos remain historical. See
[findings, evidence and qualification limits](docs/verification/2026-11-15-hardening-review.md).
Passing this development campaign does not establish mission-critical readiness.
All owned test workers/containers are closed and test ports are free. The
hardening-review console is left open; its queue ended with `finish.ready`.
Do not restart old test queues. The installed applications remain untouched.

## Recorded hosted walkthrough · 15 November 2026

Actual English (3:32) and Spanish (3:50) development-lab videos are available in
`artifacts/rc-hosted-video/watch/Watch.html`, with narration, captions and twelve
chapters each. The share ZIP excludes test credentials and browser profiles.
Thirty combined OIDC/connector/browser/sample assertions passed. The main adapter
is deterministic test data; this does not certify the unfinished public product.
See [recording evidence](docs/verification/2026-11-15-hosted-video.md).

## Hosted RC development foundation · 15 November 2026

Implemented the hosted client in English/Spanish, cross-platform cloud
OIDC/directory/relay, and service-owned outbound connector for the explicit
HTTPS loopback development profile. **443 distinct checks passed**: 51 API/relay,
34 headed hosted-browser, 25 real Keycloak/OIDC, 8 Linux-container, 285 RC core
and 40 final local rich-response cases (20 per edition). See
[the complete record](docs/verification/2026-11-15-rc-hosted-development.md) for
source hashes, fixtures, the retained foreground-guard interruption and resumed
stages. Use [the runner guide](docs/hosted-development.md), also available
[in Spanish](docs/hosted-development.es.md).

This is a development foundation, not the completed public remote product.
The relay can read lab traffic. Public/PQ modes fail closed; reviewed endpoint
crypto, independent trusted-client delivery, consumer account provisioning,
production operations and external-phone/installed acceptance remain open.
No deployment, installation, main-account DB change, commit, tag or version
change occurred. Preserve pre-existing version/lock/MobileRoutes changes.
The canonical Tlamatini-RC source is still separate and must not be deleted.

All owned test processes/containers and compiler servers are cleaned up at the
end of this run; see the retained final-cleanup.json and visible transcript in
artifacts/rc-hosted-implementation. The existing console remains open and idle;
its queue ends with finish.ready. Do not restart an old queue automatically.

## Development rich responses and file downloads · 14 November, 17:38 Mexico City

Completed in Tlachihuani, canonical Tlamatini-RC assets and both main editions.
RC renders the same prepared HTML as main history; response canvas actions save
files locally with English/Spanish labels, original-byte verification and trusted
message-owned artifact records. Main migration 0225_remote_response_files and
module/source inventories are included. Large responses use scoped content tickets.
Read [the complete evidence and delivery record](docs/verification/2026-11-14-rc-rich-responses.md).

Passed: 20 English + 20 Spanish headed RC cases; 12 additional mobile checks;
275 English and 277 Spanish main regressions; 285 RC core checks; build and
15-file canonical/server/built asset parity. Actual parser saves and file bytes
were exercised in isolated databases. No installed update or live model campaign.
Legacy files without trusted ownership records must be regenerated.

Angela will rebuild/reinstall both main applications, then Tlachihuani. Do not
patch the running installation or delete the separate canonical client source.
Owned test browsers/hosts are stopped, .NET build servers shut down, and the
rc-rich-responses queue ended with finish.ready. Do not resume old queues.

## Development lifecycle-button fix · 14 November, 16:56 Mexico City

Start now respects observed ready/loading state as well as permission. Both controls
remain locked while a start/stop submission or receipt is pending; late receipt
responses cannot reopen completed work. Canonical and packaged development client
assets match the built output. Build, 49 headed regression checks, source whitespace
and asset hashes passed. Read [the focused report](docs/verification/2026-11-14-rc-lifecycle-buttons.md).

This update remains development-only; Angela will rebuild/reinstall Tlachihuani.
The installed applications and user grants were not changed. Test runtimes and
compiler servers were stopped afterward; no helper queue remains active.

## Development Start-permission fix · 14 November, 16:28 Mexico City

The source correction is complete: XT can edit an approved browser’s permissions,
with clear RC client guidance, stable device identity, separate Start/Stop authority
and stale-review/session safeguards. Canonical and packaged development client assets
were updated. Build, 285 core checks, 36 isolated headed-browser checks and 11 visible
dialog assertions passed. Read [the focused report](docs/verification/2026-11-14-rc-start-permission.md).

Angela explicitly requested development-only changes and will rebuild/reinstall
herself. Do not patch the active installation. No new package was produced. Existing
browser grants remain unchanged; after reinstall, enable Start in Connections →
Change permissions and reconnect without a new invitation.

Angela then requested all task background processes stopped. The owned test browsers
and isolated hosts are stopped, helper loops are absent, and the walkthrough queue
has finish.ready with no queued command. Do not restart the old queue automatically.

## Completed connection walkthrough and tutorials · 14 November 2026

The installed onboarding procedure and English/Spanish narrated tutorials are complete.
Read [the current report](docs/verification/2026-11-14-rc-connection-walkthrough.md).

- Actual XT start, real main-account enablement, invitation, fresh browser enrollment,
  full fingerprint comparison and native approval succeeded. Two real English model
  replies succeeded, including a cold-account request without opening main chat first.
- RC stop/start and reconnection preserved the main process and independent Torrenter
  state. Both repeated installed XT shortcuts restore the existing window.
- Direct XT menu, both Welcome setup links, account readiness labels, stable account
  selection, scoped capabilities and client recovery guidance are installed locally.
- Checks: 11 lifecycle, 267 RC core, 30 headed recovery (explicit adapter fixture),
  15 installed consistency/state; both tutorial chapter players passed.
- The latest RC/XT overlay verified 643 files; this is a local validation overlay,
  not a new MSI release. Both main editions have the updated external templates.
- Final observed state: RC running/ready; English main running; Spanish main stopped;
  primary service and Torrenter Jobs stopped, preserving the initial baseline.
- Deliver Spanish from artifacts/rc-video-tutorial/es and corrected English from
  artifacts/rc-video-tutorial/en-verified. Both include MP4, subtitles and a chapter
  player. They are narrated screenshots with labeled examples, not continuous video.
- Same-PC connections only. No phone/LAN acceptance, commit, push, tag or publication.
- Retained development consoles are idle. No job/update is queued. Do not replay
  earlier commands. The approved QA browser remains available for inspection.

Earlier dated records below are historical, including the strict Spanish 49/50
answer result. Today's connection checks do not replace that result.

## Completed local acceptance · 13 November, 23:28 Mexico City

The requested uninstall-first controller rebuild/install and bilingual local
acceptance are complete. Read [the final report](docs/verification/2026-11-13-installed-rc-acceptance.md).
Final evidence: `artifacts/rc-final-acceptance/20261114-051121/summary.json`.

- Controller package: `20261114-033543-1abcb41e`; all 1,475 installed runtime
  files match, setup exits 0, protected identities preserved.
- Main runtimes: English `english-20261114-0255` (7,870 files), Spanish
  `spanish-20261114-0457` (7,873 files); protected database/configuration bytes preserved.
- 50 English + 50 Spanish requests completed with all six modes exercised on/off.
  English answer checks: 50/50; Spanish: 49/50. ES050 returned
  `Cae lluvia de las nubes.` instead of only `lluvia`; preserve this failure.
- 85/85 mobile checks per edition; independent remote restart and final stop
  verified. Both main processes and HTTP listeners are stopped. All three
  controller services are running, RC is ready, and installed mobile assets match
  canonical source and repository mirror. Final verification exited 0.
- English evidence was copied from `043459` with SHA-256 provenance because its
  runtime was unchanged. Spanish was rebuilt and retested after fixing the
  `Devuelve` one-shot input-validation defect. Its source checks passed 247/247.
- Earlier failed runs remain intact. No commit, push, tag, firewall change or
  publication occurred. LAN/physical-phone checks remain deferred.

The normal test console remains open and idle. The installer finish marker is
set; no additional installation or prompt batch is queued. Do not replay the
old commands below. They are historical recovery notes.

## Historical checkpoints — superseded by the completed result
## Corrected Spanish run active · 13 November, 23:12 Mexico City

**Current acceptance:** `artifacts/rc-final-acceptance/20261114-051121`.
The corrected Spanish `spanish-20261114-0457` runtime installed successfully at
23:10 local: 7,873 hashes verified, 13 files updated, database/configuration
bytes preserved. Rollback: `artifacts/main-rc-installed-backup/214634dd2e334f7ba5d9f9447910a035/Tlamatini-Spanish`.
Spanish onboarding passed 10/10; the new remote restart/50-prompt/mobile/stop
sequence is running. English evidence is copied unchanged from run `043459` with
SHA-256 provenance; its executable remains the same tested `0255` build.

A first evidence-copy attempt (`051051`) stopped before onboarding because this
PowerShell environment lacked `Get-FileHash`. The helper now uses .NET SHA-256,
matching the installer. No prompt was dispatched in that failed handoff. The
normal queue is active; do not run the rebuild or batch again. Monitor the path
file afresh: old JavaScript monitor closures can retain the old acceptance path.
The final verification script is ready, including provenance checks and strict
five-second socket-refusal checks. Execute it only after the new run completes.

## Spanish input repair building · 13 November, 23:04 Mexico City

Original full run `artifacts/rc-final-acceptance/20261114-043459` is complete:
English 50/50 answers, Spanish 47/50, both 85/85 mobile, both remote restart/final
stop. `summary.json` verifies 100 actual requests, 97 answer checks and 170 mobile
checks. The first final socket check timed out at two seconds (Windows 10035);
its strict refusal assertion passed with a five-second deadline. No timeout was
accepted as shutdown. Both main processes are stopped.

Spanish ES016 exposed a real lexical validation defect: the one-shot prompt-shape
gate did not recognize `Devuelve` or several other text-transformation verbs.
`Tlamatini-Spanish/Tlamatini/agent/rag/interface.py` and its existing prompt-shape
regressions now cover those imperative/infinitive forms, retaining the separate
access validator. **247/247 Spanish source checks passed.** The other original
failures, ES028 `3 plumas` and ES050 a full sentence instead of `lluvia`, remain
strict answer-format failures. Every original result remains intact.

The retained normal console is executing `repair-spanish-input.ps1`: it verified
the original summary, is freezing `spanish-20261114-0457`, then installs that
Spanish-only runtime with full hashes, protected data and rollback copies.
English remains on its unchanged `english-20261114-0255` runtime. The controller
is still the uninstall-first verified `20261114-033543-1abcb41e` package.
After installation, `repeat-spanish-after-input-repair.ps1` automatically creates
a new acceptance directory, copies English JSON/PNG/log evidence with SHA-256
and origin metadata, and runs Spanish onboarding/restart/50/mobile/stop afresh.
Do not dispatch another copy while this command is active. Monitor build log and
`final-acceptance-path.txt` every 5–15 seconds. Final evidence verification checks
the copied English provenance and requires that its installed runtime is unchanged.

## Fresh acceptance running · 13 November, 22:35 Mexico City

The installed package is `20261114-033543-1abcb41e` (267 core and 42 gateway
checks passed; uninstall-first install verified all 1,475 files and identities).
Both main editions use the verified `20261114-0255` frozen runtimes.
The normal console queue was resumed at its verified idle foreground prompt
using `resume-visible-console.py`; its PID, creation time, owner, path, console
membership and empty prompt were checked before entering the staged command.
No duplicate console was opened and no visibility guard was bypassed.

**Active full acceptance:** `artifacts/rc-final-acceptance/20261114-043459`.
It runs both editions independently: onboarding, immediate remote restart,
50 real prompts, 85 mobile checks and final remote stop. The runner preserves
strict model-answer failures and only continues a batch with all 50 requests
completed with matching modes. Monitor every 5–15 seconds; never replay a batch.
After `complete.json`, run `verify-final-installed-acceptance.ps1` visibly and
update the final evidence. The old run and every failure remain preserved.

## Renewal repair checkpoint · 14 November, 03:36 UTC

Run `20261114-030824` completed all 50 English requests with matching modes;
46 strict answer checks passed and four failed. All four failures remain intact.
Its mobile run passed 78 checks before the host-directory picker hit an expired
RC session. The workspace opened near the end of the original 15-minute session,
but its first page-relative renewal would have happened after expiry.
The canonical and packaged mobile transport now renew immediately, use the
actual expiry, and share renewal before requests and on foreground recovery.
Mutations are never replayed. The headed gateway regression uses actual
one-minute sessions and verifies that revocation remains effective.

English stopped normally through RC at 03:35 UTC; its process and HTTP listener
closed. Spanish has not run in this acceptance. Both main editions are stopped.
Package `20261114-033543-1abcb41e` passed 267 core and 42 gateway checks,
including the real one-minute renewal/revocation regression. Uninstall-first
installation completed at 03:41 UTC: all 1,475 files match, both setup exits 0,
all protected identities preserved. The fresh full bilingual run is queued in
the normal console; Windows refused its focus switch and Angela was asked to
bring that existing console to the foreground. The 90-second guard then timed
out and ended the queue before a new acceptance directory was created. Angela
was asked to run `& 'C:\Development\XAIHT\repo\Tlachihuani\artifacts\rc-local-diagnosis\visible.ps1'`
in that same console. `command.ready` remains staged; no new prompt was sent.
The queue script now catches later foreground timeouts and keeps the request
pending; it still verifies actual visibility before executing anything. Inspect
queue/report state before issuing another command. The runner preserves strict
answer failures while continuing only when all 50 requests and modes succeeded;
transport, permission, mobile or lifecycle failures still stop the sequence.

Older sections below are historical checkpoints, not current run instructions.

## Fresh installed run · 14 November, 03:08 UTC

**Active acceptance:** `artifacts/rc-final-acceptance/20261114-030824`.
Both `20261114-0255` frozen runtimes are now installed: 7,870 English and 7,873
Spanish files verified; 11 changed per edition; protected database/configuration
bytes preserved. Rollback directory: `artifacts/main-rc-installed-backup/41b68f175a734d1fa3092afb014cdb4e`.
Controller package remains the installed `20261114-023208-81091886`.

The existing normal console is running `start-fresh-after-main-repair.ps1`, which
invokes the complete `final-installed-acceptance.ps1`. It runs English onboarding,
remote restart, 50 real prompts, 85 mobile checks and remote stop, then Spanish
independently. Monitor this run's `stage.json`, per-edition reports and
`complete.json` every 5–15 seconds. Do not restart an in-progress batch.
English EN002 returned the correct value `45` plus an unrequested explanation;
its strict answer-format check remains failed. The installed model log confirms
the model authored the extra text; RC delivered it with matching modes. When the
English batch finishes and the current command exits, queue
`continue-completed-requests.ps1`. It verifies all 50 requests actually succeeded
with all modes available, preserves answer failures without regrading/replay,
and continues mobile/stop plus the independent Spanish sequence. Any transport,
permission, missing-mode or incomplete-batch failure still stops that continuation.
Final reporting must distinguish request completion from strict answer quality;
never call an answer-format failure a pass.
The corrected answer comparator passed **10 checks**, keeping literal markup
and explicitly requested casing strict. A PowerShell array-wrapper mistake in
the preflight was fixed before this run; no prompt was sent by that failed check.

After `complete.json` exists, run `verify-final-installed-acceptance.ps1` in the
visible console and update the final report/handoff with the actual outcome.
All earlier run directories and their failures remain preserved. The response
repair checkpoint below now describes completed building/installation work.

## Active response repair · 14 November, 02:59 UTC

The corrected Tlachihuani package **`20261114-023208-81091886` is installed** after
uninstall; all 1,475 runtime files matched and installation identities survived.
Fresh run `artifacts/rc-final-acceptance/20261114-023937` passed English onboarding
and immediate remote restart, then completed all 50 real prompts. Its original
report has 48 passes: one assertion wrongly required lowercase `no` instead of
the valid answer `No`; the other found actual loss of literal HTML text during RC
conversion. The model returned `<b>safe</b>`, but RC displayed `safe`. Preserve
that failure. English subsequently stopped normally through RC. Spanish has not
started in this run.

Both main editions now preserve original answer text through an owned channel
hook in `services/response_parser.py` and `remote_controller_runtime.py`, keeping
system-report/denial text and the normal rich output. **242/242 source checks per
edition passed**, including actual formatter-to-adapter regression coverage.
The normal visible console is running `repair-literal-main.ps1`: freeze English
then Spanish to `artifacts/main-rc-freeze/{english,spanish}-20261114-0255`, then
install the verified frozen runtime overlays using `Install-MainRcValidation.py
20261114-0255`. Protected database/configuration bytes and rollback copies remain
required. Do not run main `build.py`'s destructive main function.

After this command finishes successfully, queue **a fresh**
`final-installed-acceptance.ps1` in the existing verified foreground normal
console. It will copy both installation records into a new run and perform all
50 English + 50 Spanish prompts, 85 mobile checks per edition, immediate restart
and final stop. The answer comparator now accepts `No` only for the comprehension
case; explicit casing cases remain strict (8 comparator checks passed).
The unused answer-regrading continuation was removed after the actual literal
response defect was found. Do not regrade the literal mismatch into a pass.
The final evidence/state verifier is `verify-final-installed-acceptance.ps1`;
only run it after the fresh run's `complete.json` exists.

The elevated installation queue remains open in PID 43244; finish it using its
`installer-finish.ready` marker after completion. Leave the ordinary console and
headed browsers retained. Controller services remain running; both main apps
are currently stopped. Firewall/LAN stays deferred. Older checkpoints follow.

## Active installed acceptance · 14 November, 02:39 UTC

Read [the installed acceptance record](docs/verification/2026-11-13-installed-rc-acceptance.md)
first. Package **`20261114-023208-81091886`** fixes the stale heartbeat that caused
an immediate Spanish remote restart to report success without launching. Broker
regressions passed 31 checks (two symbolic-link fixtures unavailable); core 267
and isolated gateway 40 passed. Corrected uninstall-first installation is running
in the retained elevated console after Angela restarted its expired queue.
Then run `final-installed-acceptance.ps1` visibly for a fresh bilingual batch.

Earlier installed run `20261114-015347` passed English 50 real prompts, 85 mobile
checks and remote start/final stop. Spanish onboarding passed; its restart found
the now-repaired product defect before any Spanish batch prompt. Preserve all
failure/reconciliation evidence. The older checkpoints below are historical and
do not describe the current installation or count as corrected-build acceptance.

## Latest mobile work · 13 November local / 14 November UTC

Read [the mobile scope and live acceptance record](docs/remote-mobile-parity.md)
before using the older evidence below. Full touch-adapted Tlamatini is authorized,
excluding only Agentic Control Panel, Prompt Flow Panel and Admin Panel. Both
Torrenter pages and all other menu actions remain in scope. The canonical mobile
assets are in `C:\Development\XAIHT\Tlamatini-RC\public`; mirror them into this
repository's RC server `wwwroot` before packaging.

Both main editions now have rebuilt frozen runtimes installed with protected
database/configuration bytes preserved. Current source checks: 267 RC core,
235 per main edition; 40 isolated gateway checks passed on the corrected package.
Direct installed boot/login/owned-console cleanup passed 6 checks per edition.
Both installed main editions passed **85/85 real mobile interaction checks** in
visible touch-emulated Chrome, through an isolated development gateway. Spanish
and English both used the corrected packaged gateway. These checks do not certify
installed RC service integration or inference.
The latest verified package is **`20261114-012418-5334617f`**. It fixes bilingual
CSRF cookie names and workspace cookie isolation in addition to the earlier
multipart, renewal and layout fixes. Generated-file chat links now reveal the
mobile Canvas tab; the new touch regression also verifies a missing file retains
the existing document and returns a real gateway 404. `validated-mobile-build.txt`
points to this package. See the 01:35 UTC checkpoint in the mobile evidence record.

The immediately preceding build failed with WiX `ERROR_DISK_FULL`. A bounded
cleanup recovered 8.06 GiB from obsolete generated staging, retaining verified
ZIPs, logs, source, evidence and main-application backups. Do not reuse removed
staging paths; `obsolete-staging-cleanup.json` lists them. The latest package has
its complete verified installation payload. Older `005815` no longer has its
extracted `zip-check` or `payload-check` copies.

Two Windows elevation requests were canceled, most recently at 00:48 UTC on
14 November. No elevated queue started; no `installed-final.json` exists. The old
install request was removed when the Spanish defect was found. **No install
request is currently staged.** The existing installation is still the earlier
`20261113-223721-17936f9b` build. Only the normal diagnostic console remains;
`console-elevation-audit.json` found no reusable elevated development queue.
`final-idle.json` confirms both main editions exited and all three services stopped.

When Angela can handle Windows consent, queue `prepare-final-install.ps1` in the
existing visible diagnostic console. Observe `installer-ready.json`, stage
`{"build_id":"20261114-012418-5334617f"}` in `install-request.json`, restore the
installation console and verify `installed-final.json` reports the exact build.
Then run the prepared **`final-installed-acceptance.ps1`** from the unelevated,
verified foreground diagnostic console. It starts installed services/XT and runs
normal onboarding, browser RC stop/start, 50 real prompts, mobile checks and RC
stop for English, then Spanish independently. **0/100 batch prompts have completed.**
Do not count fixture/source checks as those prompts. Account activation for Spanish
already passed through its normal password-confirmed form. All changes remain
uncommitted; no push, tag or publication occurred.

Preserve the ongoing visible diagnostic console and all evidence. Do not run a
second hidden workload. Final install requires Windows administrator consent;
authorization to install is already present. Firewall/LAN work remains deferred.

## Active implementation · 13 November 2026

Angela authorized implementing the approved Remote-Controller design and at least
100 distinct tests. Read [Remote-Controller](docs/remote-controller.md) and
[the verification record](docs/verification/2026-11-13-remote-controller.md) first.
Angela also explicitly authorized changes to **both main Tlamatini applications**.
The source now has a separate RC service, core library, live client bundle, XT
controls and installed-application launch broker. English and Spanish implement
account activation and the existing chat engine with execution consent and owned
cancellation. Keep Torrenter independent and preserve database backup/restore
mechanics. Main editions remain at the latest released **1.93.5**; this work does
not bump a version or authorize a destructive main-app build.

Observed evidence: **212/212 core checks**, **210/210 main checks in each edition**
(including 16 real SQLite migration/deletion/revocation cases), 24 broker checks
passed with two unavailable symbolic-link fixtures, **54/54 HTTP checks**, and
**119/119 headed-client checks** including lost heartbeat followed by a late result
without replay. Source carriage, syntax and edition parity passed. The final r5
package verified **1,466 runtime files byte-for-byte**. Native XT layout passed
11/11 at 144 DPI. The earlier **14/14 real isolated SCM checks passed** and its
temporary service was removed; that SCM run predates final source changes.
No UAC retry is pending. Final main-account browser acceptance passed **129/129 checks** across both
editions, including actual chat/history/Proceed/Deny/cancellation/recovery,
revocation and ORM account deletion using an isolated model fixture. The driver
verified real owned Chrome foreground state before interactions and screenshots. See the verification record for paths.

Recent source behavior: **Load recent conversation** uses an account-scoped typed
history request (40 rows/24,000 JSON bytes). `RemoteControllerRevocation` retains
account-deletion intent through service outages and app restarts. Native/account
polling is bounded to four concurrent slots; an active authorization watchdog
cancels after 20 seconds without renewal. RC marks running application work
`outcome_unknown` after 20 seconds without its heartbeat, or 45 seconds for the
broker, without automatic replay; an owning adapter may reconcile its later result.

Production post-quantum transport, independent client trust/distribution, voice and
installed end-to-end acceptance remain open gates. Do not claim the whole approved
design is production-complete from source checks. Changes remain uncommitted;
there has been no push, tag or publication.

The earlier handoff below is historical context.

Work in `C:\Development\XAIHT\repo\Tlachihuani`. The separate Tlamatini reference checkout is `C:\Development\XAIHT\Tlamatini`. Read AGENTS.md, CLAUDE.md, [the Torrenter operating guide](docs/torrenter.md) and [implementation status](docs/implementation-status.md). The design baseline is Revision 05 of `TlachihuaniKickoffDesign.html` on Angela’s Desktop.

The checkout path above supersedes the original location. Product metadata and
the stamped release package use **1.15.1**. See the [11 November checkout verification](docs/verification/2026-11-11-documentation.md).

## Current version and installation evidence

**Latest version: [1.15.1](docs/releases/v1.15.1.md), released 1 January 2027; 1.0.0 was the first official release.** The [0.38.0 notes](docs/releases/v0.38.0.md) describe an earlier pre-release; the earlier [0.3.3 notes](docs/releases/v0.3.3.md) cover torrent queue recovery, accurate completion/error reporting, sortable account workspaces and the existing offline setup. Use the [Windows setup guide](packaging/setup/README.md) and [verification status](docs/implementation-status.md). The 0.1.0 workstation installation of 3 November and isolated 0.2.1 MSI checks of 4 November remain historical evidence; they do not certify a 1.15.1 installation.

The [10 November recovery record](docs/verification/2026-11-10-torrenter-recovery.md)
records 64 automated checks and 48 headed-browser checks across both development
editions. Four real local-peer transfers completed despite two silent swarms.
A read-only installed audit matched all 432 delivered files from 21 completed
jobs. Three unfinished jobs were left unchanged. Preserve those exact scopes.

The workspace uses the signed-in Tlamatini account without pairing codes. Keep
its five canonical assets synchronized with both controller editions when those
changes are authorized. Start resumes an incomplete stopped job; Resume continues
a paused one; Recheck validates a failure. Completion is separate from stopped
peer activity, and reported seeds are separate from connected peers. Jobs yields
a blocked slot after 180 seconds without payload progress and retries after at
least 60 seconds. It waits for disk-complete pause acknowledgment before hashing.
The service and controller fixes require their respective installed updates.

### Historical workstation checks · 31 October 2026

* On ANGYSLAP both services are set to Manual. The delegated operator is `ANGYSLAP\angel`. XT starts independently at user sign-in. **Start Services** brings up the services and Torrenter on port 12064. **Stop Services** leaves only XT running. Jobs has a separate manifest from the original service.
* XT is gray until both services are running and Torrenter's API responds. The context menu also offers **Show panel** and **Exit tray**. The exit label reads **Exit tray (service keeps running)** until XT confirms both services are stopped or absent and any pending change finishes. The optional historical commands are preserved in `src/Tlachihuani.Tray/TrayMenu.cs`.
* `scripts/Build.ps1 -Mode Check` covers the original lifecycle. Publish, then run `scripts/Test-Jobs.ps1` for a real private swarm and crash/recovery checks. Supply a Playwright-capable Python and an installed Chrome for the explicitly headed workflow. Follow [the visible-execution policy](docs/development-execution.md).
* The installed XT/Chrome run on 31 October exercised the native code approval, upload, all detail tabs, stop, filter and record removal. The delegated account exercised actual SCM stop and start. The original Tlachihuani registration remained stopped. Installation and update retained the independent Jobs identity.

## Next work

The root release command is now `Build-Release.cmd`; read [release building](docs/release-building.md). It rebuilds the current checkout at the latest numeric local Git-tag version and emits a checked ZIP/checksum in `dist`. Setup now asks for the optional common login shortcut and always creates Start/Desktop shortcuts. Services remain Manual/stopped after installation and reboot. The normal unelevated installer opens XT once after success; an elevated launch directs the operator to the normal Desktop shortcut.

XT controls the local Tlachihuani services. Tlamatini exposes **Torrenter Workspace**, **Torrenter Sources** and **Tlachihuani · Remote-Controller** in its Panels menu. The [integration guide](docs/tlamatini-integration.md) distinguishes the separate service-lifecycle panel proposal.

1. Complete the release acceptance gates with a sign-out/Explorer restart, reboot, power interruption, multi-day transfer, a second real Windows login and packaged signing/rollback qualification. Keep the original service’s force-stop consent helper on its own backlog.
2. When authorized, qualify a fresh 1.15.1 package and the scheduler/disk changes on a clean Windows QA machine. Extend tracker error telemetry and rate-history visualization, and qualify large queues, network failures and disk exhaustion. The current REST and UI surfaces are listed in the [Torrenter guide](docs/torrenter.md).
3. Keep the existing Tlamatini wrapped Torrenter client compatible with the scoped REST contract. Tlamatini’s panel templates and agent catalog belong to that checkout. Preserve its protected database mechanics.

Tlachihuani upstream is [XAIHT/Tlachihuani](https://github.com/XAIHT/Tlachihuani). Tlamatini upstream is [XAIHT/Tlamatini](https://github.com/XAIHT/Tlamatini). Keep the implementation uncommitted until Angela requests otherwise. Snyk remains disabled.
