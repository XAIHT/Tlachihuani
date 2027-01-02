# Verification

Latest version: **[1.15.1](../docs/releases/v1.15.1.md)**, released 1 January 2027; 1.0.0 was the first official release. The documentation incorporates
the [10 November source recovery results](../docs/verification/2026-11-10-torrenter-recovery.md):
64 automated checks and 48 visible browser checks. Those dated results are not
certification of a newly built installer.

`Tlachihuani.Checks` is an executable suite that references the Tray and Jobs projects. The visible `scripts/Build.ps1 -Mode Check` invokes it with a console-mode service host. It covers invalid frames, protocol bounds, event retention, lifecycle ordering and timeouts, repeated requests, startup races, native local IPC, server-image rejection, 32 concurrent status calls, heartbeat, correlated version refusal and graceful console shutdown.

Run the [controller catalog check](../docs/verification/2026-12-29-controller-door.md) for 1.15.1 separately from the repository root after a Release build. Use a separate `TLACHIHUANI_USER_DIR` under repository artifacts and keep the camera off.

```powershell
.\tests\Tlachihuani.Checks\bin\Release\net10.0-windows\Tlachihuani.Checks.exe --controller-catalog .\src\Tlachihuani.HandGI\bin\Release\net10.0-windows10.0.19041.0\Tlachihuani.HandGI.exe
```

The check compares [abilities.json](../src/Tlachihuani.Windows/abilities.json) with HandGI's signs, actions, settings, pages and limits, native requests, protections and English and Spanish guides. Keep `services.*` calls out of automated tests because they reach the installed Windows services.

For Torrenter, run `Tlachihuani.Checks.exe --jobs-busy-checks` to check that a delayed count leaves an in-flight write intact. Use `--services-panel-checks` for XT's busy, unavailable and recovered states and the full paths in erasure approvals. The full suite also checks the extra Jobs shutdown interval and delayed confirmation from Windows.

Run [test_erasure.py](integration/test_erasure.py) on Windows with the [private Jobs runtime](../scripts/Prepare-JobsRuntime.ps1). The tests use real torrent metadata, SQLite and disposable files under `artifacts/verification`. They cover the fallback folder, work and delivery copies, denied and expired requests, restarts, directory junctions, links, file replacements, concurrent changes and late failures. They do not use the signed-in user's Downloads folder.

`Tlachihuani.HandGI.Checks` exercises the gesture editor, tracker, timed matcher, resident host, on-screen feedback and native window actions. The [camera-off replay record](../docs/verification/2026-12-06-handgi-recorded-close.md) covers 500 full-pixel replays of five performances, 735 timing variations and five separate Explorer closures driven by replayed observations. The [desktop guide](desktop/README.md#gesture-sequences-claw-grab-and-close) identifies the test entry points.

The [1.14.2 HandGI comparison](../docs/verification/2026-12-29-handgi-palm-continuity.md) covers palm direction, open claws, tracking gaps and repeated completions. The [flat-hand checks](Tlachihuani.HandGI.Checks/FlatHandEvidenceChecks.cs) test recognition. The [runtime checks](Tlachihuani.HandGI.Checks/GestureRuntimeChecks.cs) test gesture holds and releases. Use the [camera-off instructions](../docs/handgi.md) with isolated settings.

The [1.14.1 account checks](../docs/verification/2026-12-28-several-accounts.md) run with `Tlachihuani.Checks --xaiht-links-checks` and an isolated `TLACHIHUANI_USER_DIR`. [xaiht_two_accounts.py](integration/xaiht_two_accounts.py) shows two people connected at the same time in headed browsers and XT's real window.

The [1.14.0 cleanup checks](../docs/verification/2026-12-28-rc-old-data.md) are cases 318–328 of `Tlachihuani.RC.Checks`. They use isolated state and a simulated clock. `Tlachihuani.Checks --xaiht-accounts-dialog OUTPUT` opens the real accounts window with fixture accounts and checks the order, the confirmation and **Erase old accounts…**.

Use the [1.13.0 palm checks](../docs/verification/2026-12-27-handgi-palm-directions.md) and [retraining procedure](../docs/verification/2026-12-27-handgi-palm-retraining.md#replaying-the-checks) with the camera off. Compare each hand and direction separately on clean and noisy images. Check both labels frame by frame on the older clips. Record missing hands, wrong signs and false triggers separately. See [H20–H23](../docs/verification-plan.md) for replay, filtering and attended checks.

The [1.12.0 side-hand checks](../docs/verification/2026-12-27-handgi-side-hands.md) cover both hands, image noise and simulated modifier holds. CPU and GPU each matched all 17 calibration photos on four readings per photo. Separate checks used tilted hands and 960 frames from public photographs and empty pictures to catch false triggers. The [desktop guide](desktop/README.md#gesture-sequences-claw-grab-and-close) lists the replay modes.

The [1.11.1 checks](../docs/verification/2026-12-24-handgi-camera-change.md) close a camera object from a window thread with the camera off, twelve times with the fix and twelve times with the installed 1.11.0 engine as a control.

The [1.11.0 checks](../docs/verification/2026-12-23-handgi-hold-noise.md) cover a window hold through unclear pictures, a hand that returns under a new tracking identity, a recorded resize session replayed through the real tracker in thirteen noise variants, and a control run with each rule switched off. Keep the camera off.

The [1.10.0 checks](../docs/verification/2026-12-22-handgi-tilt-tab.md) exercise upright and tilted poses, simulated Alt and Ctrl holds with repeated Tab, and the sign editor at two display scales. The [desktop guide](desktop/README.md#gesture-sequences-claw-grab-and-close) explains how to replay local image sets with the camera off.

The [1.9.0 tests](../docs/verification/2026-12-22-handgi-absolute-lock.md) cover full-display placement, grip stability, per-sign settings, static and taught signs and the two-hand resize range. Use [HandGIResizeVideo.ps1](desktop/HandGIResizeVideo.ps1) with a local four-cycle video to check a real disposable window. Keep the camera off.

`Tlachihuani.HandGI.Checks` also includes the [1.5.0 claw-grab checks](../docs/verification/2026-12-11-handgi-claw-grab.md) and the release-settings checks. `scripts/Build.ps1 -Mode Check` builds this suite without running it. The release build invokes its `--release-settings-package` mode through [check_setup_payload.py](integration/check_setup_payload.py).

After a Release build, [ServicesAndHandGI.ps1](desktop/ServicesAndHandGI.ps1) runs the core checks, HandGI command cancellation, HandGI and Flow Pills lifecycle checks, and the Services panel and HandGI window layouts at desktop and 96 DPI. It uses simulated Windows services, a real child process for user-session records and separate test folders for the actual HandGI and Flow Pills processes. The camera stays off.

The unit, desktop and integration directories contain the table, real-peer,
metadata queue, delivery, release packaging and setup tests. Start with the
[integration guide](integration/README.md) and [headed workspace guide](desktop/torrenter-table.md).
The [foundation results](../docs/verification/2026-10-11-foundation.md) remain
historical evidence. SCM registration, cross-account security and shell tray
behavior require separate installed acceptance.

`tests/setup/Run-SetupUnitTests.ps1` checks the setup wizards' result texts and their reading
of Windows Installer's progress, once as the Installer and once as the Uninstaller; 629 checks
passed in the initial 6 December run. The subsequent folder-release run passed 658 checks per wizard. The [isolated MSI verification](../docs/verification/2026-12-06-installer-folder-release.md) records two fresh install/removal cycles and their coverage. The visible transaction checks, `tests/desktop/SetupTransactions.ps1`,
run only on the isolated QA package; see the [setup guide](../packaging/setup/README.md#reproduce-a-build).

`scripts/Test-ServiceReadiness.ps1` builds a separate optimized configuration in
a verified visible console and runs `--service-readiness <evidence directory>`.
It covers the real Jobs handler under a held lifecycle lock, independent pipe
and HTTP deadlines, transient recovery, persistent failures, cancellation,
bounded response/history storage, required/optional service gates and complete
redacted reports. A native foreground window verifies selection, Copy report
and the persistent saved report. It then runs the existing lifecycle/IPC checks.
Fixtures live under repository artifacts, and installed services are not started,
stopped or changed. The test reference to Jobs reuses its existing pinned
dependencies; no new product dependency was introduced.

`Tlachihuani.RC.Checks` (run by `scripts/Build.ps1 -Mode Check`) and
`Tlachihuani.RC.ContainerChecks` cover the Remote-Controller; the `rc_*` scripts in
[integration](integration/README.md#remote-controller-checks) cover its browser,
installed and hosted flows. The XT REST workspace **Open** sign-in has its own headed
check, [workspace_signin.py](desktop/README.md#open-workspace-sign-in), and the xaiht.org
link has [xaiht_link.py](desktop/README.md#xaihtorg-link-and-tlachihuanilog).

The executable website prompt channel adds RC core checks for exact account and
website identity, explicit approval/revocation, durable request reconciliation,
browser-authentication separation and multilingual byte limits. The default XT
checks exercise the actual command processor with controlled HTTP/native inputs:
lost acknowledgements, stable sequence numbers, progress/permission preservation,
terminal receipts, stale leases, error envelopes and bounded responses.

Run `Tlachihuani.Checks.exe --xaiht-accounts-dialog <evidence directory>` in the
verified visible development console for the real account-selection dialog at
normal/minimum size. The dialog uses isolated inputs; its screenshots do not prove
a production phone conversation. `--xaiht-relay` is a separate local integration
driver using the actual XT command processor and verified `XAIHT.RC.Dev.<nonce>`
pipe. Its required pairs are `--server`, `--key-file`, `--pipe`, `--pid`, `--image`,
`--bindings-file` (JSON array of one or two explicit QA binding IDs) and `--output`.
Only a loopback website and development RC pipe are accepted. All fixture files
must remain outside Windows user profiles. It writes `ready.json` and stops on
the output directory's `stop` sentinel; it never approves execution/tool requests.

The [23 November hosted-prompt record](../docs/verification/2026-11-23-hosted-prompts.md)
covers native and website checks, visible English and Spanish browser tests,
seven successful persistence checks on isolated MySQL 8.4.13 and a physical
phone trial in English. For another source run, follow the
[hosted harness instructions](integration/README.md#website-prompts-through-xt-to-both-tlamatinis).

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
[current integration guide](../docs/xaiht-link.md) and [dated evidence](../docs/verification/2026-11-23-hosted-prompts.md) before making
installation or release-acceptance claims.
