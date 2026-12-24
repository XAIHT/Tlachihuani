# Implementation sequence

This is the original phased implementation plan. Tlachihuani **[1.11.1](releases/v1.11.1.md)** is released. For what ships and which scenarios have been verified, see [implementation status](implementation-status.md) and the [verification plan](verification-plan.md). For development runs on Angela's machine, follow the [visible execution policy](development-execution.md).

| Phase | Deliverable | Exit criterion |
|---|---|---|
| 1. Contracts and solution | Actual .NET solution/projects, reviewed package versions, JSON validation, state/operation model | Contracts serialize/validate with meaningful malformed/version/deadline cases; no external Tlamatini dependency |
| 2. Service foundation | Worker host, visible developer console mode, cancellation, heartbeat, bounded logs, native SCM adapter | Console lifecycle is observed; a real service installation is tested only in an explicitly authorized location/account |
| 3. Control and tray | Shared pipe client, JSON controller, fixed-service SCM controls, original XT icon | Start/status/stop from controller and tray; tray survives service stop and Explorer restart; denied access is clear |
| 4. Force-stop and isolation | Local-consent/elevation helper, operation serialization, request receipts, identity checks | Hung own-service termination succeeds; PID reuse, path substitution, unrelated process, canceled UAC, parallel controls remain safe |
| 5. Packaging | Independent installer/uninstaller, discovery, logon registration, release manifest | Actual installed binaries pass lifecycle/tray tests; clean removal respects retained data and Tlamatini |
| 6. Tlamatini panel — deferred | Menu, themed modal, Django adapter/API, packaging/cache integration | Only after Angela authorizes editing Tlamatini; visible source and installed/frozen integration checks |
| 7. Workload | Specific useful background capability selected by Angela | Separate requirements, cancellation/resource/privilege design and end-to-end acceptance |

Begin with a small genuine vertical slice: service state + health + tray display + Start/Stop. Do not write mock code that reports running before SCM and health observations exist. Keep force-stop unavailable until ownership/consent is implemented.

No GitHub automation or release publishing belongs in these phases unless Angela later requests it. She will create the repository personally. No `dotnet new`, package restore, build, installation or test command is claimed to have run during the design-only preparation.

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
