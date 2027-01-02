# Implementation status · 1.15.1

Latest version: **[1.15.1](releases/v1.15.1.md)**, released 1 January 2027; 1.0.0 was the first official release after several pre-releases. Dated sections keep the versions they tested.

## 1.15.1 · Torrenter checks each copy before erasure · 1 January 2027

[XT shows the full paths](torrenter.md#erase-files) for the selected working files and the copies Torrenter can prove it delivered. The worker checks the recorded destination, including the fallback folder, and verifies the approved files before requesting deletion through the same open Windows handles. The workspace follows the receipt. The [31 dummy-file tests](verification/2027-01-01-documentation-audit.md#torrenter-erasure-follow-up) passed in ten consecutive runs. A simulated failure to undo a partial erasure showed why the remaining files must be reviewed after an interruption.

## 1.15.0 · Tlamatini explains and controls Tlachihuani · 29 December 2026

[Tlachihuani-Controller](controller-door.md) sends one request to `Tlachihuani.Control.exe --api`. The program answers catalog and guide requests locally and routes other operations to the appropriate component. The [checks](verification/2026-12-29-controller-door.md) cover the [catalog](../src/Tlachihuani.Windows/abilities.json) and [guides](../src/Tlachihuani.Client/guides) in development builds. On 30 December all eight guide and search flows passed with the installed 1.15.0, four in each Tlamatini edition. The installed checks did not exercise changes, permissions or service control. First-time phone setup and a live gesture created through the controller still need separate verification.

## 1.14.2 · HandGI palm recognition and release timing · 29 December 2026

The [gesture matcher](verification/2026-12-29-handgi-stability.md) can recover a brief interruption without crediting the gap as hold time. The [palm classifiers](verification/2026-12-29-handgi-networks.md) use hand geometry and thumb spacing. The [final replay](verification/2026-12-29-handgi-palm-continuity.md) preserved all previously successful labelled trials. In three sweeps, the four-direction test counted 17 extra actions across six schedules, down from 25. The 263 missing left-hand frames remain. Live camera performance on other people still needs independent testing.

## 1.14.1 · Several xaiht.org accounts at once · 28 December 2026

XT keeps a connection for [each xaiht.org account](xaiht-link.md#several-people-on-one-pc), up to eight, so connecting a second person no longer disconnects the first. The [checks](verification/2026-12-28-several-accounts.md) kept two accounts online together for 70 seconds in a visible test. Two real Google accounts with an installed 1.14.1 and a physical phone need a separate check.

## 1.14.0 · Old connections and accounts · 28 December 2026

Remote-Controller checks for [old data](xaiht-link.md#old-connections-and-accounts) hourly while running. It removes revoked permissions and can remove disabled or replaced accounts after seven days without use. A replacement must match the name, edition and Windows user. Unfinished work can delay cleanup. **Erase old accounts…** shows eligible accounts for confirmation. Deletion affects all connections to those accounts. Saving access under a replacement key removes the earlier permissions for the same website user on this PC.

The [checks](verification/2026-12-28-rc-old-data.md) passed on isolated data, and the accounts window was exercised on a visible desktop. The seven-day wait was tested with a simulated clock. An installed 1.14.0, a real upgrade of existing data and a physical phone need separate checks.

## 1.13.0 · HandGI palm up and palm down · 27 December 2026

The [four horizontal palm signs](handgi.md#palm-up-and-palm-down) bring Statics to 22 built-in signs and Dynamics to 15 named choices per hand. All four start disabled in Statics. They work in sequences, Practice, window locks and modifier holds. Saved assignments and the seven starter sequences are unchanged. The [adaptive filter](handgi.md#picture-noise) processes a copy of noisy frames and preserves the preview.

The [first fit](verification/2026-12-27-handgi-palm-directions.md) and [retraining comparison](verification/2026-12-27-handgi-palm-retraining.md) used the camera-off tracker. Correct DirectML readings rose from 799 to 850 of 1,188 labeled frames, including 149 of 226 for **Left-Palm-Down Hand**, up from 121. There were 328 misses and 10 tilted readings. Both hands retained their labels on 4,057 frames from six older recordings. Added noise still produced five incorrect CPU readings. These are replay results on calibration material. Live two-hand transitions, installed shortcut delivery and performance on other hardware need separate checks.

## 1.12.0 · HandGI side hands and camera noise · 27 December 2026

HandGI adds [Left-side Hand and Right-side Hand](handgi.md#side-hands) for a total of 18 signs in Statics and 13 per hand in Dynamics. A hand held edge-on with upright fingers is distinct from a palm facing the camera. Both new signs support window locks, modifier holds, practice, logs and personal replacements.

[Camera-off measurements](verification/2026-12-27-handgi-side-hands.md) cover the picture filter, 17 side-hand photos, a 552-frame video, tilted controls and public gesture photos. After calibration with the stills and selected video frames, both the CPU and DirectML recognized all 17 originals on all four readings, up from 10 of 17. Both also recognized all 17 reflections, some after a delay. Strong noise, blur and hidden fingers still cause misses. The grip-point regression suite passed in this run. Earlier results below retain their original dates.

## 1.11.1 · HandGI keeps running when the camera is changed · 24 December 2026

HandGI no longer ends when you choose another camera in **Camera** settings or turn the camera off from a HandGI window. The engine [opens and closes the camera](handgi.md#camera-and-teaching-reliability) on background threads instead of a window's thread. Gestures and settings are unchanged.

[Camera-off verification](verification/2026-12-24-handgi-camera-change.md) passed twelve of twelve closes from a window thread with the fix. The installed 1.11.0 engine failed ten of twelve as a control. The engine and host check groups passed. A change to a second camera with a live picture requires a separate check.

## 1.11.0 · Holds through unclear pictures and brief hand losses · 23 December 2026

HandGI keeps a **Move window** or **Resize window** hold while the picture of a hand is unclear, for example when the hand crosses the face. The window [waits where it is](handgi.md#grab-a-window-with-the-claw) and continues when the sign is clear again. A clear hand that returns near its last contact continues the hold under a new tracking identity. The tracker looks again at the last position of a missed hand for up to six pictures. Gestures and settings are unchanged.

[Camera-off verification](verification/2026-12-23-handgi-hold-noise.md) passed thirteen of fourteen check groups, thirteen noise variants of a recorded session through the real tracker, and a control run with each rule switched off. The grip-point group fails in its own setup. A hand crossing the face in front of a live camera requires a separate check.

## 1.10.0 · Tilted hands and keyboard shortcuts · 22 December 2026

HandGI distinguishes upright **Open hand** from a tilted palm or tilted back of the hand on either side. **Statics** lists 16 built-in signs. **Dynamics** offers 12 signs per hand plus **Present**, **Indifferent** and **Not present**. Both editors support **Alt+Tab** and **Ctrl+Tab**. In Dynamics, one hand can [keep the modifier down](handgi.md#cycle-through-applications-or-tabs) while the other repeats a sign or uses several assigned signs to advance. The seven initial gestures remain unchanged.

[Camera-off verification](verification/2026-12-22-handgi-tilt-tab.md) classified all 12 original photos and their 12 mirrored copies correctly on both CPU and GPU. Keyboard tests simulated repeated Tab presses and key release. The mirrored images do not establish performance on independently photographed left hands. Live switching in an installed session requires a separate check.

## 1.9.0 · HandGI absolute placement and sign controls · 22 December 2026

The [current HandGI guide](handgi.md#grab-a-window-with-the-claw) describes the changed behavior for locked signs. Move places the visible upper-left corner at the contact, including the last pixel on the monitor. Resize places both corners from the same observation. Both restore maximized windows using the original lock coordinates, then adjust the camera range and motion response on each valid frame. Direct positioning leaves the pointer alone and supersedes the native drag described in the historical 1.8.0 entry below. Unlocked Move keeps relative motion.

The **Statics** editor tunes a ready-made or taught sign. In **Dynamics**, each hand in a stage has its own recognition settings. A locked sign also has controls for tracking, filtering and placement. Physical motion limits use the dimensions of the active display. Older saved definitions inherit the defaults.

The [22 December checks](verification/2026-12-22-handgi-absolute-lock.md) measured four cycles from 10 × 10 pixels to the full monitor in one hold using a recorded video and a disposable Windows target. The report separates native results from the simulated display and noise tests.

## 1.8.0 · HandGI hand frames and the two-hand hold · 16 December 2026

[HandGI](handgi.md#move-and-resize-a-window-with-both-hands) has four new signs, two for each hand, and Statics now lists twelve. Two locked frames on opposite corners hold the active window, move it and resize it, with the new action **Resize window**. On 16 December the visible camera-off checks `--hand-frame-regressions` and `--hand-frame-windows` passed on two screens with different scales, with replays of recorded joints. Ángela confirmed the hold in her installed HandGI before the action was added. [Checks and limits](verification/2026-12-16-handgi-frame-signs.md)

## 1.8.0 · HandGI claw snaps like the mouse · 16 December 2026

[HandGI](handgi.md#grab-a-window-with-the-claw)'s claw holds a window through Windows' own drag, so Windows shows its snap layouts at the top of the screen and maximizes the window there, and snaps it into a quarter at a corner and a half at a side, as for the mouse. On 16 December the visible camera-off check `--windows-snap-drag` passed on one 2560 × 1600 screen at 150 %, together with the existing window-action and claw checks. A real hand with the camera, two screens and other applications have not been tried. [Checks and limits](verification/2026-12-16-handgi-windows-snap.md)

## 1.7.1 · Version in the main window · 15 December 2026

XT's [main window](panel-and-tray.md#tray) shows Tlachihuani's version beside its title in every service state. [1.7.1 notes](releases/v1.7.1.md)

## 1.7.0 · HandGI on any computer and steadier recognition · 15 December 2026

[HandGI](handgi.md) chooses what reads the hands: an NVIDIA card, another DirectX 12 chip that has proved itself, or the processor. Practice and live control judge every camera picture as soon as it has been read, and the picture is averaged before the models read it: 41 of 42 actions in noisy recordings on an NVIDIA card instead of 21, 40 on an Intel chip and 39 on the processor. The claw keeps the windows of older programs where the hand holds them between screens with different scales. New users also get **Prev Page** and **Next Page**, both switched on. On 15 December all 20 HandGI check groups passed with the camera off, and Angela used the installed build with her camera without a warning or error in HandGI's log. No other real computer and no AMD chip have been tried. [1.7.0 notes](releases/v1.7.0.md) · [Measurements and limits](verification/2026-12-15-handgi-response-noise-devices.md)

## 1.6.0 · HandGI static signs, lock and page keys · 15 December 2026

[HandGI](handgi.md) Statics lists eight ready-made signs: Thumb up, Thumb down and Peace and love (mute or unmute) start on; Open hand, Back of the hand, Closed fist, Claw open and Claw closed start off with no action. Any sign, and any Dynamics gesture, can press Page Up or Page Down. A sign that an enabled Dynamics gesture uses is locked in Statics. Back of the hand is told apart from Open hand by which side of the hand faces the camera, and is a sign choice in Dynamics. Statics and Dynamics share the Gestures page evenly. On 15 December the source built with 0 errors and 0 warnings, and eight HandGI check groups passed with the camera off (decisions, gesture graphs, optional hands, coordinator, runtime, notifications, gesture library and engine), as did the visible layout check of HandGI's windows, the gesture editor's 180 checks and the window-action checks. This record does not cover the Windows package or live camera use. [1.6.0 notes](releases/v1.6.0.md)

## 1.5.2 · Saved HandGI configuration · 13 December 2026

The [capture workflow](release-building.md#handgi-release-settings) reads saved user data with the installed reader or, after uninstall, the newly built reader. The [ordinary build](releases/v1.5.2.md) keeps the checked-in defaults.

## 1.5.1 · Torrenter responsiveness and shutdown · 13 December 2026

[Torrenter](torrenter.md) samples repeated alert messages per batch and sends trace output to a bounded queue. Disk-pause and resume-data acknowledgements still reach the transfer logic. [XT](panel-and-tray.md) reports delayed transfer counts separately from the engine and REST listener. Jobs gets extra time to save progress before forced termination when Windows reports `stop_pending`. XT checks for the final stopped state before reporting success. [1.5.1 notes](releases/v1.5.1.md) · [Shutdown deadlines](lifecycle.md#deadlines-and-recovery)

## 1.5.0 · HandGI claw grab and Try it list · 12 December 2026

HandGI recognizes **Claw open** and **Claw closed** from the hand's joints. A **Move window** gesture whose finish stage has **Lock** holds the active window while the claw stays closed and leaves it where it was last held. The camera's usable edges map to the screen's edges, the window glides at an edge, and a camera map made of shapes shows the hand; the camera's picture is never drawn on the screen. **Try it → Last signs** lists every sign, Present and Not present for each hand, one line per settled change. A new user receives four enabled gestures: **Close**, **Maximize-Window**, **Open Start** and **Move Window**. In 1.5.1, **Minimize Window** replaced Close for new profiles. The camera-off checks pass; live use with the camera has not been tested. The release builder built 1.5.0 on 12 December with the capture launcher (run `20261212-215300-a4fabeaf`, 3.7 minutes): 24 lifecycle checks, 319/319 Remote-Controller checks, 1,788 runtime files, HandGI's first start with the camera off, and the embedded-MSI and ZIP checks passed. [1.5.0 notes](releases/v1.5.0.md) · [Checks](verification/2026-12-11-handgi-claw-grab.md) · [Using HandGI](handgi.md#grab-a-window-with-the-claw)

## 1.4.0 · HandGI first-use configuration · 10 December 2026

A new user receives **Close**, **Maximize-Window** and **Open Start** from the release master. The first stage requires the participating hand to be present. Hand control starts paused. The builder can refresh the master explicitly and checks the packaged settings against the versioned file. [1.4.0 notes](releases/v1.4.0.md) · [Using HandGI](handgi.md#gestures-on-first-use)

## 1.3.0 · HandGI gesture denoise · 8 December 2026

**HandGI.** A gesture stage locks only when two camera readings in a row agree; the hold counts from the first of them, and **Not present** locks on its first reading. A held sign continues on weaker evidence than it needs to start (a Schmitt-trigger hold), and the finger joints can overrule a contradicting sign. Each hand keeps its identity through unclear left/right labels, an open hand counts with its wrist just outside the picture, and an attempt is cancelled after 500 ms without a needed hand. Practice restores the sample window when the next attempt starts. A **Present** stage asks only for the hand to be in view, with any sign, so a gesture can begin by letting the hand settle. [Using HandGI](handgi.md)

**Recognition evidence.** Six recordings of Angela's own gestures (four Close, two Maximize) were replayed through the recognizer: all seven actions completed at lock times of 100, 125 and 150 ms, with none missed and no false action. On the final source with the camera off, the gesture rules passed 51/51 checks and the Practice window passed 55/55 checks at 144 and at 96 DPI; the new Practice check failed when its fix was switched off. Live-camera use of an installed 1.3.0 package requires separate evidence.

The [1.3.0 release notes](releases/v1.3.0.md) collect the release changes.

## 1.2.1 · installer, XT and HandGI · 6–7 December 2026

**Setup and removal.** The installer and uninstaller show Windows Installer progress and report the transaction result. Before removal, maintenance verifies and stops the installed XT and HandGI processes. MSI can roll back installation changes. Applications that already exited during preparation remain stopped after a cancellation or rollback. On 6 December the initial isolated QA package passed 97/97 checks across ten cases and 629/629 setup unit checks. The final folder-release unit checks passed 658 checks for each wizard. Two isolated install/removal cycles exercised both the wizard and registered MSI routes, preserved identity files and removed the QA product directories without a reboot. Those runs used QA services and camera fixtures. [Installer folder-release verification](verification/2026-12-06-installer-folder-release.md)

**HandGI.** In addition to static signs (volume, mute, Page Up and Page Down; signs used by an enabled gesture are locked there), Gestures supports independently enabled sequences of up to 100 paired stages. The editor supports either hand alone, both hands together, independent per-hand holds, confidence and a total deadline. The Dynamics menu includes the right-hand Open hand → Closed fist preset. Practice previews the action. Armed Close sends Alt+F4 to the active visible window. A compact on-screen display continues to show hand observations, stage progress and dispatch results after Settings closes. [Using HandGI](handgi.md)

**Recognition evidence.** Five recorded performances each passed 100 full-pixel replays, yielding 500 expected Close completions. The measured observations passed 735 timing variations. In five separate tests, replayed observations closed a real disposable Explorer window with Settings and Practice closed. The camera stayed off during those checks. This verifies those recordings and the Windows dispatch path. Recognition across other users and live cameras requires separate evidence. [Recorded Close verification](verification/2026-12-06-handgi-recorded-close.md)

The [1.2.1 release notes](releases/v1.2.1.md) collect the release changes. The [setup guide](../packaging/setup/README.md) describes the installed workflows.

## 1.2.0 · approved website access · 30 November 2026

The `v1.2.0` tag points to commit `59b4c0c`. XT recognizes the website's
`rc_access_pending` and `rc_access_revoked` answers: waiting for approval keeps the key
and its local account grants, while a revoked or removed key asks Remote-Controller to
withdraw the connection's local grants. **Accounts…** shows the connected Google email.
Visible checks on 30 November 2026: a Debug build with 0 warnings and 0 errors and 21/21
XT access checks passed. These are source checks. See the [1.2.0 notes](releases/v1.2.0.md)
and [xaiht.org link](xaiht-link.md).

## 1.1.1 · HandGI audit · 29 November 2026

The `v1.1.1` tag points to commit `415eac8`. A source audit of HandGI's Gesture Control
corrected gesture decisions, capture buffers, camera lifecycle, worker lifetime, training,
teaching publication, audio teardown and model recovery; the repaired Core passed all 27
regression cases. It also carries the 27 November audit repairs (Torrenter's hung check,
HandGI command cancellation and the Flow Pills compiler's process ownership) and the tray
exit window. See the [29 November audit](verification/2026-11-29-gesture-control-audit.md)
and the [27 November repairs](verification/2026-11-27-audit-repairs.md).

## 1.1.0 · HandGI and Stop Services · commit 41b045a · 27 November 2026

**HandGI** (`src/Tlachihuani.HandGI`, `src/Tlachihuani.HandGI.Core`) controls the sound
volume with hand signs in front of a camera; XT controls it from **Services… → Runtime →
HandGI**. XT's **Stop Services** now ends every service at once (`ForcedStop`), every
**Services… → Runtime** section has the same light, status line and buttons, and Flow
Pills publishes its process so that its Runtime **Stop** can stop every flow and close it.
A new layout check of HandGI's windows found three problems, and all three were fixed.
Visible run `artifacts/verification/services-handgi-2026-11-27-h` then passed: 19 unit
checks, the HandGI lifecycle (7) and the Flow Pills lifecycle (4) in test folders, and the
Services panel and HandGI windows at 144 and 96 DPI. A 1.0.1 package built from the
working tree before that commit (`artifacts/release-builds/20261127-222520-d6ba8cb5`)
passed its package checks and was installed on Angela's computer; her own check of the
installed HandGI stopped at its first step. All of it is committed in `41b045a`. See
[HandGI](handgi.md) and the [27 November verification](verification/2026-11-27-handgi.md).

## 1.0.1 · fix release · 26 November 2026

The `v1.0.1` tag points to commit `4ef6b61`. Jobs no longer restarts a busy Torrenter
engine: a 15-second timeout now means busy, and only an engine that has owed a reply for
more than 3 minutes is restarted. The release builder built the tag with no local edits
(run `20261127-044723-c3f7fa5b`): 13 component checks, publish, setup and the MSI payload
and ZIP checks passed. `Directory.Build.props` and the internal lock references declare
**1.0.1**. A clean-Windows installation and reboot of the 1.0.1 package have not been
performed. See the [1.0.1 notes](releases/v1.0.1.md).

## 1.0.0 · first official release · 25 November 2026

Tlachihuani 1.0.0 is the first official release, after the pre-releases 0.1.0 to
0.40.1; see the [1.0.0 notes](releases/v1.0.0.md). The `v1.0.0` tag points to commit
`a7bd0df`. The release builder (run `20261125-135752-f5990157`) passed the
release-version regression checks, 13 component checks including Flow Pills, publish,
setup, and the MSI payload and ZIP verifications, and wrote
`dist/Tlachihuani-1.0.0-windows-x64.zip` with its `.sha256`. `Directory.Build.props`
and the internal lock references declare **1.0.0**. A clean-Windows installation and
reboot of the 1.0.0 package have not been performed.

## Flow Pills source implementation · 25 November 2026

XT gained a Flow Pills mode: a separate per-user window that opens, draws and runs
Tlamatini's `.flw` agentic flows and `.fpmt` flow pills (`src/Tlachihuani.FlowPills`,
`workers/flowpills/flowpills_compile.py` and the window in `src/Tlachihuani.Tray`). Each run
lives on its own thread and in its own kill-on-close Windows job; up to 256 run at once by
default, admitted by count and free memory. `scripts\Build.ps1 -Mode Check` passed 13 checks,
including the new Flow Pills check, and RC 318/318. Visible runs of the real window passed
with the agents of `C:\Tlamatini`, and a publish with the release settings carries the new
files. That pass built no installer and made no version change, tag or commit; the work
was then committed as `a7bd0df` and released in 1.0.0. A pill answered by a real model
and Terminater steps were not exercised. See
[Flow Pills](flow-pills.md#verification--25-november-2026).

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
[current integration guide](xaiht-link.md) and [dated evidence](verification/2026-11-23-hosted-prompts.md) before making
installation or release-acceptance claims. This pass changes documentation only;
existing version identifiers and installed services remain unchanged.

## Verbose trace log, quiet idle loops and 0.38.0 · 21 November 2026

Product projects are compiled from traced copies of their sources: a
`TraceLog.Enter` at every method and a `TraceLog.Step` before every statement
(`tools/Tlachihuani.TraceWeaver`, wired in by `Directory.Build.targets`). The
Torrenter engine, setup and the scripts write the same line format, and XT copies
the services' logs into Tlachihuani.log. Polling loops run inside `TraceLog.Pass`
or `tracing.pass_scope`, which leave out a pass identical to the previous one. A
Debug build of XT left `StudioForm.cs` untraced as intended; no 0.38.0 package was
built, installed or tested. See the [0.38.0 notes](releases/v0.38.0.md).

`Directory.Build.props` and the internal lock references now declare **0.38.0**,
matching the `v0.38.0` tag, and every current documentation pointer names 0.38.0.

## xaiht.org link, Tlachihuani.log and 0.37.0 · 19 November 2026

XT writes **Tlachihuani.log** and shows it with **Services → See log**. The new
**xaiht.org** tab connects the computer to the **Tlamatini-RC** page on xaiht.org;
XT asks for messages over outgoing HTTPS, the page shows the computer online, and
each JSON message sent with **SEND** is written to the log and acknowledged. A
visible end-to-end check against the real page served locally with a memory store
passed **21/21**, twice; the web-app's 171 tests passed. xaiht.org's own Cloud SQL
tables and an installed 0.37.0 package are not yet tested. See the
[guide](xaiht-link.md) and the [19 November record](verification/2026-11-19-xaiht-link.md).

`Directory.Build.props` and the internal lock references now declare **0.37.0**,
matching the `v0.37.0` tag, and every current documentation pointer names 0.37.0.

## XT workspace sign-in and 0.36.0 · 17 November 2026

XT **Services → Runtime → Open workspace** now opens `127.0.0.1:12064/?signin=1`,
and the Jobs launcher sends the browser to the edition's login page before the
workspace. The queue shown therefore belongs only to the account that just
signed in; **Open downloads** keeps the current login. Headed source checks
passed **20/20 English and 20/20 Spanish** on isolated ports. See the
[17 November record](verification/2026-11-17-workspace-signin.md).

`Directory.Build.props` and the internal lock references now declare **0.36.0**,
matching the `v0.36.0` tag, and every current documentation pointer names 0.36.0.
The installed XT and Jobs still run their previous build until a package with this
change is installed.

## Hosted development foundation · 15 November 2026

The English/Spanish hosted client, OIDC sign-in, bounded relay and outbound RC
connector are implemented in an explicit HTTPS loopback lab. **443 distinct
checks passed**, including real headed-browser, Keycloak, Linux-container and
existing RC regressions. Public Internet mode remains disabled and unfinished:
reviewed endpoint encryption/PQ, trusted-client distribution and production
account provisioning are still required. Torrenter remains independent; no
installed update or xaiht.org deployment occurred. Read the
[verification record](verification/2026-11-15-rc-hosted-development.md),
[English guide](hosted-development.md) or [guía en español](hosted-development.es.md).

## Installed connection walkthrough · 14 November 2026

The installed local-PC connection procedure now passes through real XT controls,
account enablement, fingerprint approval, real model replies, retained browser
approval and independent RC stop/start. Direct tray/setup links, restored shortcut
windows, account readiness labels and client recovery fixes are installed as a
local RC/XT validation overlay with updated external main templates. This is not
a new MSI release. See [the complete report](verification/2026-11-14-rc-connection-walkthrough.md)
for 11 lifecycle, 267 core, 30 headed recovery and 15 final installed checks, their
fixture boundaries, failures and rollback records. English and Spanish narrated
tutorials and tested chapter players are linked there. Same-PC access remains the
supported boundary; physical-phone/LAN and remote transport are not certified.
Earlier sections retain their dated verification scope and remaining gates.

## Remote-Controller source implementation · 13 November 2026

The independent `Tlachihuani.RemoteController` service, RC core, live client assets,
native control pipe and XT controls are implemented in source. The packaging source
now includes its own virtual account, Manual startup and protected data directories.
Both main Tlamatini editions now implement account activation, their existing chat
engine, execution approvals and owned cancellation; XT implements the interactive
installed-application launch broker. The service permits only local-loopback
connections. Post-quantum remote transport, independently trusted delivery, speech
and final installed end-to-end acceptance remain open gates. Read
[the full boundary and operating contract](remote-controller.md) and
[the separate verification record](verification/2026-11-13-remote-controller.md).
Earlier package and Torrenter results below retain their original dates and scopes.

Recorded evidence: **212/212 RC core checks**, **210/210 main-application checks
in each edition**, and **24 broker/path checks passed with two symbolic-link
fixtures skipped** because Windows denied creation. Each main suite includes
16 real SQLite migration, deletion and durable-revocation checks. Source carriage,
syntax and edition parity passed. Real HTTP/native-pipe verification passed **54/54**;
the headed RC client passed **119/119**, including uncertain outcomes, late completion
and no command replay. The final r5 package verified **1,466 runtime files
byte-for-byte**, and native XT layout passed **11/11** at 144 DPI. Main-account
browser acceptance passed **129/129 checks** in both editions, with actual
foreground HWND/document verification, account revocation and ORM deletion.
The earlier real RC executable passed **14/14 isolated SCM checks** and its temporary
service was removed; that run does not certify the latest installed package.
Exact evidence paths and scope are in the linked verification record.

## Previous implementation evidence

Latest version: **[1.15.1](releases/v1.15.1.md)**. The 0.3.3 documentation was
updated 11 November 2026; its source evidence is the
[10 November Torrenter recovery record](verification/2026-11-10-torrenter-recovery.md):
64 automated checks, 48 headed-browser checks across both controller editions,
four real local-peer transfers and 432 independently matched existing files.

The implementation includes stalled-slot scheduling, disk-complete verification,
accurate completed/stopped/error reporting, state-aware recovery controls and the
sortable per-account workspace. Windows ZIP setup, optional XT sign-in startup,
Manual services and Control Panel removal are carried forward. Their earlier
package tests below retain the versions actually tested. For package and installed-service acceptance, refer to the version identified in each test record.

The active checkout is `C:\Development\XAIHT\repo\Tlachihuani`. Its product
metadata declares 1.15.1. The [11 November documentation check](verification/2026-11-11-documentation.md)
records the path correction and documentation-only validation separately from
the historical runtime tests below.

Remaining release qualification: fresh package validation, clean installation,
both startup choices, real reboot, ordinary-user XT, lifecycle and file delivery,
Control Panel removal, signing, rollback and long-running transfer checks. The
separate **Panels → Tlachihuani** lifecycle panel remains a design target.

## Release command and optional tray startup — 2026-11-04

`Build-Release.cmd` generates the Windows ZIP
and its SHA-256 from the latest numeric stable local Git tag and the current
checkout. Each run freshly stages all four self-contained components, setup,
the offline guide and the six-file public bundle. The builder neither commits
nor uploads. See [release building](release-building.md).

Setup asks whether XT should appear at Windows sign-in (a common shortcut for
all Windows users), always installs Start/Desktop shortcuts, and leaves both
services stopped/Manual. The normal unelevated wizard launches XT once after
success. Login never starts services; the operator uses Start Services in XT.

Two visible release-command runs completed at 0.2.1, each passing four release
version tests, eleven lifecycle checks, a byte-for-byte comparison of 1,100
runtime files plus maintenance files in three MSI cabinets, and ZIP CRC,
allowlist, extraction, size and hash checks. That tested ZIP was 103,415,658 bytes;
SHA-256: `013f1ce6d3d60c92a331d63ff39684fe263cdbb0bdc340f23295fec9747240af`.
Run evidence: `artifacts/release-builds/20261104-195653-49a20ec3/build.log`.

The actual packaged installer was visually checked with the startup choice
checked and unchecked; Review displayed Yes/No correctly, version 0.2.1,
Start/Desktop shortcuts and stopped/Manual services without observed clipping.
It correctly refused to overwrite the existing workstation installation.

`tests/integration/Test-SetupStartup.ps1` then performed real MSI install/remove
cycles for startup=0 and startup=1 using separately named inert QA services.
Both cycles confirmed stopped/Manual virtual-account services, correct
Start/Desktop shortcuts, login shortcut absence/presence, persisted preference,
Windows uninstall registration, complete shortcut/service removal and retained
identity across reinstall. All four MSI transactions returned 0. Evidence:
`artifacts/verification/startup-e41091ef50b44a18b05d3cbee2302c69/`.
The final whitespace check detected CRLFs in the branding notes, subsequently
normalized; that documentation finding did not invalidate the MSI results.

These tests do not replace production installation, automatic XT launch,
cross-account login and reboot acceptance on a clean Windows machine. The
shipping package remains unsigned. Existing production services/downloads were
not modified by the QA test.

## Offline ZIP and Windows registration — 2026-11-04

The 0.2.1 packaging update creates a self-contained Windows x64 ZIP with both wizards, an offline styled guide, quick-start instructions, a file manifest and SHA-256 checksums. Separate .NET 10 installation is no longer required. See [the packaging notes](releases/v0.2.1.md) and [setup guide](../packaging/setup/README.md).

Visible workstation verification passed all 11 lifecycle checks, ZIP extraction/hash checks and a byte-for-byte comparison of 1,104 published runtime files plus all maintenance files across three MSI cabinets. Both shipping wizards showed 0.2.1 and passed Review/Cancel. A separately named QA package completed real MSI installation, native service start, registered Windows uninstall with services running, reinstall retaining its identity and final wizard removal. Registration checks cover version, publisher, size, install directory, the Windows Installer ProductIcon, app discovery values and Start/login/uninstall shortcuts. Programs and Features was also visually inspected: the QA entry appeared beside Tlamatini with XT and version 0.2.1. Explorer's virtualized item flags were not used to claim visual success.

These SCM acceptance tests use inert QA service binaries with separate identities and paths. They do not certify the production Jobs workload or upgrade the existing 0.1.0 workstation installation. The package is unsigned. Reboot, cross-account and long-running transfer acceptance remain separate gates.

## Windows setup — 2026-11-03

The versioned setup output under `artifacts/setup/<version>/windows-x64/` contains the graphical installer and matching uninstaller. Workstation UI automation has exercised both version labels, Review and Cancel. Visible isolated acceptance installed the QA package, started both SCM services, removed it, reinstalled it with the same protected Jobs identity and removed it again. The test uses inert service binaries and separate product and service IDs. Full production-payload acceptance requires a clean machine or Windows Sandbox. Build, maintenance and test commands are in the [Windows setup guide](../packaging/setup/README.md).

On 3 November the operator also completed installation of the production 0.1.0 package on the workstation after preserving the legacy folders. Launching the tray executable with `--show` opened the panel. **Start Services** changed XT from gray to green, the Jobs health endpoint returned `engine: ready`, and the workspace displayed the signed-in Tlamatini account. This was a manual workstation check. See [v0.2.0](releases/v0.2.0.md) for the release scope.

## Jobs and Torrenter — 2026-10-31

On ANGYSLAP, Jobs was installed and upgraded under its virtual service account. The delegated operator verified the named pipe and restarted Jobs from standard Windows PowerShell, while the original Tlachihuani service stayed stopped. The installed XT panel approved an actual headed Chrome session on port 12064. A private swarm exercised transfer, publication, recovery, isolation and deletion. See [the operating guide and verification scope](torrenter.md).

The installed XT menu was exercised on ANGYSLAP with both services set to Manual. **Start Services** brought up both hosts and the REST endpoint. Tlamatini's enrolled Torrenter agent listed the completed download. The original icon appeared in color when the API was ready and turned gray when the provider was disabled. **Start Services** also recovered that partially running configuration.

After **Stop Services**, both SCM PIDs were zero, the captured service and child processes had exited, port 12064 had no listener, and the same XT process displayed the gray icon. An isolated Jobs host also shut down with its torrent worker deliberately suspended. A local-pipe regression check disconnects a client mid-request and verifies that the primary host keeps serving other clients.

The following entries are the historical October 11 foundation record.

## Lifecycle foundation — 2026-10-11

The following foundation inventory and limitations describe the 11 October
baseline. Later Jobs and installer evidence appears above; do not read this
historical list as the current 1.15.1 feature inventory.

This page distinguishes working code from the broader design. No SCM service, registry startup entry, local Git repository or GitHub repository was created. Tlamatini remains a separate, read-only checkout at `C:\Development\XAIHT\Tlamatini`, https://github.com/XAIHT/Tlamatini.

### Implemented at that baseline

| Component | Current behavior |
|---|---|
| Contracts | Snake-case JSON; four-byte little-endian length; 64 KiB maximum; depth 16; version, operation, request ID, cursor and limit validation |
| Core | Independent health/SCM states; heartbeat every two seconds; boot instance ID; last 256 events; idempotent Start/Stop and ordered Restart with deadlines |
| Windows | Fixed-name own-process SCM adapter; quoted image-path validation; live pipe PID/image/held-process identity; restricted global mutation mutex |
| Service | Microsoft Windows-service lifetime; 16 reusable local-only pipe instances; three-second exchanges; ready event; bounded cancellation; console mode must be explicit |
| Client/Control | Synchronous status/events/start/stop/restart; one JSON envelope; documented exit codes; missing service reported honestly; no implicit install/elevation |
| Tray | Original XT icon; one companion per Windows session; slate/teal status window; nonblocking polling and lifecycle actions; independent Close/Exit; configurable loopback Tlamatini URL |
| Packaging | Framework-dependent publish; explicit first-install, registration removal and per-user logon scripts; scripts require verified foreground development console |

The pipe's DACL grants the selected operator data read/write rights without permission to create another pipe instance. SYSTEM, administrators and the service identity can administer the endpoint. The kernel rejects remote clients. Client SQOS is identification-only. Pipe observations verify the live server process before accepting data; installed mode additionally checks SCM. The separate development endpoint is never reported as an installed/running SCM service.

Protocol clarification from live testing: after reading a complete framed reply, a client sends byte `0x06`. The server waits within the same three-second deadline before disconnecting. Without this acknowledgement, Windows can discard unread reply bytes when an instance is reused. No second request is dispatched on that connection. Semantically invalid requests receive a correlated error; malformed/oversized frames are disconnected. The CLI forwards `next_cursor` and `cursor_expired` for events.

Start/Stop/Restart operate entirely through SCM and do not wait for pipe health. Their 30-second deadline returns failure/timeout rather than guessing success or killing a process. Mutations serialize across processes through a Windows mutex restricted to the configured operator, administrators and SYSTEM. Synchronous results use `request_id`; persistent `operation_id` receipts and automatic retries are not part of this foundation. Do not retry Restart blindly after a controller disconnect.

### Foundation verification

See [the dated verification record](verification/2026-10-11-foundation.md) for exact checks, results, initial defects and limitations. Tests execute visibly, including the temporary real service-host process. That process shuts itself down after 12 seconds and is never registered with SCM. The tray's native status window was inspected on the real desktop; shell notification-area positioning remains Windows-controlled.

NuGet is the sole package source. `Microsoft.Extensions.Hosting.WindowsServices` is pinned to `10.0.12`, SDK to `10.0.401` (latest patch roll-forward), and transitive dependencies are locked. NuGet audit is enabled. No Snyk scan, hook, skill or package is used. Microsoft references: [Worker services on Windows](https://learn.microsoft.com/en-us/dotnet/core/extensions/windows-service), [named-pipe ACLs](https://learn.microsoft.com/en-us/windows/win32/ipc/named-pipe-security-and-access-rights), [package metadata](https://www.nuget.org/packages/Microsoft.Extensions.Hosting.WindowsServices/10.0.12).

### Limitations recorded on 11 October

- Actual installed-service acceptance, cross-account/remote-pipe tests, reboot/sign-out tests and Explorer restart verification. Current token is unelevated; native installation was not performed.
- Force termination, UAC/host consent, elevated helper, durable receipts and restart request deduplication. `force_stop` is explicitly false.
- Signed release installer, update/repair/rollback and automatic file cleanup on uninstall. Scripts are a reviewable first-install foundation, not a certified release installer.
- Persistent service-specific log files and the proposed local-log menu. Installed hosting diagnostics use the Windows Application log (`.NET Runtime` source); the activity ring is ephemeral.
- The proposed tray consent IPC and full Tlamatini panel. Double-click currently opens the native status window; the optional menu link opens an existing Tlamatini URL, without assuming its port or adding a panel route.
- Functional business workload. The service only demonstrates lifecycle, readiness and heartbeat.

These limitations must remain visible in future handoffs; source/console tests do not certify a Windows installation.
