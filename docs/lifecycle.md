# Service lifecycle

In [Tlachihuani 1.10.0](releases/v1.10.0.md), XT controls three manually started Windows services and two signed-in-user applications. The fixed-service JSON controller supports status, events, start, stop and restart. XT also implements aggregate **Stop Services** and **End everything and exit**, described under [Tray lifecycle](#tray-lifecycle). The Service Control Manager (SCM) reports process state separately from worker health.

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

SCM state is one of `not_installed`, `stopped`, `start_pending`, `running`, `stop_pending`, `paused`, `pause_pending`, `continue_pending`, or `unknown`. Preserve native codes when an unexpected state is encountered; the initial product does not offer pause/resume.

Application health is separately `unknown`, `initializing`, `healthy`, `stopping`, or `degraded`. A process in SCM RUNNING with an unreachable pipe is **Running · health unavailable**, never Stopped. A disconnected Tlamatini browser says Connection unavailable and retains a visibly stale timestamp. It must not claim the service crashed.

```mermaid
stateDiagram-v2
    [*] --> NotInstalled
    NotInstalled --> Stopped: separate installer
    Stopped --> Starting: explicit Start
    Starting --> Running: SCM running + independent health observation
    Starting --> Stopped: startup failure
    Running --> Stopping: Stop
    Stopping --> Stopped: cancellation / worker exit / SCM stopped
    Running --> Stopped: verified Force kill
    Stopping --> Stopped: verified Force kill after timeout
```

## Operation semantics

| Action | Behavior and completion evidence |
|---|---|
| Start / raise | Request SCM start for the fixed installed service. Already running is an idempotent success. Wait through pending states; show initializing until health is ready. Never install on Start. |
| Monitor | Query SCM independently, then request bounded pipe status if running. Include freshness, instance, version, uptime and last error. |
| Stop | Send the normal SCM stop. Cancel work, stop accepting jobs, flush bounded diagnostics, dispose IPC and finish. Already stopped is success. |
| Restart | Optional convenience: complete Stop, then Start under the same serialized operation. No implicit force kill on timeout. |
| XT Stop Services | Requests the three SCM services to stop in parallel. XT gives Jobs additional time to save progress while stopping. Any escalation requires the verified installation path and a held process handle. It immediately ends the recorded HandGI and Flow Pills processes. XT checks the resulting state and reports component failures. |

The JSON controller serializes lifecycle changes through the installation’s cross-process mutex. Its separate administrative Force kill operation and persistent request receipts remain design items. [Controller commands](../src/Tlachihuani.Control/README.md)

## Deadlines and recovery

**Stop Services** gives the three Windows services three seconds to exit. If Jobs is still in `stop_pending`, XT gives it up to nine more seconds to save progress before escalating. XT can forcibly end only the verified service process. Once the processes exit, Windows may still report a pending stop. XT checks the group for up to ten seconds to confirm each service is stopped or absent. It reports a failure if the deadline expires. [Shutdown code](../src/Tlachihuani.Windows/ForcedStop.cs) · [Confirmation](../src/Tlachihuani.Tray/ServiceReadiness.cs)

Setup registers all three services for manual startup. Windows sign-in can launch XT when that installer option is selected. XT started at sign-in shows only its tray icon. The Start menu and Desktop shortcuts start it with `--show`, which also opens the service overview. Neither starts a service; the services stay stopped until an explicit Start. After a forced stop, XT watches for recovery restarts for up to 75 seconds. A new explicit Start cancels that guard.

Already implemented: the controller gives the whole pipe exchange 3 seconds, and the service gives each request 3 seconds. Proposed browser lifecycle panel budgets: pipe connection 2 s, status response 3 s, control request acceptance 5 s, start 30 s, graceful stop 30 s. Observe SCM checkpoint/wait-hint changes within an overall bounded deadline. UI polling is 2 s while the dialog is open and visible; hidden/closed views stop polling. The Django adapter coalesces reads with a 1 s host cache so tabs do not create a process storm.

The browser panel design proposes a two-second heartbeat, a ten-second stale threshold and a reconnect backoff of up to 30 seconds. Implemented now: the primary service writes a heartbeat every 2 seconds. The controller reports `degraded` when the last heartbeat is more than 6 seconds old, or more than 5 seconds in the future. XT’s native service overview polls every three seconds.

The primary service’s ordinary controller Stop and Restart do not escalate a timeout into forced termination. XT’s aggregate Stop has the explicit escalation described above. Its diagnostic report lists components that failed to stop.

## Tray lifecycle

Use a session-scoped single-instance mutex and a stable icon identity. Initialize the message loop, register the original XT icon, and re-register it after Explorer's `TaskbarCreated` notification. Dispose the icon on normal exit. Windows may place it in the notification overflow; do not rewrite the user's notification preferences to force pinning.

Remote-Controller is a third independent service with its own lifecycle. **Start Services** always attempts it; **Stop Services** stops it together with the other services. Stopping it disconnects its clients and suspends its scheduler; it never stops Tlamatini or Torrenter. See [Remote-Controller start and stop](remote-controller.md#start-and-stop).

HandGI and Flow Pills are processes of the signed-in user, not services. Each publishes a
record of its process (HandGI's `service.json`, Flow Pills' `process.json`), and XT ends it
only through that record, after checking its creation time and executable. **Start Services**
starts HandGI and opens Flow Pills without running a flow. Legacy inclusion flags do not
exclude either component. **Stop Services** ends both at once; the programs they started end with
them. See [HandGI](handgi.md) and [Flow Pills](flow-pills.md).

The tray does not auto-start services just because it starts or reconnects. **Exit Tray…**
asks whether to **Hide XT and keep running**, **End everything and exit**, or **Cancel**.
Hiding preserves XT's relay, launch broker and monitoring as well as the independent services;
either shortcut restores the existing XT icon. Ending cancels an accepted startup, waits for it,
stops all components, closes the separate RC panel through its verified process record, waits
for service recovery guards, verifies stopped state, then exits XT. A failed shutdown keeps XT
visible with a diagnostic report. It never kills unrelated applications or deletes downloads.
Tray presence is reported per session; an absent heartbeat is not proof that a user can see an icon.
