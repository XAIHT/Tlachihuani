# Service lifecycle

In [Tlachihuani 1.15.1](releases/v1.15.1.md), XT controls three manually started Windows services and two signed-in-user applications. The fixed-service JSON controller supports status, events, start, stop and restart. XT also implements aggregate **Stop Services** and **End everything and exit**, described under [Tray lifecycle](#tray-lifecycle). The Service Control Manager (SCM) reports process state separately from worker health.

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

## States

The controller reports `not_installed`, `stopped`, `start_pending`, `running`, `stop_pending`, `paused`, `pause_pending`, `continue_pending`, or `unknown` from SCM. The primary controller has no pause or resume command. Stopping a paused service is supported.

The service tracks `initializing`, `healthy` and `stopping`. The controller reports `unknown` before a health observation and can mark a stale heartbeat `degraded`. If the pipe fails while SCM reports `running`, [XT’s overview](../src/Tlachihuani.Tray/StatusForm.cs) keeps the SCM state and displays **Health unavailable** alongside the error. The proposed browser panel is described in the [integration design](tlamatini-integration.md).

```mermaid
stateDiagram-v2
    [*] --> NotInstalled
    NotInstalled --> Stopped: separate installer
    Stopped --> Starting: explicit Start
    Starting --> Running: SCM reports running
    Starting --> Stopped: startup failure
    Running --> Stopping: Stop
    Stopping --> Stopped: cancellation / worker exit / SCM stopped
    Running --> Stopped: XT verified termination
    Stopping --> Stopped: XT verified termination after timeout
```

## Operation semantics

| Action | Behavior and completion evidence |
|---|---|
| Primary Start | Requests SCM start for the fixed installed service. An already running service succeeds. A pending stop must finish before starting. A pending start is observed until the service runs or fails. This command does not install the service or wait for pipe health. |
| Primary status | Queries SCM independently. With a PID in `running` or `start_pending`, the controller requests pipe status. A successful observation includes the instance, version, uptime and last heartbeat. Errors appear separately in the controller reply. |
| Primary Stop | Waits for any pending start, then requests normal SCM stop for a running or paused service. Waits for a pending stop to finish. An already stopped service succeeds. |
| Primary Restart | Completes Stop and then Start under the same lock and deadline. Neither operation forces termination. |
| XT Start Services | [Starts all five components in parallel](../src/Tlachihuani.Tray/TrayStartActions.cs) and reports any failures together. Explicitly enables Torrenter even if it was previously disabled. A failed component does not roll back the others. |
| XT Stop Services | Requests the three SCM services to stop in parallel. XT gives Jobs additional time to save progress while stopping. Any escalation requires the verified installation path and a held process handle. It immediately ends the recorded HandGI and Flow Pills processes. XT checks the resulting state and reports component failures. |

The primary JSON controller serializes lifecycle changes through the installation’s cross-process mutex. A competing request receives `busy`. The [lifecycle gate](../src/Tlachihuani.Windows/LifecycleGate.cs) gives a change 30 seconds, including both phases of Restart. The primary CLI has no separate force command or durable lifecycle receipts. [Controller commands](../src/Tlachihuani.Control/README.md)

## Deadlines and recovery

**Start Services** allows a separate 40-second readiness check after all startup steps succeed. [XT checks](../src/Tlachihuani.Tray/ServiceReadiness.cs) for a healthy, running primary service, a ready Torrenter API, and a ready Remote-Controller listener. HandGI and Flow Pills are part of startup, while the tray’s service readiness indicator reflects the three Windows services.

**Stop Services** allows three seconds for each Windows service to exit. If XT lacks a process handle or termination rights, it waits up to 20 more seconds and reports the outcome. With a verified handle and termination rights, Jobs in `stop_pending` gets up to nine additional seconds to save progress. XT allows up to five seconds to observe exit after a forced termination. After successful stop requests, it allows ten seconds for Windows to report the three services stopped or absent. [Shutdown code](../src/Tlachihuani.Windows/ForcedStop.cs) · [Confirmation](../src/Tlachihuani.Tray/TrayServices.cs)

Setup registers all three services for manual startup. The optional sign-in shortcut starts XT with its tray icon. The Start menu and Desktop shortcuts use `--show` to open the service overview. Launching XT alone leaves the services as they are. When Windows restarts a forcibly ended service, XT’s recovery guard can request an ordinary stop. The guard watches for 75 seconds, checking about once a second. A stop already started can take up to 40 seconds. A new **Start Services** cancels outstanding guards.

For primary status and events, the controller allows three seconds for connection and exchange. The service allows three seconds from connection through acknowledgement. See the [local protocol](control-protocol.md#scm-and-pipe-roles) for the distinct timeouts on session pipes.

The primary worker updates its heartbeat every two seconds. The controller reports `degraded` when the last heartbeat is more than six seconds old or more than five seconds in the future. [XT](../src/Tlachihuani.Tray/TrayContext.cs) requests status every three seconds, even with its overview hidden. The separate [Services window](../src/Tlachihuani.Tray/ServicesForm.cs) uses a four-second refresh timer while open.

The primary controller’s Stop and Restart never escalate a timeout into forced termination. XT’s aggregate **Stop Services** can escalate as described above. The separate [HandGI Stop button](../src/Tlachihuani.Tray/HandGIControl.cs) first sends `stop` and then waits up to eight seconds for that process to exit before attempting termination through its verified record. During a canceled launch, XT can also terminate the process through the handle returned when it started HandGI.

## Tray lifecycle

[XT](../src/Tlachihuani.Tray/Program.cs) uses a session-scoped mutex. A second launch signals the existing instance to restore the icon and show its overview. WinForms `NotifyIcon` handles Explorer’s `TaskbarCreated` notification. XT disposes the icon on normal exit. Windows may place it in notification overflow.

Remote-Controller is a third independent service with its own lifecycle. **Start Services** always attempts it; **Stop Services** stops it together with the other services. Stopping it disconnects its clients and suspends its scheduler; it never stops Tlamatini or Torrenter. See [Remote-Controller start and stop](remote-controller.md#start-and-stop).

HandGI and Flow Pills are processes of the signed-in user, not services. Each publishes a
record of its process (HandGI's `service.json`, Flow Pills' `process.json`), and XT ends it
through that record after checking its creation time and executable. **Start Services**
starts HandGI and opens Flow Pills without running a flow. Legacy inclusion flags do not
exclude either component. **Stop Services** terminates both verified processes. Flow Pills runs are tied to
their own Windows jobs. See [HandGI](handgi.md) and [Flow Pills](flow-pills.md).

The tray does not auto-start services just because it starts or reconnects. **Exit Tray…**
asks whether to **Hide XT and keep running**, **End everything and exit**, or **Cancel**.
Hiding preserves XT's relay, launch broker and monitoring as well as the independent services;
either shortcut restores the existing XT icon. Ending cancels an accepted startup, waits for it,
closes the separate RC panel through its verified process record, requests shutdown of the five components, waits
for service recovery guards, verifies stopped state, then exits XT. A failed shutdown keeps XT
visible with a diagnostic report. It never kills unrelated applications or deletes downloads.
`XT\process.json` identifies the application for the [controller door](controller-door.md). A running process can have its tray icon hidden.
