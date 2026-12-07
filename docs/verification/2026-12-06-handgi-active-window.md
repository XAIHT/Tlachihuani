# HandGI active-window correction · 6 December 2026

Ángela clarified that every window gesture must act on the active window at runtime.
No window should have to be selected or remembered in advance.

## Observed failure

The installed HandGI log records a Close request at 01:41:40 local time, followed by
repeated recognized Close gestures rejected with “Choose a target window, or focus
another app, then start the gesture again” between 01:41:43 and 01:42:43. Its status
reported hand control on and one enabled gesture. The saved Close gesture was
enabled. The original log did not identify the first request's target, so it does
not prove which application received it or closed.

This evidence establishes target-resolution failures after recognition. It is
separate from the earlier Practice attempt, where READY confirmed recognition but
only the sample window responded.

## Correction

- Close, Minimize, Maximize, Restore and Move resolve the foreground window when
  the gesture completes. The pinned target, target picker and first-stage capture
  requirement are removed.
- Window identity and foreground are checked immediately before dispatch. Move
  holds that window until release and stops if focus or required tracking changes.
- Close sends the application's normal close request; it does not kill a process
  or bypass the application's save/cancel behavior.
- Practice explicitly labels its success as simulation and gives the steps for
  returning to control of the active application.
- Action logs include the resolved window title, process ID and window handle.
- The earlier absent-hands correction is included: passive preparation does not
  consume the gesture's time window; every completion path requires an actual sign.

## Verification

The visible console batch is in `artifacts/handgi-active-window`. It uses isolated
settings and keeps the test camera off. Native tests are confined to explicitly
allowlisted windows owned by the checks process; they cannot target another app or
inject the Windows Start key. Synthetic recognition and owned-window tests do not establish
live-camera recognition or successful closing of Ángela's ChatGPT window.

Passed from the current source with locked restore and a zero-warning build:

- 24 optional-hand cases, including absent preparation, the screenshot's Close
  sequence, confidence, tracking loss, timing and persistence.
- 23 graph, 10 library and 17 temporal-runtime regressions; coordinator, engine and
  camera lifecycle checks also passed.
- Native action checks: completion targets B after focus changes from A; B can
  cancel its ordinary close request; accepting Close actually removes B; the next
  Close resolves and closes newly active A. Movement releases on focus changes.
- 43 Practice/library UI checks at each of 96 and 144 DPI, with no target selector,
  explicit simulation feedback and readable minimum-size instructions.
- 140 editor/UI/document checks at each DPI, including the formerly rejected
  absent-start Close diagram, enabled Accept, maximize, restore and 100-stage fit.
- 11 real HandGI preview-process lifecycle checks: camera off, hand control paused,
  verified process identity, normal window close and clean process exit.

The first Practice run exposed a stale generic wrong-condition banner; it was
made explicitly corrective and rechecked. The first editor run exposed an
incorrect test assumption that an Off draft's timing warning must prevent saving;
the check now verifies the warning while preserving draft saving. Failed artifacts
are retained alongside the successful `final-visual` results. A post-test artifact
hash command was unavailable in Windows PowerShell; hashing uses .NET SHA-256.

## Delivery

The two-DLL installed patch stopped before modifying any installed file because
`C:\Program Files\XAIHT\Tlachihuani\HandGI` no longer existed. No installation or
gesture settings were changed by that attempt.

A complete 1.2.0 installer was then built in
`artifacts/handgi-active-window/corrected-installer-20261206-080353-4c0a63a3`.
The staged payload retains the prior startup/tray-exit repair: only the two HandGI
DLLs differ from that verified base, with the other 1,821 runtime files unchanged.
The actual packaged HandGI process passed 12 lifecycle checks with the camera off.

Final MSI payload and ZIP integrity checks passed in the verified visible console
at 02:11 local time. All four MSI cabinets, 1,787 installed runtime files,
maintenance files and registration properties passed byte-for-byte verification.
ZIP CRC, exact contents, extraction, version, size and SHA-256 checks also passed.
The complete 1,823-file staging inventory was rechecked against its recorded hashes.
The original build's foreground timeout is retained separately; the successful
result is `active-window-package-receipt.json` and `final-integrity.log` in that run.

The installer is `setup/1.2.0/windows-x64/Installer.exe` within the run folder.
The ZIP is `setup/1.2.0/Tlachihuani-1.2.0-windows-x64.zip` (213,750,500 bytes), SHA-256
`5248AB0B1ABF4B98456B106D3F7B99FCC7B9DED55351D2E9007C534B6F3872A7`.
The package has not been installed, promoted to `dist` or published, and no version
bump, commit or tag was made. These checks do not establish live-camera recognition
or a successful Close gesture against ChatGPT.
