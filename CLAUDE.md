<!-- Tlachihuani — Created for Angela López Mendoza · XAIHT · @angelahack1 -->

# Tlachihuani implementation contract

This is the onboarding document for Claude, Codex, and every coding agent working on Tlachihuani.

Latest version: **[1.15.1](docs/releases/v1.15.1.md)**, released 1 January 2027; [1.2.0](docs/releases/v1.2.0.md) was the
companion of Tlamatini v1.99.0. [1.0.0](docs/releases/v1.0.0.md) was Tlachihuani's first official release after several
pre-releases (0.1.0 to 0.40.1), as requested by Angela on 25 November 2026. Read the
[Windows setup guide](packaging/setup/README.md)
for packaging and migration, and the [10 November recovery record](docs/verification/2026-11-10-torrenter-recovery.md)
for source verification. `Directory.Build.props` declares 1.15.1. The release builder stamps numeric internal project dependency ranges alongside the product version. Internal prerelease ranges are stamped to the selected stable product version. See the [build guide](docs/release-building.md#version-and-source).

`Build-Release.cmd` is the root release entry point. It chooses the highest stable local Git tag numerically (the tag must be an ancestor of the current checkout; uncommitted changes are built and recorded in `source.json`), stamps product/internal project versions, rebuilds into fresh staging and verifies before copying the install ZIP to `dist`. It never commits, tags or pushes. See [release building](docs/release-building.md). Setup asks whether XT should appear at sign-in, always installs Start/Desktop shortcuts, and leaves all services stopped/Manual. Startup shortcuts must never start services. Preserve the distinction between the original unelevated wizard and its privileged MSI helper. The builder restores into its own package cache; when restore stalls on packages that cache has never held, follow [When restore stalls](docs/release-building.md#when-restore-stalls) instead of retrying.

## Torrenter file erasure · 1.15.1 · 1 January 2027

Review the [erasure guide](docs/torrenter.md#erase-files) and [dummy-file checks](docs/verification/2027-01-01-documentation-audit.md#torrenter-erasure-follow-up) before changing delivery or file removal. Preserve the approved absolute paths, creation evidence for delivered copies and the checks on open Windows handles. Use [test_erasure.py](tests/integration/test_erasure.py) with the private Jobs runtime and disposable files under `artifacts/verification`.

## The door for Tlamatini

`Tlachihuani.Control.exe --api` answers one JSON request from Tlamatini's agent Tlachihuani-Controller. [abilities.json](src/Tlachihuani.Windows/abilities.json) is the master list of abilities, signs, actions, settings and limits, and the [guides](src/Tlachihuani.Client/guides) are in English and Spanish. **When you add a sign, an action, a setting, a page or a request, add it to that list and to a guide in both languages**, then run `Tlachihuani.Checks --controller-catalog HANDGI.EXE`. This compares catalog and guide coverage with the programs. Review the wording and behavior separately. The controller takes a named operation and typed arguments. New controller-created gestures are saved disabled. Operations marked `X` require confirmation on the PC and are refused from a phone. Never send `services.*` from an automated test. These operations can control the installed services and start HandGI with its camera. Even `check_only` for `flows.run` can open Flow Pills. Read [the door](docs/controller-door.md) and the [checks and limits](docs/verification/2026-12-29-controller-door.md).

## HandGI palm recognition and release timing · 1.14.2 · 29 December 2026

Read the [timing checks](docs/verification/2026-12-29-handgi-stability.md), [flat-hand checks](docs/verification/2026-12-29-handgi-flat-palms.md) and [25-recording comparison](docs/verification/2026-12-29-handgi-palm-continuity.md) before changing HandGI. Keep tracking, sign readings and completed actions separate. Use [Practice](docs/handgi.md#palm-up-and-palm-down) with explicit palm bindings to check repeats. The factory and saved libraries in the comparison do not bind the four palm directions.

## Several xaiht.org accounts at once · 1.14.1 · 28 December 2026

`XaihtLinks` ([XaihtLinks.cs](src/Tlachihuani.Tray/XaihtLinks.cs)) keeps one `XaihtLink` for each saved computer key, up to eight, all connected together. Adding, refusing or removing one account must never interrupt another. Only a newer key for the same website user and origin replaces an earlier one. In `xaiht-link.json` the newest account stays in the top-level `server` and `key` fields, which 1.14.0 and earlier read; the rest are in `others`. An ordinary file error keeps the running connections. Run `Tlachihuani.Checks --xaiht-links-checks` with an isolated `TLACHIHUANI_USER_DIR`, then the visible [two-account test](tests/integration/xaiht_two_accounts.py). Read the [guide](docs/xaiht-link.md#several-people-on-one-pc) and the [checks and limits](docs/verification/2026-12-28-several-accounts.md).

## Old connections and accounts · 1.14.0 · 28 December 2026

`OldData` ([OldData.cs](src/Tlachihuani.RC/OldData.cs)) erases what a newer connection or account replaced. Remote-Controller sweeps once an hour. It erases revoked permissions, accounts disabled and unopened for seven days, and accounts unopened for seven days while an enabled account with the same name, edition and Windows user was opened within that time. An account with accepted or running work waits. The first sight of an account only starts its days, so an upgrade never erases one at once. The days live in `state/last-open.json`: never add a field to `state.json`, which rejects unknown members and would stop an older version from starting. Saving a new computer key's accounts erases the permissions of this PC's earlier connection for the same website user. **Accounts… → Erase old accounts…** sends the native operation `erase-accounts`, which refuses an account that is open (`account_in_use`). A failed sweep waits for the next hour and never stops the service. Erasing cannot be undone. Keep Tlamatini's own chats out of it. Run `Tlachihuani.RC.Checks` and `Tlachihuani.Checks --xaiht-accounts-dialog`. Read the [guide](docs/xaiht-link.md#old-connections-and-accounts) and the [checks and limits](docs/verification/2026-12-28-rc-old-data.md).

## HandGI palm directions and adaptive filtering · 1.13.0 · 27 December 2026

The four [horizontal palm signs](docs/handgi.md#palm-up-and-palm-down) distinguish **Left-Palm-Up Hand**, **Left-Palm-Down Hand**, **Right-Palm-Up Hand** and **Right-Palm-Down Hand**. Keep the anatomical hand and palm direction independent of height, screen position and preview mirroring. `PalmDirectionEvidence` reads the finger joints and depth. A clear pose excludes competing signs on that hand. A taught replacement keeps its original hand and direction. Preserve the same names across Statics, Dynamics, Practice, Last signs and logs.

`ImpulseDenoiser` checks for widespread isolated bright or dark pixels before sampling. Preserve the original capture and preview. Keep the 90% hand presence minimum for starting a named sign and collecting a training example. Read the [verification notes](docs/verification/2026-12-27-handgi-palm-directions.md) and [retraining results](docs/verification/2026-12-27-handgi-palm-retraining.md) before changing recognition or filtering. Check both hands, a turn during a window or key hold, and controls for other signs with the camera off.

## HandGI side hands and picture noise · 1.12.0 · 27 December 2026

[Left-side Hand and Right-side Hand](docs/handgi.md#side-hands) require four extended fingers together, pointing up with the little-finger edge facing the camera. `SideHandEvidence` checks width, depth, extension and thumb direction. A clear profile belongs to one anatomical hand and excludes competing sign scores. Preserve the distinction between an upright palm, an inclined palm and an edge-on hand in Statics, Dynamics, personal replacements, Practice and Last signs.

`SamplerGraph` reduces isolated specks. `HandTracker` can retry a weak acquisition at other scales and angles, adjust contrast or try a reflected view with fresh pixels. Preserve the 90% presence minimum for starting a named sign and collecting training samples. The [calibration and replay record](docs/verification/2026-12-27-handgi-side-hands.md) separates misses from wrong signs and documents which video frames helped fit the detector.

## HandGI camera changes · 1.11.1 · 24 December 2026

Windows' `MediaCapture` object is opened and closed on pool threads, never on a window's thread. `CameraCapture.OpenAsync` runs `OpenCoreAsync` through `Task.Run`, and `DisposeAsync` hands `CloseAsync` to `Task.Run`. A close from the window's thread ended HandGI with an access violation when the camera was changed or stopped. Keep every Windows Runtime camera object off window threads. Exercise `--engine-regressions` and `--host-regressions` with the camera off. [Verification and limits](docs/verification/2026-12-24-handgi-camera-change.md)

## HandGI holds through unclear pictures · 1.11.0 · 23 December 2026

A tracked hand below the shared presence level (`HandFrame.ClearPresence`, 0.90) is marked `Unclear`. During a window hold an unclear picture pauses the lane (`GrabHold.Lost`): the window stays still and the lost-hand wait runs. It must never count towards a release. A hand under a new track restores a lost lane with fresh evidence, or when it is clear, keeps the sign and returns within `ReturnReach` of the last contact. `HandTracker` retries a failed tracked crop from the last good position for up to `CoastPictures` pictures and rejects a crop that shows the other hand. Keep the default lost-hand wait. Run `--claw-grab-regressions`, then replay a local recording with `--resize-video-noise` and `--resize-video-live`, camera off. [Verification, control run and limits](docs/verification/2026-12-23-handgi-hold-noise.md)

## HandGI tilted signs and keyboard holds · 1.10.0 · 22 December 2026

Measure finger direction in camera pixels. Keep the upright check for Open hand on the static, taught, sequenced and held paths. Each anatomical hand has two tilted signs. Preserve the neutral angle between upright and tilted and keep the model label separate from the measured pose. See [the sign guide](docs/handgi.md).

A dynamic finish stage may give one hand an Alt or Ctrl hold matching the action. Indifferent and Not present cannot own keys. The other hand can send successive Tab presses while the first hand maintains its sign. Keep keyboard delivery serialized, release owned keys on interrupted tracking, and never inject input in practice. Exercise `--tilt-checks`, `--tab-sessions` and `--tilt-ui` with the camera off. [Verification and replay scope](docs/verification/2026-12-22-handgi-tilt-tab.md)

## HandGI absolute placement and sign controls · 1.9.0 · 22 December 2026

`GestureMotionSettings` belongs to the sign on one side of a stage. Locked Move maps the first contact to the visible top left. `CornerGrip` and `FrameScale` place the two corners for Resize. Retain the initial positions across asynchronous restore. Keep ambiguous tracking still and require fresh evidence to start. The active window stays on its chosen monitor for the hold. Run `--absolute-window-lock`, `--grip-point-regressions` and the [recorded checks](docs/verification/2026-12-22-handgi-absolute-lock.md). Static and taught signs have separate profile controls. See [the guide](docs/handgi.md).

## HandGI hand frames and the two-hand hold · 1.8.0 · 16 December 2026

`CornerEvidence` reads four signs from the joints: each hand has its own two frames, and the side facing the camera decides the corner it holds. A hand with a straight index finger is never a thumb sign or a fist (`Framing`), because the classifier confuses them. Two locked frames must hold opposite corners (`GestureHandCondition.LockProblem`) and use the action `GestureDesktopAction.ResizeWindow`; `GestureLibrary.Actions` gives the order of the lists, and `GestureLibrary.Upgrade` turns such a gesture saved as Move window into Resize window when it is read. Never cast a list position to the enum. The 1.8.0 approach to holding and resizing is documented in the [historical checks](docs/verification/2026-12-16-handgi-frame-signs.md).

## HandGI claw snaps like the mouse · 1.8.0 · 16 December 2026

The [1.8.0 checks](docs/verification/2026-12-16-handgi-windows-snap.md) describe the former mouse-driven grab. In 1.9.0 direct positioning leaves the mouse free. The old test name is an alias for the absolute placement checks.

## Version in the main window · 1.7.1 · 15 December 2026

`StatusForm` shows `Application.ProductVersion` without its commit as a `StudioBadge` beside **Service overview**. It must stay visible in every service state; the **Service version** card is the primary service's own report. `--tray-layout` checks both the tag and its fit, at the desktop's scale and at 96 DPI.

## HandGI on any computer and steadier recognition · 1.7.0 · 15 December 2026

HandGI must work on any computer. `GpuCatalog` prefers an NVIDIA GTX 1060 or newer, then another DirectX 12 chip, then the processor. The processor reads the camera at once while `ChipTrial` prepares another maker's chip beside it; the chip takes over only after it has read a test picture as the processor does, with no hand in view. Never make the camera wait for a chip, and use a device the user chose exactly as chosen. `SamplerGraph` averages several points of the camera picture for each point the models read. `GestureCoordinator` judges every picture in order as soon as it has been read; never go back to the newest picture at a window update. On slow devices `GestureRuntime` counts the part of a gap beyond 1/30 s as held time, and two readings in a row must still agree. With an NVIDIA card the device and the timing stay as they were. `ScaledWindow` finds the place, in an older program's own units, that Windows draws where the claw holds the window; programs that adapt to each screen keep the direct path. The release master gives new users six gestures, all switched on: the four from 1.5.1, **Prev Page** and **Next Page**. See the [measurements and limits](docs/verification/2026-12-15-handgi-response-noise-devices.md).

## HandGI static signs, lock and page keys · 1.6.0 · 15 December 2026

The original eight Statics signs in 1.6.0 used the two thumb IDs and HandGI’s own `Peace_Sign`, `Open_Hand`, `Back_Of_Hand`, `Fist_Sign`, `Claw_Open` and `Claw_Closed` IDs. The retired classifier IDs stay inert. Thumb up, Thumb down and Peace and love (mute) are the built-in fallback. The 1.15.1 installation master instead enables Right-Palm-Up Hand, Right-Palm-Down Hand and Peace and love. `ReadySignSource` says where a sign's score comes from: the classifier, `BackOfHandEvidence` (which side of the hand faces the camera, from joints 0, 5 and 17 and the anatomical hand), the claw rules or `CornerEvidence`. `AppController.ApplySignLocks` marks a Statics sign `Locked` while an enabled Dynamics gesture uses it; fusion gives a locked sign no score and the user's `Enabled` choice is kept. `PageKeys` presses Page Up and Page Down with SendInput on one worker thread and refuses while a modifier key is held. Dynamics gestures have the same two actions: `GestureDesktopAction.PageUp` and `PageDown`, appended so saved gestures keep their meaning; `WindowGestureActions.PressPage` sends one press to the active window. Statics and Dynamics are equal halves of the Gestures page. See [HandGI](docs/handgi.md).

## Capture after uninstall · 1.5.2

[Build-Release-With-Installed-HandGI.cmd](Build-Release-With-Installed-HandGI.cmd) uses the installed reader when available. After removal it captures the saved settings and gesture library or legacy diagram with the freshly built reader. Keep ordinary builds on the versioned master. See the [capture rules](docs/release-building.md#handgi-release-settings).

## HandGI claw grab and Try it list · 1.5.0 · 12 December 2026

**Claw open** and **Claw closed** are measured from the hand's joints by `ClawEvidence`, with separate start and stop thresholds. The finish stage of a **Move window** gesture may set `LeftLock` or `RightLock`. While that claw stays closed, `GrabTracker` and `WindowGestureActions` hold the active window and move it with the hand. `CameraReach` maps the camera's usable edges to the screen's edges, and at an edge the window glides. `GrabIndicator` draws the bracket and a camera map made only of shapes. Never draw the camera's picture on the screen. `HandSignWatch` fills **Try it → Last signs** with every sign, Present and Not present for each hand, never Indifferent, one line per settled change. The release master gives new users four enabled gestures: **Close**, **Maximize-Window**, **Open Start** and **Move Window**. In 1.5.1, **Minimize Window** replaced Close for new profiles. See [the claw guide](docs/handgi.md#grab-a-window-with-the-claw) and the [dated checks](docs/verification/2026-12-11-handgi-claw-grab.md).

## HandGI first-use configuration · 1.4.0 · 10 December 2026

The [versioned master](config/HandGI.ReleaseSettings.json) supplies defaults for new users. The release builder packages it as `Setup/HandGI.ReleaseSettings.json`. Use `Build-Release-With-Installed-HandGI.cmd` only for an explicit capture from the installed operator; it replaces `config/HandGI.ReleaseSettings.json` in this checkout with the captured settings, so later ordinary builds package them too. Existing user settings, profiles and gestures take precedence. See [first-use behavior](docs/handgi.md#gestures-on-first-use) and [release building](docs/release-building.md).

## HandGI Present condition · after 1.3.0 · 8 December 2026

`GestureHandCondition.Present` asks for a tracked hand in view, with any sign or none. It needs a
hand (`NeedsHand`), so it is confirmed on two readings like a sign, but it is passive like Not
present: it never starts the timer, and before the first sign `ForgetDepartedPresence` clears it
once that hand has been gone for `HandAbsenceMilliseconds`. `Repeats` lets Present lead into a sign
but not follow one; `Overlaps` keeps it from sharing a branch with a sign. A start that asks for
Present turns off the idle fast path. Checks: `PresentConditionChecks.cs`.

## HandGI gesture denoise · 1.3.0 · 8 December 2026

`GestureRuntime.cs` locks a sign stage only after two consecutive qualifying readings
(`ConfirmFrames`), dated from the first; explicit conditions such as Not present lock on one
reading. `GestureHandCondition.Sustains` keeps a locked sign on weaker evidence but never starts
one, and the joint check (`Contradicted`) lets the finger joints veto the named sign. The timer
pause treats a stage as held while it is locked or waiting for its confirming sample (`Holding`),
and an attempt is cancelled after 500 ms of certain absence of a needed hand. `TwoHandIdentityTracker`
keeps lane memory and never transfers an identity; `OpenPalmEvidence` accepts a wrist just outside
the frame. Practice restores its sample window when a new attempt starts
(`GestureActionPreview.Restore`). Checks: `GestureNoiseChecks.cs`, `HandIdentityChecks.cs` and the
Practice UI check. Read the [1.3.0 notes](docs/releases/v1.3.0.md) and the
[HandGI guide](docs/handgi.md).

## Setup transactions · 1.2.1 · 6 December 2026

Installer.exe and Uninstaller.exe run Windows Installer from their administrator helper as one
transaction (`packaging/setup/Transaction.cs`). Abort undoes installation changes, including the
identity folders the transaction created (the `UndoIdentity` and `ForgetIdentity` actions, bound
by `TLSTAMP`). Removal first asks verified installed applications to exit; applications that
exit remain stopped if removal is cancelled or fails. File rollback does not restart them.
The bar follows Windows Installer's own progress; every result is explained in plain
words (`packaging/setup/Explain.cs`). Unit checks: `tests/setup/Run-SetupUnitTests.ps1`. Visible
transaction checks: `tests/desktop/SetupTransactions.ps1`, only on the isolated QA package from
`packaging/setup/build.py --isolated-acceptance`, never on the real Tlachihuani identities. Read the
[1.2.1 notes](docs/releases/v1.2.1.md) and the [setup guide](packaging/setup/README.md).

## Website approval · 1.2.0 · 30 November 2026

XT treats the website's structured `rc_access_pending` and `rc_access_revoked`
answers as account policy. Both stop the relay watchers and clear cached identity
and answer snapshots. Pending keeps the key and its local account grants; revoked,
or a removed key (401), asks Remote-Controller to revoke the connection's local
grants and stops polling until that succeeds. A generic proxy or firewall 403
stays a network error and never erases grants. Read [xaiht.org link](docs/xaiht-link.md)
and the [1.2.0 notes](docs/releases/v1.2.0.md).

## Hosted prompt integration · 23 November review

The website path now carries real prompts and answers to an explicitly approved
running Tlamatini account through XT's outgoing HTTPS connection and the local
Remote-Controller adapter. It does not open an inbound port or add website launch,
shutdown or phone-audio controls. Diagnostics remain inert and separate from typed
commands. Retries retain identity, receipts survive reload, and full answers use
validated account-bound chunks. Ask Execs follows the existing selective policy;
Netstat is exempt, whereas the tested Executer action displayed approval.

Physical-phone English prompt/answer, reload and approval display were observed.
Real denial/no-execution and cancellation were not completed before tests stopped.
The wording-only website candidate was built but not promoted. Read the
[current integration guide](docs/xaiht-link.md) and [dated evidence](docs/verification/2026-11-23-hosted-prompts.md) before making
installation or release-acceptance claims.

## Project identity and controller

**Project root:** `C:\Development\XAIHT\repo\Tlachihuani`.
Its GitHub repository is **https://github.com/XAIHT/Tlachihuani**; the verified Git origin is **https://github.com/XAIHT/Tlachihuani.git**.

**Tlamatini reference checkout:** `C:\Development\XAIHT\Tlamatini`.
Its Django source root is `C:\Development\XAIHT\Tlamatini\Tlamatini`.
Its GitHub repository is **https://github.com/XAIHT/Tlamatini**; the verified Git origin is **https://github.com/XAIHT/Tlamatini.git**.

XT starts and stops Tlachihuani’s local components. In Tlamatini, **Panels → Tlachihuani · Remote-Controller** opens the account control panel. **Torrenter Workspace** and **Torrenter Sources** provide the Jobs interfaces. The proposed general service-lifecycle panel is described in the [integration guide](docs/tlamatini-integration.md).

The 2026-10-11 review used Tlamatini HEAD `c18d50815cfe8b1681f805fd4e76c66fbaeabaf6`, not just the older v1.78.0 tag. Recheck source before integration because this is a dated design reference.

## Read order

1. [AGENTS.md](AGENTS.md), [NEXT_SESSION.md](NEXT_SESSION.md), [architecture](docs/architecture.md).
2. [Lifecycle](docs/lifecycle.md), [control protocol](docs/control-protocol.md), [security and installation](docs/security-and-installation.md).
3. [Panel/tray specification](docs/panel-and-tray.md) and [Tlamatini integration](docs/tlamatini-integration.md).
4. [Implementation plan](docs/implementation-plan.md), [verification plan](docs/verification-plan.md), [source review](docs/source-review.md).
5. Before editing Tlamatini in a later authorized session, read its `AGENTS.md`, `CLAUDE.md`, `TestsVisiblesAndVisibleExecutionFromClaude2Codex.md`, and `docs/claude/INDEX.md` at the full checkout path above. Relevant skill paths and applicability are indexed in [skill-inventory.md](docs/skill-inventory.md).

## Torrenter and the Jobs host

The separate [Remote-Controller plane](docs/remote-controller.md) was authorized on
13 November 2026. Its source, XT controls and live Tlamatini-RC client are implemented;
read the linked implementation boundary and dated verification before claiming
remote or installed acceptance. It owns no Torrenter processes or downloads.

Read [the operating and REST contract](docs/torrenter.md). The independent `Tlachihuani.Jobs` SCM service owns the provider registry and child-process lifetime. A protected worker journal owns transfer state, permissions and durable receipts. XT manages providers on the Jobs v2 pipe. The web facade at `127.0.0.1:12064` exposes the account-scoped transfer API. Browsers sign in through Tlamatini and use its session and CSRF protection; ordinary workspace access asks for no pairing code. Native Windows enrollment supplies scoped automation credentials.

Keep the canonical workspace assets synchronized with both Tlamatini editions
when their changes are authorized. Preserve recovery semantics: completion is
separate from stopped peer activity; current errors are not historical errors;
reported seeds are not connected peers. The scheduler yields a stalled slot only
to blocked eligible work (180-second stall, minimum 60-second retry). Publication
waits for the disk-complete pause alert. Source and installed acceptance are
separate evidence; see the linked verification record.

## Flow Pills · 25 November 2026

**XT → Flow Pills…** (`Tlachihuani.Tray.exe --flow-pills [files]`) is a separate per-user
window, not a Session 0 service. It opens, draws and runs Tlamatini's `.flw` flows and
`.fpmt` flow pills, up to 256 at once by default, each on its own thread and in its own
kill-on-close Windows job, with every log tailed independently. Opening never runs a flow.
Runs use only the agent templates, Python and `config.json` of the Tlamatini that publishes
itself in `HKCU\Software\XAIHT\Tlamatini`. End processes only through the run's job; wait
for `FlowRegistry.Idle` before closing. Keep the compiler and the pill validator in step with
Tlamatini. Since 1.1.0 (commit `41b045a`) the open window publishes
its process record (`process.json`): **Services… → Runtime → Flow Pills → Stop** asks it to
stop every flow and close, and Stop Services ends it at once. Read [Flow Pills](docs/flow-pills.md)
for behavior, limits and dated evidence. It ships in 1.0.0 through 1.15.1 and is verified from
source; the installed 1.0.1 package has not been checked for it.

## HandGI

Open **XT → Show panel → Services… → Runtime → HandGI → Signs…** for the **Gestures** tab. In 1.15.1, Statics offers 22 built-in signs. The 1.15.1 package enables Right-Palm-Up Hand, Right-Palm-Down Hand and Peace and love for new users: volume up, volume down and mute. The other 19 start off. Without the release master, the built-in defaults are Thumb up, Thumb down and Peace and love. Individual signs can control sound, press Page Up or Page Down or send Alt+Tab or Ctrl+Tab once. An enabled Dynamics gesture reserves its signs in Statics and keeps the user's saved choices.

Each hand in Dynamics offers 15 signs plus Present, Indifferent and Not present. Use one or both hands in timed stages. A completed sequence can control the active window, open Start, press page keys or switch applications and tabs. Close sends Alt+F4 to the visible foreground window at completion. Use **Lock** to move or resize a window, or **Alt** or **Ctrl** to hold the modifier for repeated Tab presses by the other hand. Practice shows the match without issuing the desktop action. See [HandGI](docs/handgi.md).

HandGI runs in the signed-in user’s session. XT communicates through a user-scoped pipe and uses the verified process record to end it. Run tests with an isolated `TLACHIHUANI_USER_DIR` and `--camera-off`. Consult the [claw grab and Try it checks](docs/verification/2026-12-11-handgi-claw-grab.md), [recorded Close and Explorer checks](docs/verification/2026-12-06-handgi-recorded-close.md), [original HandGI checks](docs/verification/2026-11-27-handgi.md) and [29 November audit](docs/verification/2026-11-29-gesture-control-audit.md) for the scope of each test.

## Original service design decisions

- SCM service name and display name: `Tlachihuani`; own-process Windows service.
- The original service and its tray companion are `Tlachihuani.Service.exe` (SCM/Session 0 or explicit development console) and `Tlachihuani.Tray.exe` (signed-in user's session).
- `Tlachihuani.Control.exe` implements synchronous JSON/SCM bridging. `Tlachihuani.Elevated.exe`, durable operation receipts and host consent are still future work. XT's **Stop Services** ends every service itself ([ForcedStop.cs](src/Tlachihuani.Windows/ForcedStop.cs)); see [panel and tray](docs/panel-and-tray.md).
- C#/.NET 10 Worker Service + WinForms tray; solution `Tlachihuani.slnx`, SDK `10.0.401`, WindowsServices package `10.0.12`, lock files saved in each project. See [implementation status](docs/implementation-status.md).
- Reuse the existing XT icon copied from `C:\Development\XAIHT\Tlamatini\Tlamatini.ico`, with provenance in `assets/branding/`. Do not generate a replacement logo.
- Local-only named-pipe IPC, explicit Windows ACLs, bounded/versioned messages. Tlamatini exposes authenticated same-origin web endpoints; the browser never talks directly to the service.
- No dependency on Tlamatini's Django database, Python imports, RAG/model loop, agent pool, or process reaper.
- Install, update, uninstall, and application data are owned by Tlachihuani. Do not reuse Tlamatini's installer or database handling.
- Stop/kill are different actions. A killed process must remain stopped for the current boot, and success must be observed through SCM and process exit. First-release SCM crash-restart actions are off.
- The tray remains available to show a stopped or unavailable service. Exit Tray offers ending all Tlachihuani activity or hiding XT while preserving its background work. Closing the overview alone only hides that window. Explicit Start Services attempts all five components even when one fails; legacy opt-in settings must not skip one.

## Development conduct

Follow [development-execution.md](docs/development-execution.md): verified visible foreground development console; explicitly headed browser automation; no invisible test or diagnostic; monitor live and retain exit codes. This is not a requirement for extra end-user service consoles.

Work within this project unless the user broadens scope. The existing GitHub repository is listed above. Do not create additional repositories or remotes, commit, publish, or push without instructions. Preserve authorship and never rewrite history.

Angela explicitly rejected Snyk on 2026-10-11. Do not use its skills, hooks or tools. Its global Codex server/hooks/skills were disabled at her request. NuGet audit remains enabled for this solution.

Tlamatini's protected SQLite backup/restore mechanics are out of scope. Its `build.py` erases its development database and dist tree; do not run it for this project. No source changes there, database migrations, installations, registry writes, or service registrations were performed for this scaffold.

## Completion standards

Use separate evidence for design review, unit checks, native SCM/service checks, tray UI, Tlamatini panel and website integration, and installed release acceptance. A JSON fixture, mockup, or exit code alone cannot prove a running service or a visible tray icon.

Torrenter is the first Jobs provider. Add later providers through the Jobs registry, and keep torrent-specific operations in its adapter. Consult the dated verification records before claiming installed acceptance.
