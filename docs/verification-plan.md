# Verification plan

Use this matrix with the **[1.15.1 release](releases/v1.15.1.md)** and the [implementation status](implementation-status.md). Each dated record identifies its build, input and test environment. Some November records list paths to logs, screenshots and videos in a Local evidence section. Those machine-local archives are excluded from Git. The dated Markdown reports contain the recorded results.

The [1 January documentation audit](verification/2027-01-01-documentation-audit.md) compares this checkout with its instructions and distinguishes recorded results from tests still needed.

- [Torrenter erasure checks](verification/2027-01-01-documentation-audit.md#torrenter-erasure-follow-up) cover disposable copies, changed files and partial failures. In a separate installed test, compare each displayed path and byte count with a dedicated test job. Confirm that a same-named file outside the approved list survives and that the workspace reports the final outcome.
- [Controller checks](verification/2026-12-29-controller-door.md) cover the development builds and eight read-only guide and search flows with the installed 1.15.0. Installed changes and permission prompts, a controller-created gesture on a real camera and first-time phone setup through **Online** still need separate checks. Never send `services.*` from an automated test.
- [HandGI palm tracking and repeats](verification/2026-12-29-handgi-palm-continuity.md) covers 1.14.2. Compare tracking gaps, left-down and open-claw readings, and extra completions separately. Use the same capture times and sample offsets in both runs. Include intentional releases, both hands and an empty scene.
- [Torrenter load and shutdown](verification/2026-12-13-torrenter.md) covers 1.5.1, including real loopback transfers and delayed Windows state changes.
- [Several xaiht.org accounts at once](verification/2026-12-28-several-accounts.md) covers two people online together with a local website and a simulated Remote-Controller. Two real accounts with an installed XT and a phone remain open.
- [Old connections and accounts](verification/2026-12-28-rc-old-data.md) covers the hourly cleanup with a simulated clock, the accounts window and the website guide with a simulated PC. An installed upgrade remains open.
- [Palm directions and picture noise](verification/2026-12-27-handgi-palm-directions.md) lists the original fit, capture order and annotated video intervals. The [palm retraining comparison](verification/2026-12-27-handgi-palm-retraining.md) records CPU and DirectML stills, all eight available DirectML recordings, public controls and filter checks. Training examples overlap the replay set.
- [HandGI side hands and picture noise](verification/2026-12-27-handgi-side-hands.md) covers calibration on stills and selected video frames, CPU and GPU replays, heavy noise, competing gestures and simulated key holds.
- [HandGI tilted signs and Tab actions](verification/2026-12-22-handgi-tilt-tab.md) covers still-image replay, modifier release on a simulated keyboard, editor layout and saved gestures.
- [HandGI claw grab](verification/2026-12-11-handgi-claw-grab.md) covers the 1.5.0 claw signs, Lock, grab tracking, the Try it list and release-settings loading, all with the camera off.
- [HandGI stage locking](verification/2026-12-06-handgi-stage-locking.md) covers sequence timing, hand conditions and confidence. [Recorded Close](verification/2026-12-06-handgi-recorded-close.md) covers 100 camera-off runs of each of five filmed performances and separate disposable Explorer window checks.
- [Installer folder release](verification/2026-12-06-installer-folder-release.md) covers verified process shutdown and removal/reinstall cycles with an isolated MSI product.
- [Torrenter recovery](verification/2026-11-10-torrenter-recovery.md), [workspace sign-in](verification/2026-11-17-workspace-signin.md) and the [primary service foundation](verification/2026-10-11-foundation.md) identify their respective coverage.
- The [Remote-Controller checklist](remote-control-predeployment-checklist.md) tracks the local and hosted-lab campaigns. For the public XT link, see [the initial diagnostic checks](verification/2026-11-19-xaiht-link.md) and [the subsequent production rollout and physical-phone checks](verification/2026-11-23-hosted-prompts.md).

The table lists acceptance scenarios and expected evidence. A row is not a recorded pass. Use the dated reports above for observed results.

Run every command/test from a verified visible foreground console; use browser automation with explicit `headless: false` / `headless=False`. Keep the console open after completion, monitor long runs every 5–15 seconds and retain exit code plus observed application result. A background Windows service is verified from that visible console and the actual tray/UI; it does not need a product console.

| ID | Case | Required evidence |
|---|---|---|
| S01 | Real SCM registration/start/stop | Correct service type/account/path; pending→running/stopped states; process handle and health |
| S02 | Duplicate Start/Stop from two controllers | Serialized/idempotent outcome, no duplicate service |
| S03 | Primary controller CLI Stop blocked by a hung workload | Deadline and an accurate timeout result |
| S04 | Force kill of that hung service | XT verifies the registered service and exact process identity, observes it stop and guards against an immediate recovery restart |
| S05 | PID reused, binary substituted, instance changed | Refusal; unrelated process remains alive |
| S06 | Tlamatini/browser/tray exits | Service remains independent; no reaper/updater ownership |
| S07 | Service crash, logoff, reboot, sleep/resume | State/freshness correct; manual services stay stopped after reboot |
| S08 | Stop Services during a fast transfer | Jobs has time to checkpoint during `stop_pending`. XT confirms the final Windows state before reporting success and surfaces a timeout if confirmation never arrives. |
| S09 | Transfer counts delayed during a burst of alerts | XT still shows the available workspace controls. Counts return after recovery. Verify disk-pause and resume acknowledgements even when repeated diagnostic messages are sampled. |
| P01 | Pipe denied/network client, malformed/oversized/truncated frame | Bounded refusal without crash, hang or secret leak |
| P02 | Spoofed pipe server or wrong protocol major | Refusal and actionable incompatible/unavailable state |
| P03 | Empty JSON, process exit 0, stale replies | No false success; correct timeout/staleness handling |
| T01 | Actual XT tray icon at 100/150/200% DPI | Visible icon or Windows overflow; legible tooltip and keyboard menu |
| T02 | Explorer restarts; tray launched twice | Icon re-registers; one instance per session |
| T03 | Multiple Windows sessions | Session-specific tray status/consent; shared service state |
| T04 | Exit Tray: Cancel, Hide, End everything, exit during startup and a failed stop | Cancel changes nothing; Hide retains relay/broker and restores through either shortcut; End cancels and joins startup before stopping every component; failure leaves XT visible with its report |
| T05 | Start Services with each component failing or blocked | Every independent component is attempted; all failures are named; legacy opt-in flags never skip RC or HandGI; opening Flow Pills runs no flow |
| H01 | HandGI started twice in one session, and in two sessions | One HandGI per session; a second start that names a window opens it in the running HandGI; each session has its own pipe |
| H02 | HandGI pipe opened by another user or a network client; spoofed pipe server; stale `service.json` | Refusal without crash or hang; no request reaches, and no reply is accepted from, another process |
| H03 | Start Services with old inclusion flags off and on, then check Stop Services and individual Runtime Stop | HandGI is attempted in either case. Check camera startup separately from the saved hand-control setting. Both stops use the verified process. Check cancellation before a newly launched helper publishes its record. |
| H04 | No NVIDIA card: an Intel or AMD chip, a chip that cannot run the models or reads them wrongly, and no chip at all | The camera starts at once on the processor (at most four threads, one left for the window); a chip that proves itself takes over with no hand in view; any other chip leaves the processor working |
| H05 | Camera on: hand control paused, on, and every HandGI window closed | Pictures stay on this computer, never saved or sent; pausing suppresses sound and desktop actions; closing settings leaves the camera as it was |
| H06 | HandGI windows at 100/150/200% DPI | No cut or covered text, reachable buttons; gesture feedback stays visible without taking keyboard focus |
| H07 | Install or repair while an installed HandGI runs | Setup stops with its Stop Services message; the installation is unchanged |
| H08 | Load the recorded Close preset explicitly and replay it against labeled recordings and incomplete or unrelated signs | One recognized Close in each marked interval, zero extra completions, and results recorded for each input |
| H09 | Close the active disposable Explorer window with settings and Practice closed | Active visible window receives Alt+F4, the HUD reports the gesture, verified pre-existing Explorer windows survive |
| H10 | Start a locked Move on each scaled display with an older application | Upper-left follows the first contact on the chosen display. Check all corners, including pixel rounding. Release before changing screens. |
| H11 | Lock two opposite frames on a maximized resizable target | Restore and place at the lock contacts, shrink to the allowed minimum and expand to the full monitor repeatedly in one hold. Preserve fixed dialog size. |
| H12 | Edit a static sign and different hands on two gesture stages | Test default inheritance, validation, per-hand isolation, cancel, reset, undo and persistence. Confirm physical limits require both display dimensions or the physical pixel density. |
| H13 | Replay the four-cycle clip and noise variants | Require one lock, four measured minima and maxima and a release. Separate [native and simulated measurements](verification/2026-12-22-handgi-absolute-lock.md). |
| H14 | Replay upright and tilted palms and backs, on both sides, including rotation through the angle gap | A tilt cannot start or sustain Open hand. Identify the hand and facing correctly. Record mirrored coverage separately from independent left-hand samples. |
| H15 | Assign Alt+Tab and Ctrl+Tab, toggle each hand’s lock, save and reopen | A key lock requires a finish stage, the matching action and one eligible hand. Reject Indifferent, Not present, duplicate key owners and combined key and window locks. Confirm old libraries load with no key holds. |
| H16 | Simulate a single shortcut, a paired hold and several opposite-hand gestures sharing one hold | Count a single Tab per deliberate entry, one modifier press and one final release. Check pauses, tracking loss, stale frames, stalled input, partial delivery and foreground changes. Practice sends no keys. |
| H17 | Operator checks an installed build with three disposable windows and three tabs in a compatible application | Keep Alt held through multiple advances, then release to select the highlighted window. Repeat with Ctrl for tabs. After each release verify normal typing. Record real Windows behavior separately from simulated delivery. |
| H18 | Replay side hands, reflections, palm turns and other signs on CPU and GPU | Require the correct hand on all four readings of each of the 17 originals. Count delayed recognition of reflections separately. Under added noise, report missed signs and wrong signs separately. Reject false side signs on tilted controls and unrelated gestures. |
| H19 | Turn either upright palm edge-on and back, then repeat across the picture | Check the hand name in **Try it → Last signs** and in Practice. Confirm that turning back to the palm releases a side-hand lock. Test window, Alt and Ctrl holds separately. Record live results separately from calibration. |
| H20 | Replay the four [palm directions](handgi.md#palm-up-and-palm-down) on CPU and DirectML | Use 42 poses and an empty control, clean and noisy, original and reflected. Read each four times after a reset. Count poses recognized at least once and on all four readings. Compare correct, missing and wrong readings per direction against the [device baselines](verification/2026-12-27-handgi-palm-retraining.md). Report left palm down separately. Check the earlier side, tilt and public controls for false palm signs. |
| H21 | Replay two palm recordings and six older recordings on DirectML | Score the [1,188 labeled frames](verification/2026-12-27-handgi-palm-directions.md#pictures-and-recordings) by hand and direction. Separate misses, tilts and wrong palms. Check the 144 empty frames and exclude transitions. Independently compare both hand labels, including no sign, with the first fit on all 4,057 older frames. Record any changes and the number of model runs per frame. |
| H22 | Turn each palm up and down in place, then move it across the live picture | With actions paused, verify the physical hand and direction in **Try it → Last signs** with both preview mirror settings. In Practice, check both hands together, a move lock and each modifier hold. Confirm a clear turn releases the previous pose. Record live recognition and actual shortcut delivery separately from replay and simulation. |
| H23 | Check adaptive filtering with the camera off | Use [filter fixtures](verification/2026-12-27-handgi-palm-retraining.md#filter-checks) for BGRA, RGBA, grayscale, NV12 and YUY2. Compare vector and scalar output. Verify clean bypass and unchanged input, padding, alpha and shared chroma. On persistent noise and misses, check two median attempts, one unfiltered attempt and one median plus row smoothing. Check that sharp edges survive. |
| W01 | Proposed lifecycle menu and modal while chat answers | Panels stays available; chat unaffected; correct shared theme |
| W02 | Escape/X/outside click/Tab/zoom/reduced motion | Shared dismissal policy, focus trap/return, readable content and reachable footer |
| W03 | Unauthorized account, CSRF, GET mutation, account switch | Backend refuses mutation/leak; stale account response discarded |
| W04 | Two tabs, modal close/reopen, remote host browser | Coalesced polling, operation reconciliation, host scope explicit |
| W05 | Service absent, stopped, unresponsive, wrong version | Accurate separate SCM/health/UI states, no blocked chat startup |
| I01 | Real compiled clean install and uninstall | Owned registrations/startup/data behavior, actual compiled-client checks |
| I02 | Remove and reinstall, abort or fail an MSI operation | Verified resident process shutdown, rollback of transaction-owned changes, preserved downloads and account state |
| I03 | Tlamatini source versus frozen installed integration | Separate verdicts, correct controller discovery and asset carriage |

Every result records artifact/version/hash, Windows/session, action, expected and observed state, timestamp, status (PASS/FAIL/BLOCKED/NOT_RUN), evidence path, and cleanup. Do not claim installation success from a helper-only or mocked test. Do not test force kill on the user's unrelated processes. Automated HandGI checks run in their own test folder (`TLACHIHUANI_USER_DIR`) with the camera off. The person at the computer runs the live camera cases H05, H17, H19 and H22. Tests never turn their camera on. Installation/destructive lifecycle verification uses an explicitly authorized test target.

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
