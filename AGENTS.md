# Tlachihuani instructions for coding agents

Read [CLAUDE.md](CLAUDE.md) and [NEXT_SESSION.md](NEXT_SESSION.md) before implementation.

The latest release is **[Tlachihuani 1.15.1](docs/releases/v1.15.1.md)**, released 1 January 2027. [1.0.0](docs/releases/v1.0.0.md) was the first official release. Use the [HandGI guide](docs/handgi.md) for the 22 built-in signs in 1.15.1, one-shot shortcuts and timed desktop sequences. Each hand has 15 named choices in Dynamics. Read [several people on one PC](docs/xaiht-link.md#several-people-on-one-pc) and the [two-account checks](docs/verification/2026-12-28-several-accounts.md) before changing how XT keeps its xaiht.org connections. Read [old connections and accounts](docs/xaiht-link.md#old-connections-and-accounts) and the [cleanup checks](docs/verification/2026-12-28-rc-old-data.md) before changing what Remote-Controller erases. Read the [palm direction and noise checks](docs/verification/2026-12-27-handgi-palm-directions.md) and [retraining results](docs/verification/2026-12-27-handgi-palm-retraining.md) before changing horizontal palm recognition, hand assignment or adaptive filtering. Read the [side-hand recognition and denoising checks](docs/verification/2026-12-27-handgi-side-hands.md) before changing profile detection, picture sampling or the training threshold. Review the [1.10.0 tilted sign and modifier checks](docs/verification/2026-12-22-handgi-tilt-tab.md) before changing orientation, per-hand key holds or shortcut delivery. Review the [1.11.0 hold and noise checks](docs/verification/2026-12-23-handgi-hold-noise.md) before changing how a held window survives unclear pictures or lost hands. Read the [absolute placement and per-sign checks](docs/verification/2026-12-22-handgi-absolute-lock.md) for 1.9.0. The [claw grab and Try it checks](docs/verification/2026-12-11-handgi-claw-grab.md) cover 1.5.0 with the camera off. The [recorded Close checks](docs/verification/2026-12-06-handgi-recorded-close.md) document the specific recordings and Explorer windows tested. The [5 December standalone preview](docs/verification/2026-12-05-handgi-sequences.md) is a separate historical verification.

Before changing the HandGI classifiers or gesture timing, review the [29 December timing checks](docs/verification/2026-12-29-handgi-stability.md), [network training](docs/verification/2026-12-29-handgi-networks.md) and [25-video comparison](docs/verification/2026-12-29-handgi-palm-continuity.md).

- The authoritative source checkout is `C:\Development\XAIHT\repo\Tlachihuani` (Angela's correction, 11 November 2026). Use this root for all new work; do not use the former checkout as the active codebase. The separate reference checkout is `C:\Development\XAIHT\Tlamatini`, upstream [XAIHT/Tlamatini](https://github.com/XAIHT/Tlamatini).
- A .NET 10 lifecycle foundation is implemented. Read [implementation status](docs/implementation-status.md) for evidence and remaining gates. Console-host verification does not certify an installed SCM service.
- XT starts and stops the local services. Tlamatini’s Panels menu opens Torrenter Workspace, Torrenter Sources and Tlachihuani · Remote-Controller. The approved Remote-Controller adapter handles account-bound operations and website prompt delivery. See the [integration guide](docs/tlamatini-integration.md) before making cross-repository changes.
- GitHub repository: [XAIHT/Tlachihuani](https://github.com/XAIHT/Tlachihuani) (`https://github.com/XAIHT/Tlachihuani.git`). Do not create additional remotes or push without Angela's explicit instruction.
- Use the exact name **Tlachihuani**. Do not propagate the occasional spelling `Tlachihani`.
- Development commands, diagnostics, scripts, builds, tests, and browsers must run in a verified visible foreground window on Angela's real desktop. Read [the local execution policy](docs/development-execution.md). Headless execution is forbidden. Leave consoles open afterward and monitor long runs every 5–15 seconds.
- Product service/tray/helper processes must not acquire extra consoles or steal focus merely to satisfy development visibility. Windows SCM owns the noninteractive service. Development verification of it remains visible.
- Preserve unrelated files and author attribution. Never rewrite Git history. Do not modify Tlamatini database backup/restore mechanics or run its destructive `build.py` for this project.
- Do not register a workflow agent, tool, skill, MCP, database row, or prompt example merely to expose a service-control panel.
- The service accepts a closed, typed operation set. No arbitrary command, executable path, service name, or PID supplied by a browser may be executed or killed.
- Use owned process handles and verified identities for termination; never kill by image name or a stale PID.
- Flow Pills (XT's `--flow-pills` window) runs only the agents, Python and models of the Tlamatini installation it finds, and ends processes only through each run's own job. Read [Flow Pills](docs/flow-pills.md) before changing it.
- HandGI (`Tlachihuani.HandGI.exe`) runs only in the signed-in user's session. XT ends it only through its verified `service.json` record. Tests run it in a test folder with `--camera-off` and never turn on Angela's camera. Read [HandGI](docs/handgi.md) before changing it.
- When Angela asks to build with her installed HandGI configuration, run `Build-Release-With-Installed-HandGI.cmd`. It updates `config/HandGI.ReleaseSettings.json` from saved data and verifies the result against the packaged reader. After uninstall it uses the newly built reader for capture. A partial installation is an error. Ordinary releases use the existing file. See [HandGI release settings](docs/release-building.md#handgi-release-settings).
- `Build-Release.cmd` restores into its own package cache. If restore stalls on packages that cache has never held, follow [When restore stalls](docs/release-building.md#when-restore-stalls) instead of retrying.
- Do not add dependencies until needed. Pin and review them during implementation, not by copying Tlamatini's large dependency set.
- Angela disabled Snyk on 2026-10-11. Do not invoke Snyk tools, skills, hooks, or scans. Use the pinned package lock files and NuGet audit for dependency checks.

## Torrenter file erasure · 1.15.1 · 1 January 2027

Review the [erasure guide](docs/torrenter.md#erase-files) and [dummy-file checks](docs/verification/2027-01-01-documentation-audit.md#torrenter-erasure-follow-up) before changing delivery or file removal. Preserve the approved absolute paths, creation evidence for delivered copies and the checks on open Windows handles. Use [test_erasure.py](tests/integration/test_erasure.py) with the private Jobs runtime and disposable files under `artifacts/verification`.

## The door for Tlamatini

`Tlachihuani.Control.exe --api` answers one JSON request from Tlamatini's agent Tlachihuani-Controller. [abilities.json](src/Tlachihuani.Windows/abilities.json) is the master list of abilities, signs, actions, settings and limits, and the [guides](src/Tlachihuani.Client/guides) are in English and Spanish. **When you add a sign, an action, a setting, a page or a request, add it to that list and to a guide in both languages**, then run `Tlachihuani.Checks --controller-catalog HANDGI.EXE`. This compares catalog and guide coverage with the programs. Review the wording and behavior separately. The controller takes a named operation and typed arguments. New controller-created gestures are saved disabled. Operations marked `X` require confirmation on the PC and are refused from a phone. Never send `services.*` from an automated test. These operations can control the installed services and start HandGI with its camera. Even `check_only` for `flows.run` can open Flow Pills. Read [the door](docs/controller-door.md) and the [checks and limits](docs/verification/2026-12-29-controller-door.md).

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
