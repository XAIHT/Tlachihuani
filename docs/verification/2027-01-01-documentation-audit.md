# Documentation and source audit · 1 January 2027

The baseline was the [1.15.0 release](../releases/v1.15.0.md), released 29 December 2026, and the local checkout at `39b06a2` before the documentation edits. This review compares the files in the [project inventory](../project-tree.md). It does not establish how every installation behaves.

## Scope and method

The starting inventory contained 718 files, including 158 Markdown documents, six HTML files, eight SVGs, the Spanish HandGI manual, 330 C# files, 51 Python files, 34 PowerShell scripts and 43 JavaScript files (14 `.js` and 29 `.mjs`). The audit added this report. The initial Markdown inventory included 30 release records, 50 verification records and 11 help topics in each language.

The review indexed the C# syntax trees and searched the text corpus for documented terms, configuration keys, file paths, command switches and limits. It compared the relevant handlers, defaults, UI labels and tests with the guides. It checked the current instructions separately from design proposals and dated observations. A syntax inventory and reference checks cannot prove every sentence or reproduce historical tests.

## Findings and corrections

| Area | What was corrected | Evidence |
|---|---|---|
| Release history | Nineteen older pages pointed to 1.9.0 as latest. The preview pointed readers to 1.8.0. The audit corrected navigation to 1.15.0, the release at that checkpoint. The 1.15.1 update preserved the older package names, dates and measurements. | [Release records](../releases) and [version properties](../../Directory.Build.props) |
| Installed controller | The 29 December development checks and the 30 December installed checks had been conflated. All eight installed read-only guide and search flows passed across both Tlamatini editions. Installed changes and approvals still need separate evidence. | [Dated checks](2026-12-29-controller-door.md) |
| Tlachihuani-Controller | Documented the separate `--api` route, one JSON request and reply, which requests reach each process, approval rules and restrictions by origin. Of 69 entries, 38 are marked for the door and 31 for other paths. The example now explains why the packaged fist can return a locked result. A check of `flows.run` can open Flow Pills. Starting services can start the camera. | [Door](../../src/Tlachihuani.Client/Door.cs), [catalog](../../src/Tlachihuani.Windows/abilities.json), [permissions](../../src/Tlachihuani.Windows/Abilities.cs) |
| HandGI defaults | The installation profile has eight sequences, seven on. **Move Window 2** is off. The saved sequences use 55% confidence and 25 ms lock time. Right palm up and down control volume, **Peace and love** toggles mute, both thumbs are off and hand control starts paused. Built-in fallback values and saved personal libraries are separate cases. | [Installation profile](../../config/HandGI.ReleaseSettings.json) and [configuration](../../config/README.md) |
| Recognition and practice | Corrected the teaching and practice order, disabled-gesture rehearsal, interaction between Statics and Dynamics, holds, device selection, timing and replay instructions. The earlier 25-video comparison still recorded 17 extra actions in the cited sweep and 263 missing left-hand frames. | [HandGI](../handgi.md), [coordinator](../../src/Tlachihuani.HandGI/GestureCoordinator.cs), [recordings](2026-12-29-handgi-palm-continuity.md) |
| Spanish manual | Updated the first-use table and palm actions, and regenerated the source inventory including the controller and shared Windows code. The dated calibration and test material remains separate. | [Spanish technical manual](../../output/pdf/HandGITlachihuaniTechnicalDesign_Spanish.pdf) |
| XT and services | The colored icon measures primary service health, the Jobs API and Remote-Controller readiness. It does not verify HandGI or Flow Pills. Distinguished primary-service commands from aggregate start and stop, individual stop procedures, pipe identities and deadlines. | [Readiness](../../src/Tlachihuani.Tray/ServiceReadiness.cs), [lifecycle](../lifecycle.md), [protocol](../control-protocol.md) |
| In-app help | Corrected Trainer's thumb advice, the local client’s phone guidance, the HTTPS link explanation and the human-readable group status. This documentation pass left the underlying behavior unchanged. The separate erasure fix is described below. | [Trainer](../../src/Tlachihuani.HandGI/Expert/Stages/TrainerStage.cs), [RC panel](../../src/Tlachihuani.Tray/RemoteControllerForm.cs), [link panel](../../src/Tlachihuani.Tray/ServicesLink.cs), [XT replies](../../src/Tlachihuani.Tray/TrayAbilities.cs) |
| Phone and local access | Separated local browser enrollment from xaiht.org. Clarified the first and subsequent polls, diagnostic receipts, retries, account selection, inactivity and erasure rules, and the effect of removal across connections. | [Website link](../xaiht-link.md), [Remote-Controller](../remote-controller.md), [cleanup](../../src/Tlachihuani.RC/OldData.cs) |
| Mobile verification | Preserved the recorded 100 requests, 99 exact answers and 170 mobile checks, including the ES050 miss. Distinguished hosted tests, MySQL, English physical-phone evidence and checks a runner can skip. | [Acceptance](2026-11-13-installed-rc-acceptance.md), [hosted prompts](2026-11-23-hosted-prompts.md), [hosted checks](../hosted-development.md) |
| Torrenter | Corrected Jobs-only startup, sign-in routes, output folders, API limits, queue and recovery behavior, erasure approvals and the scope of desktop tests. | [Guide](../torrenter.md), [worker](../../workers/torrent/api.py), [delivery](../../workers/torrent/delivery.py) |
| Flow Pills and logs | Corrected queue and memory rules, interpreter discovery and overrides, job ownership, settings, shutdown, log filtering, rotation and the limits of copying service logs. | [Flow Pills](../flow-pills.md), [See log](../log-viewer.md), [copier](../../src/Tlachihuani.Tray/ServiceLogCopier.cs) |
| Installation and builds | Corrected the default sign-in shortcut choice, upgrade and removal steps, release tag syntax, HandGI capture and failure cases, package restore, check coverage and legacy preview instructions. | [Setup](../../packaging/setup/README.md), [build guide](../release-building.md), [scripts](../../scripts/README.md) |
| References | The November reports contained 84 links to excluded machine-local artifacts. They now point to 83 labeled local evidence entries in ten reports. Paths are retained for the original machine. The remote client’s hash links refer to JavaScript panels. | [Verification plan](../verification-plan.md) and [client routing](../../src/Tlachihuani.RC.Server/wwwroot/remote.js) |

## Torrenter erasure

At the time of the audit, the preview listed working files before delivered copies. XT showed the job ID, relative paths and sizes. Two copies could look identical. The preview also stored the absolute paths internally.

The original [worker](../../workers/torrent/api.py) cleared completion before looking up the destination again. An in-memory check reproduced a change from `content_generated` to the default Downloads path. The audit did not erase a file. The follow-up below reproduced the failures on disk and changed the worker and dialog.

## Verification and limits

The HandGI and Tlachihuani.Checks development builds both finished with zero warnings and zero errors. The controller catalog check passed 1,254 of 1,254 assertions for 1.15.0, fingerprint `f601e36a`. It compared the embedded English and Spanish help with the catalog and the application’s exported lists. The Remote-Controller contract test, four release-version tests and nine HandGI capture tests passed. The capture suite includes rejection cases with intentionally invalid inputs.

The repository review counted 1,775 local references, including 374 fragments. Nine of those point to seven panels selected by the remote client’s JavaScript router. Local targets and fragments resolved. The review also checked Markdown tables, code fences, SVG and project XML, release navigation, inventory membership and whitespace. It counted 127 external references without contacting the sites. Cross-project source examples refer to their respective checkouts.

Roslyn indexed all 330 C# files. Syntax and data checks parsed 51 Python files, 34 PowerShell scripts, 43 JavaScript files and 35 JSON files. The documentation pass changed wording in four C# files and covered 109 files in total, including this report.

The Spanish manual has 1,498 pages and 206 outline entries. All 7,242 internal links were checked for valid destinations. All 118 indexed source hashes and the installation profile hash matched the working files. The cover, palm instructions, first-use table and source index were also inspected visually. A valid destination establishes that the page exists. A file hash establishes which bytes the index describes.

The Spanish manual at the 1.15.0 audit checkpoint had SHA-256 `a77b6596550f7a12f2df0f0715ed2b9e8cf4d4613f33c0f294d0a6696b7b1d94`.

No new installer or release was built. The review did not run a live camera, control installed services, connect a phone, alter existing accounts, replay private recordings or test a clean Windows install. No external release assets or private evidence files were required to identify 1.15.0. The [verification plan](../verification-plan.md) records the remaining acceptance scenarios.

## Release documentation for 1.15.1

[Tlachihuani 1.15.1](../releases/v1.15.1.md) was released on 1 January 2027. MSBuild evaluated all 20 projects at 1.15.1. The 56 internal dependency ranges in 12 lockfiles changed with the product version. A comparison of the lockfiles confirmed that external dependencies stayed the same. The four version tests and the Remote-Controller documentation contract test passed. The English and Spanish guides each contain the same 11 topics.

The [Spanish HandGI manual](../../output/pdf/HandGITlachihuaniTechnicalDesign_Spanish.pdf) for 1.15.1 has SHA-256 `b44ac12f0be4d4b38a9e29ba1af12ef80045c77aeedb43aeba2939781ce464be`. All 1,498 pages carry the current version. Checks covered 7,242 internal links, 206 outline entries, 118 source hashes and the installation profile hash. This digest identifies the PDF only. Use the [download checksum](../releases/v1.15.1.md#download-checksum) for the Windows ZIP.

## Torrenter erasure follow-up

Three tests against the original worker failed on disposable files under `artifacts/verification`. Those first comparisons supplied a fixed torrent file list to the worker and used real delivery, approval, file and database operations. The same scenarios passed after the correction and again with the real torrent parser.

| Scenario | Before | After |
|---|---|---|
| The primary directory became available again after fallback delivery and the journal reopened | The receipt failed because the reviewed path changed | The approved working and fallback copies were removed. The same-named file in the primary directory survived. |
| The last copy changed after approval | The first file was already gone when the worker detected the change | The operation failed and both files survived. |
| A same-named file occupied the proposed destination without any successful delivery | The worker erased the unrelated file | Only the reviewed working file was erased. |

The [delivery worker](../../workers/torrent/delivery.py) records whether it created each file. A matching file already in place or an older delivery record without creation evidence cannot establish ownership. The [approval dialog](../../src/Tlachihuani.Tray/ServiceDialogs.cs) labels each copy and shows its full path and byte count. The [worker](../../workers/torrent/api.py) binds the receipt to the reviewed list and checks the recorded account destination, job revision and current selection. It verifies published SHA-256 values on the background pool. Incomplete working files have no published digest. The [Windows erasure code](../../workers/torrent/erasure.py) rechecks identity and change times with all the targets open and requests deletion on those same handles. The workspace follows the receipt to report an outcome.

All 31 [erasure tests](../../tests/integration/test_erasure.py) passed in ten consecutive runs with the project’s private Python 3.12 runtime and libtorrent 2.1.1. The expanded suite used real torrent metadata, SQLite, filesystem calls and a worker tick covering two selected files and fallback publication. It exercised stale or missing approvals, repeated requests, intervening changes, restricted sharing, hard links, a directory junction, file replacement, attempted writes and renames, interrupted verification and simulated late failures.

In the simulated second-file failure, the worker withdrew the first deletion mark. When the test also forced withdrawal to fail, the first approved file was lost. The operation reported possible partial erasure, stopped the job and preserved the unapproved file. This is a limit of multi-file erasure. A crash or storage failure can interrupt it. Review a fresh list before trying again.

The development build completed with zero warnings and errors. All seven built worker files matched the source. The XT panel checks and Jobs busy checks passed, as did 10 delivery, 5 tracing, 4 magnet, 14 transfer recovery and 30 workspace table tests. Six isolated checks of the workspace handler covered approval expiry, success, failure, busy responses, failed receipt reads and a pending operation. The controller catalog passed all 1,254 checks with the updated English and Spanish guides. The follow-up covered the worker and confirmation formatting without operating the installed service, opening the actual approval dialog or using the operator’s Downloads folder.
