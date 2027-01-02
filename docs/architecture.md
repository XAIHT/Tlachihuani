# Architecture

Version **[1.15.0](releases/v1.15.0.md)**, released 29 December 2026. The diagram shows which process owns each control surface. [Implementation status](implementation-status.md) links to the dated checks.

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
installation or release-acceptance claims.

## Process model

```mermaid
flowchart LR
    UI["Tlamatini Panels → Torrenter Workspace / Torrenter Sources"] --> JOBS["Tlachihuani.Jobs — Session 0"]
    RCUI["Tlamatini Panels → Tlachihuani · Remote-Controller"] --> ADAPTER["Tlamatini account adapter"]
    ADAPTER <-->|"fixed native control operations"| RC["Tlachihuani.RemoteController — Session 0"]
    CTL["Tlachihuani.Control — transient"] -->|"query / start / stop"| SCM["Windows Service Control Manager"]
    AGENT["Tlamatini → Tlachihuani-Controller"] <-->|"one JSON request and reply"| API["Tlachihuani.Control --api"]
    API <-->|"catalog and bilingual guides"| DOCS["Client + Windows"]
    API <-->|"user pipe"| TRAY
    API <-->|"user pipe"| HANDGI
    API <-->|"user pipe"| FP
    SCM --> SVC["Tlachihuani — Session 0"]
    SCM --> JOBS
    SCM --> RC
    CTL <-->|"local named pipe"| SVC
    TRAY["Tlachihuani.Tray — user session; XT icon"] <-->|"local named pipe"| SVC
    TRAY -->|"shared native control library"| SCM
    TRAY -->|"Stop Services: the process SCM names, executable checked"| SVC
    TRAY <-->|"per-user pipe, verified process record"| HANDGI["HandGI — camera, sound, keyboard and window gestures"]
    TRAY -->|"launch and stop"| FP["Flow Pills — interactive session"]
    TRAY <-->|"Jobs control pipe"| JOBS
    TRAY <-->|"RC control pipe"| RC
```

Windows services can continue when the browser or Tlamatini closes, the tray icon is hidden or a user signs out. **End everything and exit** asks the three services to stop and ends HandGI and Flow Pills in XT’s session. Other signed-in users can have their own tray and session processes. The tray belongs to an interactive session. See [Windows service isolation](https://learn.microsoft.com/en-us/windows/win32/services/interactive-services).

[Controller requests](controller-door.md) run in a short-lived process in the signed-in session. `describe` and `guide.read` can be answered locally. HandGI receives its own requests. Flow Pills receives its requests except close and restart, which go through XT. Running a flow can open Flow Pills even for `check_only`. XT handles service and phone operations. The normal primary-service commands use a separate protocol.

## HandGI motion and sign settings

The per-user HandGI process evaluates camera observations and dispatches actions to the active window. The sign editor stores optional static overrides in the selected profile and separate dynamic overrides for each hand in each stage. Existing definitions inherit defaults. The [HandGI guide](handgi.md) covers calibration and [the recorded checks](verification/2026-12-22-handgi-absolute-lock.md) distinguish native placement from simulated replays.

```mermaid
flowchart LR
    H["Hand observations and timestamps"] --> T["Hand, facing direction and finger angle"]
    T --> S["Static sign decision"]
    T --> G["GestureRuntime"]
    S --> K["Sound, page key or single shortcut"]
    G --> L{"Locked finish?"}
    L -->|Alt or Ctrl| B["Hold one modifier"]
    B -->|Other hand repeats| C["Send one Tab press"]
    C --> B
    B -->|Release or interruption| U["Release the key"]
    L -->|Move| M["Map grip to upper left"]
    L -->|Resize| R["Map opposite corners"]
    L -->|No| D["Dispatch configured action"]
    M --> A["Restore if needed and place from original lock"]
    R --> A
    A --> F["Filter fresh contacts and apply display limits"]
    F --> W["Position the active window"]
    F -->|Evidence uncertain| P["Freeze until reacquisition or timeout"]
    P -->|Recovered| F
```

**Picture quality.** `SamplerGraph` reduces the effect of isolated bright and dark pixels before detection. When a narrow hand is hard to find, `HandTracker` can try other crops, adjust contrast or check a reflected view on the next frame. It maps the result back to the original camera coordinates. A hand below 90% presence cannot start a named sign or supply a training sample.

**Horizontal palms.** HandGI uses 21 hand landmarks, their relative depths and the assigned hand to distinguish [palm up from palm down](handgi.md#palm-up-and-palm-down). The two classifiers in `PalmDirectionEvidence` separate the horizontal pose from competing signs and resolve the palm direction. Handedness follows the person even if the preview is mirrored. A clear palm suppresses other labels for that hand. A named sign still needs at least 90% hand presence to start.

**Recognition image.** `ImpulseDenoiser` measures isolated bright and dark pixels across the image. When they are widespread, it median-filters a copy for inference. After two filtered misses, the tracker tries the next frame unfiltered. A further miss can trigger gentle smoothing along rows in the next noisy picture, preserving high-contrast edges. The preview uses the original capture. See the [CPU and DirectML replays](verification/2026-12-27-handgi-palm-retraining.md).

**Side hands.** `SideHandEvidence` checks that the four extended fingers are close together and their combined direction is within 25° of vertical. The projected width and relative depth of the finger joints distinguish the little-finger edge from a palm or back facing the camera. The thumb direction must agree with the assigned hand. A clear [side hand](handgi.md#side-hands) excludes competing signs on that hand in both Statics and Dynamics.

**Palm and back orientation.** `TiltEvidence` measures the direction of the four fingers in camera pixels. The direction test reserves up to 12° from vertical for upright palms and backs and 18° through 100° for tilted ones. Neither starts in the intervening gap. The hand and the side facing the camera select one of four tilted signs. This test also applies to taught replacements for **Open hand**.

**Keyboard.** Only a finish stage can assign a key hold. `GestureRuntime` matches further Tab steps for the same action while `WindowGestureActions` checks that the original hand still holds its sign. `GestureTabKeys` keeps one modifier down until release, guards against conflicting keys and uses a 350 ms watchdog if frames stop. A Ctrl hold is bound to its original foreground window. An Alt hold can follow the application switcher. See [key assignments](handgi.md#cycle-through-applications-or-tabs) and [simulated input checks](verification/2026-12-22-handgi-tilt-tab.md).

## Implemented planes · 1.15.0

The current product runs three independent own-process Windows services and the
per-session XT tray, plus two per-user processes started from XT: Flow Pills and
HandGI. HandGI was released in 1.1.0 (commit `41b045a`). The
installer registers every service **Manual and stopped**, each under its own virtual
account `NT SERVICE\<service name>`.

| Process | Role | Details |
|---|---|---|
| `Tlachihuani` (`Tlachihuani.Service.exe`) | Original lifecycle and health service | [Lifecycle](lifecycle.md) |
| `Tlachihuani.Jobs` | Provider host: Torrenter worker and the account-scoped REST/web facade on `127.0.0.1:12064` | [Torrenter](torrenter.md) |
| `Tlachihuani.RemoteController` (`RCServer/Tlachihuani.RC.Server.exe`) | Tlamatini-RC web client, enrollment, device grants, sessions, receipts, events and schedules; local-only on `127.0.0.1:12481` by default | [Remote-Controller](remote-controller.md) |
| `Tlachihuani.Tray` (XT) | Session tray, Services and Remote-Controller panels, the interactive-session application-launch broker used by RC, Tlachihuani.log with See log, and the xaiht.org link | [Panel and tray](panel-and-tray.md), [xaiht.org link](xaiht-link.md) |
| `Tlachihuani.Tray --flow-pills` (Flow Pills) | A separate per-user window, not a service: opens, draws and runs Tlamatini's `.flw` flows and `.fpmt` flow pills, each run on its own thread and in its own Windows job | [Flow Pills](flow-pills.md) |
| `Tlachihuani.HandGI` (HandGI) | Uses the signed-in user’s camera for static signs and one- or two-hand sequences. Controls sound, windows, Start, Page Up, Page Down, Alt+Tab and Ctrl+Tab. A finish stage can lock a window grip or hold a keyboard modifier. Practice previews the action. | [HandGI](handgi.md) |
| `Tlachihuani.Control` | Runs one primary-service command or handles one Tlachihuani-Controller request with `--api`. | [Control protocol](control-protocol.md) and [controller guide](controller-door.md) |

XT polls xaiht.org over outgoing HTTPS, with one independent connection for each [connected account](xaiht-link.md#several-people-on-one-pc). It logs and acknowledges diagnostic messages. For a typed prompt, XT hands the operation to Remote-Controller for the approved Tlamatini account, then relays the account’s progress, approval requests and answer. Remote-Controller erases revoked permissions and [replaced accounts](xaiht-link.md#old-connections-and-accounts) in an hourly sweep. See [the xaiht.org link](xaiht-link.md).

The .NET projects use `TraceLog`. TraceWeaver skips files marked `tlachihuani:trace-off`, including the controller request handler. The Python workers have separate logging code. Repeated passes can be summarized. Queues are bounded, so a log is an aid to diagnosis and can omit events.

XT combines the current user's logs under `%LOCALAPPDATA%\XAIHT\Tlachihuani`. Its [copier](../src/Tlachihuani.Tray/ServiceLogCopier.cs) scans service log folders, the Jobs and Remote-Controller state logs, and `script-logs`. It waits 300 ms between passes and saves offsets to `log-copy.json` roughly every five seconds when they change and again at shutdown. It can recover the previous rotation. A crash or several rotations while XT is away may cause repeats or gaps. See [log locations](../src/Tlachihuani.Windows/LogPaths.cs) and [See log](log-viewer.md).

[Torrenter](torrenter.md) logs a sample of each repeated alert type and writes its
trace through a bounded queue. It still processes the whole batch for transfer
state changes. A delayed count request leaves XT able to display the engine and
REST listener status. For ordinary requests, Jobs retains the [1.0.1](releases/v1.0.1.md)
15-second reply budget and three-minute threshold for a missing reply.

XT's **Stop Services** requests shutdown of the three Windows services in parallel
([ForcedStop.cs](../src/Tlachihuani.Windows/ForcedStop.cs)). HandGI and Flow Pills are
ended through the process each one published (`UserProcess.cs`: PID, creation time and
executable must all still match), and the programs they started end with their
kill-on-close jobs. When Jobs is stopping, XT allows extra time for the worker to
save progress. Any escalation requires a held handle to the verified service
process. XT checks the final service states before confirming shutdown. See
[shutdown deadlines](lifecycle.md#deadlines-and-recovery) and [panel and tray](panel-and-tray.md#tray).

`Tlachihuani.RC.Cloud` is a separate cross-platform development host (hosted BFF,
computer directory and opaque relay) for the isolated HTTPS loopback lab. It
executes no Tlamatini commands and is not part of the Windows package. See
[hosted development](hosted-development.md).

## Windows runtime

The Windows services and WinForms session applications run on .NET 10. The x64 package includes its runtime and the private Python/libtorrent runtime used by Torrenter. See [release building](release-building.md) for the pinned toolchain and [Windows setup](../packaging/setup/README.md) for deployment.

## Component responsibilities

| Source directory | Responsibility |
|---|---|
| `src/Tlachihuani.Contracts` | Versioned DTOs, operation/error vocabulary, validators; no Windows or UI dependency. It also holds `TraceLog`, the shared .NET logger |
| `src/Tlachihuani.Core` | Lifecycle (start/stop/restart over `IServiceBackend`), health state, cancellation and the bounded 256-event history |
| `src/Tlachihuani.Windows` | SCM calls, service/process identity checks, ACLs, installation discovery, native errors, user pipes, ability catalog and approval rules |
| `src/Tlachihuani.Service` | Windows service host, IPC server, heartbeat, diagnostic sinks |
| `src/Tlachihuani.Client` | Primary-service client, timeouts, version handling, controller routing and embedded English and Spanish guides |
| `src/Tlachihuani.Control` | Runs one primary-service command or starts the `--api` request handler. SCM status is available even when the primary service is down |
| `src/Tlachihuani.Tray` | XT: one icon per participating session, menu and overview, the Services… window (Runtime, Access, xaiht.org), the See log viewer, the Remote-Controller panel, the Flow Pills window (`--flow-pills`), service-log copying, the xaiht.org link and the launch broker |
| `src/Tlachihuani.Elevated` | Design placeholder for a separately consented elevated helper. XT implements its service shutdown in `Tlachihuani.Windows/ForcedStop.cs` |
| `src/Tlachihuani.Jobs` | Implemented: provider registry, Torrenter worker lifetime, REST/web facade and launcher page on port 12064 |
| `src/Tlachihuani.FlowPills` | Implemented: flow documents, the run registry and admission limits, `.flw` runs with Tlamatini's agents in owned jobs (compiled by `workers/flowpills`), `.fpmt` runs with Tlamatini's models, independent log tails |
| `src/Tlachihuani.HandGI` | Implemented: HandGI's per-user process, its Gestures page, sequence editor, practice and camera views, saved libraries, stage matching, window actions, modifier holds and Tab delivery, the claw window grab with its camera map (drawn shapes only, never the camera's picture) and the Try it list of signs. XT uses its control pipe |
| `src/Tlachihuani.HandGI.Core` | Implemented: camera capture, hand tracking and sign recognition with ONNX Runtime, per-hand sign classification and confidence, finger angle and hand orientation (`TiltEvidence`), the claw signs measured from the hand's joints (`ClawEvidence`), the room a hand has before it leaves the camera's view (`FrameRoom`), timestamped tracking observations, per-user settings, static sound actions and self-tests |
| `src/Tlachihuani.RC` | Implemented: Remote-Controller contracts, access/permissions, durable operations and state store |
| `src/Tlachihuani.RC.Server` | Implemented: Remote-Controller service, web client assets, mobile workspace and outbound hosted connector |
| `src/Tlachihuani.RC.Cloud` | Implemented for development only: hosted BFF, OIDC sign-in, computer directory and bounded relay |

Core and Contracts do not import Service, Tray, or Tlamatini. The service contains no desktop automation, microphone capture, browser host, model integration, or arbitrary process launcher in the foundation release. Future workloads are cancellable implementations behind a narrow Core interface, with their privileges evaluated separately.

## Ownership and persistence

Installed layout: `%ProgramFiles%\XAIHT\Tlachihuani` for administrator-owned binaries; `%ProgramData%\XAIHT\<service name>` for ACL-protected configuration, logs, and state; `%LOCALAPPDATA%\XAIHT\Tlachihuani` for each user's Tlachihuani.log and its rotated files, the `script-logs` folder, log-copy.json, Last-service-error.txt, xaiht-link.json, the HandGI and FlowPills folders and tray preferences. Resolve Windows known folders rather than assuming drive C at runtime. These are distinct from the requested source checkout.

SCM starts the service independently. Do not launch it under Tlamatini's agent pool or inherit `TLAMATINI_AGENTS_ROOT`. Setup optionally adds an all-users Startup shortcut for XT. Its Start menu and Desktop shortcuts also open the tray in the signed-in session. Neither resident process belongs in Tlamatini's subprocess tree, updater deletion set, or orphan-reaper registry. Short-lived controllers may be Tlamatini children; terminating them must not terminate the service.

Use UTC timestamps in machine contracts and local time for user display. TraceLog masks recognized secret fields and patterns. Keep logs private. The Jobs worker maintains its own SQLite journal. The primary service updates its heartbeat every two seconds. See [Lifecycle](lifecycle.md) for freshness and [the log viewer](log-viewer.md) for retained history.
