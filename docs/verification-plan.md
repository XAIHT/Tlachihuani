# Verification plan

Latest version: **[1.2.1](releases/v1.2.1.md)**. Consult
[implementation status](implementation-status.md) and the
[10 November source results](verification/2026-11-10-torrenter-recovery.md) before
marking any gate complete. Historical source checks and MSI fixtures do not
certify a newly built 1.2.1 installation. HandGI's checks are in the
[27 November record](verification/2026-11-27-handgi.md). Remote-Controller gates are in the
[predeployment checklist](remote-control-predeployment-checklist.md); the XT
workspace sign-in source evidence is the [17 November record](verification/2026-11-17-workspace-signin.md);
the xaiht.org link source evidence is the [19 November record](verification/2026-11-19-xaiht-link.md),
and its production test against xaiht.org remains open.

Actual foundation results are in [the 2026-10-11 record](verification/2026-10-11-foundation.md). The cases below remain acceptance requirements, not claims of completion.

This is a future acceptance matrix. Every runtime case is **NOT_RUN** in the design scaffold. Documentation integrity and the source inventory are separate checks, recorded in [source-review.md](source-review.md).

Run every command/test from a verified visible foreground console; use browser automation with explicit `headless: false` / `headless=False`. Keep the console open after completion, monitor long runs every 5–15 seconds and retain exit code plus observed application result. A background Windows service is verified from that visible console and the actual tray/UI; it does not need a product console.

| ID | Case | Required evidence |
|---|---|---|
| S01 | Real SCM registration/start/stop | Correct service type/account/path; pending→running/stopped states; process handle and health |
| S02 | Duplicate Start/Stop from two controllers | Serialized/idempotent outcome, no duplicate service |
| S03 | Stop blocked by a hung workload | Deadline, honest timeout, no silent force escalation |
| S04 | Force kill of that hung service | Local consent, verified identity, exact process exit, SCM stopped, no automatic restart |
| S05 | PID reused, binary substituted, instance changed | Refusal; unrelated process remains alive |
| S06 | Tlamatini/browser/tray exits | Service remains independent; no reaper/updater ownership |
| S07 | Service crash, logoff, reboot, sleep/resume | State/freshness correct; documented delayed automatic boot start |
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
| H03 | Start Services with old inclusion flags off and on; Stop Services; Runtime Stop | HandGI is attempted in both cases; camera/pause choices remain; both stops end only the verified process; cancellation also ends a newly launched helper before it publishes its record |
| H04 | No supported NVIDIA GPU; CPU compatibility mode | The GTX 1060 message, camera not started; CPU mode uses at most four threads and leaves a core for the window |
| H05 | Camera on: hand control paused, on, and every HandGI window closed | Pictures stay on this computer, never saved or sent; paused hand control changes no volume; closing a window leaves the camera as it was |
| H06 | HandGI windows at 100/150/200% DPI | No cut or covered text, reachable buttons; the volume display never takes the keyboard |
| H07 | Install or repair while an installed HandGI runs | Setup stops with its Stop Services message; the installation is unchanged |
| W01 | Future menu and modal while chat answers | Panels stays available; chat unaffected; correct shared theme |
| W02 | Escape/X/outside click/Tab/zoom/reduced motion | Shared dismissal policy, focus trap/return, readable content and reachable footer |
| W03 | Unauthorized account, CSRF, GET mutation, account switch | Backend refuses mutation/leak; stale account response discarded |
| W04 | Two tabs, modal close/reopen, remote host browser | Coalesced polling, operation reconciliation, host scope explicit |
| W05 | Service absent, stopped, unresponsive, wrong version | Accurate separate SCM/health/UI states, no blocked chat startup |
| I01 | Real compiled clean install and uninstall | Owned registrations/startup/data behavior, actual compiled-client checks |
| I02 | Upgrade while running/stopped and failed upgrade | Correct desired state, rollback evidence, retained configuration |
| I03 | Tlamatini source versus frozen installed integration | Separate verdicts, correct controller discovery and asset carriage |

Every result records artifact/version/hash, Windows/session, action, expected and observed state, timestamp, status (PASS/FAIL/BLOCKED/NOT_RUN), evidence path, and cleanup. Do not claim installation success from a helper-only or mocked test. Do not test force kill on the user's unrelated processes. Automated HandGI checks run in their own test folder (`TLACHIHUANI_USER_DIR`) with the camera off; a case that needs the camera (H05) is run by the person at that computer, and a test never turns their camera on. Installation/destructive lifecycle verification uses an explicitly authorized test target.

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
