# HandGI

In [Tlachihuani 1.9.0](../../docs/releases/v1.9.0.md), `Tlachihuani.HandGI.exe` runs in the signed-in Windows session. Its **Gestures** page maps static signs to sound controls and Page Up/Page Down and timed, one- or two-hand sequences to actions on the active window, Windows Start, or Page Up/Page Down. **Ctrl+Alt+H** toggles live hand control. Every locked **Move window** gesture places the active window's upper-left corner at the mapped hand position on the first locked frame. **Resize window** places two opposite corners at once. **Try it** lists every sign each hand shows. The [user guide](../../docs/handgi.md) covers presets, configuration, Practice and live use.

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
- [StaticSignSettingsForm.cs](StaticSignSettingsForm.cs) edits the recognition and action settings of one ready-made or taught sign. [GestureProfile.cs](../Tlachihuani.HandGI.Core/Gestures/GestureProfile.cs) and [GestureDecider.cs](../Tlachihuani.HandGI.Core/Gestures/GestureDecider.cs) supply the profile defaults and apply overrides. Static overrides are independent of the gesture library.
- [GestureLibrary.cs](GestureLibrary.cs) validates definitions, manages import/export and saves alternating checksummed library snapshots. [MoveWindowForm.cs](MoveWindowForm.cs) and [GestureGraphCanvas.cs](GestureGraphCanvas.cs) implement the paired-stage editor and its diagram.
- [MotionSettingsForm.cs](MotionSettingsForm.cs) and [MotionResponsePlot.cs](MotionResponsePlot.cs) let users tune and simulate one hand's sign in one stage. [GestureMotionSettings.cs](GestureMotionSettings.cs) defines units, bounds and defaults. Every named sign has recognition and signal controls. A locked Move or Resize finish also exposes tracking and motion controls. [Tune one sign](../../docs/handgi.md#tune-one-sign) covers inheritance, noise, calibration and limits.
- [GestureRuntime.cs](GestureRuntime.cs) matches classified observations against the enabled graphs. [GestureCoordinator.cs](GestureCoordinator.cs) retains the frame that completed the lock while checking that the latest frame still permits the foreground action, and [WindowGestureActions.cs](WindowGestureActions.cs) sends native desktop input. [GesturePracticeForm.cs](GesturePracticeForm.cs) exercises the gesture against a sample window. [GestureOsd.cs](GestureOsd.cs) shows live feedback without moving focus.
- [GestureGrab.cs](GestureGrab.cs) follows the midpoint of the claw tips, the index knuckle for a hand frame, or the tracked hand center for other signs. Two Move locks use the midpoint of the two contacts. [CameraReach.cs](CameraReach.cs) maps the usable camera width and height independently to the full monitor on every frame. The range follows changes in apparent hand size. Capture timing, speed and acceleration determine the smoothing on each axis after lock.
- [FrameScale.cs](FrameScale.cs) measures each hand's inward reach and maps the usable separation to the full resize range, axis by axis. [GripPhysics.cs](GripPhysics.cs) applies the selected output settings, including optional limits in calibrated display units. The requested minimum defaults to 10 × 10 physical pixels. Windows and the target application can impose larger minimums.
- [WindowGestureGrab.cs](WindowGestureGrab.cs) positions the visible upper-left corner anywhere from the first to the last physical pixel, even if the rest of the window extends past the screen. [CornerGrip.cs](CornerGrip.cs) maps either diagonal of locked frames to opposite corners. [WindowCornerGrab.cs](WindowCornerGrab.cs) fits that rectangle to the display and the application's size limits. Fixed-size dialogs follow the midpoint. Both paths preserve the initial positions through asynchronous restore, leave the pointer alone and bypass Windows Snap.
- [GrabIndicator.cs](GrabIndicator.cs) draws the bracket and camera map using shapes only. [HandSignWatch.cs](HandSignWatch.cs) settles what each hand shows for the **Try it** list, and [SignIcons.cs](SignIcons.cs) draws each sign's picture. [HandGIReleaseDefaults.cs](HandGIReleaseDefaults.cs) applies the release's first-use settings and gestures once per user.
- [HotkeyWindow.cs](HotkeyWindow.cs) owns Ctrl+Alt+H; [LogBridge.cs](LogBridge.cs)
  writes HandGI's messages to Tlachihuani.log as component `handgi`;
  [LegacyImport.cs](LegacyImport.cs) copies a standalone HandGI's settings and signs
  from `%LOCALAPPDATA%\HandGI` once, without moving or deleting them.
- [Expert](Expert) holds the expert view (setup, trainer and tester), which turns the
  camera on, and the volume display ([VolumeOsd.cs](Expert/VolumeOsd.cs)), which never
  takes the keyboard.

The engine itself is [Tlachihuani.HandGI.Core](../Tlachihuani.HandGI.Core/README.md).
[Tests](../../tests/README.md) cover matcher timing, window dispatch, camera-off lifecycle and UI layout. The [recorded Close verification](../../docs/verification/2026-12-06-handgi-recorded-close.md) separates full-video replay from real File Explorer dispatch.
