# HandGI

In [Tlachihuani 1.7.1](../../docs/releases/v1.7.1.md), `Tlachihuani.HandGI.exe` runs in the signed-in Windows session. Its **Gestures** page maps static signs to sound controls and Page Up/Page Down and timed, one- or two-hand sequences to actions on the active window, Windows Start, or Page Up/Page Down. **Ctrl+Alt+H** toggles live hand control. A **Move window** gesture whose finish stage has **Lock** grabs the active window with the claw and moves it with the hand, and **Try it** lists every sign each hand shows. The [user guide](../../docs/handgi.md) covers presets, configuration, Practice and live use.

- [Program.cs](Program.cs) reads the command line (`--service`, `--camera-off`,
  `--show signs|camera|try|expert`); a second launch hands over to the running HandGI
  and leaves. `--preview` starts with the camera off and runs only when
  `TLACHIHUANI_USER_DIR` is set, as the preview package's `Start-HandGI-Preview.cmd`
  does, so preview settings stay separate from installed HandGI. [Tools.cs](Tools.cs) holds the engine tools: `selftest`, `gpus`,
  `cameras`, `formats`, `inspect` and `run`.
- [HandGIService.cs](HandGIService.cs) is the per-user process: its `service.json`
  record, the camera, the runtime update loop and the HandGI settings window. Closing settings keeps the installed process running.
- [ControlPipe.cs](ControlPipe.cs) is the pipe only this user can open. XT sends
  `status`, `arm`, `disarm`, `show signs|camera|try|expert` or `stop`.
- [SettingsForm.cs](SettingsForm.cs), [TeachForm.cs](TeachForm.cs),
  [ConfirmForm.cs](ConfirmForm.cs) and [SignLearning.cs](SignLearning.cs) implement the Gestures,
  Camera and Try it pages, teaching a sign and the questions they ask. They use XT's
  window design (`StudioForm.cs`, linked from `Tlachihuani.Tray`).
- [GestureLibrary.cs](GestureLibrary.cs) validates definitions, manages import/export and saves alternating checksummed library snapshots. [MoveWindowForm.cs](MoveWindowForm.cs) and [GestureGraphCanvas.cs](GestureGraphCanvas.cs) implement the paired-stage editor and its diagram.
- [GestureRuntime.cs](GestureRuntime.cs) matches classified observations against the enabled graphs. [GestureCoordinator.cs](GestureCoordinator.cs) connects recognition to the foreground action, and [WindowGestureActions.cs](WindowGestureActions.cs) sends native desktop input. [GesturePracticeForm.cs](GesturePracticeForm.cs) exercises the gesture against a sample window. [GestureOsd.cs](GestureOsd.cs) shows live feedback without moving focus.
- [GestureGrab.cs](GestureGrab.cs) keeps a **Lock** grab while the locked sign is held, and [WindowGestureGrab.cs](WindowGestureGrab.cs) moves the active window with it: through Windows' own drag when [WindowsDrag.cs](WindowsDrag.cs) can press its title bar, so Windows snaps it as for the mouse, and otherwise itself, restoring a maximized or minimized window first. [CornerGrip.cs](CornerGrip.cs) turns two locked hand frames into the window's edges, and [WindowCornerGrab.cs](WindowCornerGrab.cs) moves and resizes the window with them. [CameraReach.cs](CameraReach.cs) maps the camera's usable edges to the screen's edges and glides the window at an edge. [GrabIndicator.cs](GrabIndicator.cs) draws the bracket and the camera map from shapes only; the camera's picture is never drawn. [HandSignWatch.cs](HandSignWatch.cs) settles what each hand shows for the **Try it** list, and [SignIcons.cs](SignIcons.cs) draws each sign's picture. [HandGIReleaseDefaults.cs](HandGIReleaseDefaults.cs) applies the release's first-use settings and gestures once per user.
- [HotkeyWindow.cs](HotkeyWindow.cs) owns Ctrl+Alt+H; [LogBridge.cs](LogBridge.cs)
  writes HandGI's messages to Tlachihuani.log as component `handgi`;
  [LegacyImport.cs](LegacyImport.cs) copies a standalone HandGI's settings and signs
  from `%LOCALAPPDATA%\HandGI` once, without moving or deleting them.
- [Expert](Expert) holds the expert view (setup, trainer and tester), which turns the
  camera on, and the volume display ([VolumeOsd.cs](Expert/VolumeOsd.cs)), which never
  takes the keyboard.

The engine itself is [Tlachihuani.HandGI.Core](../Tlachihuani.HandGI.Core/README.md).
[Tests](../../tests/README.md) cover matcher timing, window dispatch, camera-off lifecycle and UI layout. The [recorded Close verification](../../docs/verification/2026-12-06-handgi-recorded-close.md) separates full-video replay from real File Explorer dispatch.
