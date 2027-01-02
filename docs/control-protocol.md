# Local control protocol v1

In **[1.15.1](releases/v1.15.1.md)** the primary controller returns one JSON result for each invocation. XT also implements verified shutdown of its services and session processes. The original proposal for a browser-requested elevated helper and durable lifecycle receipts is documented in [the integration design](tlamatini-integration.md).

Jobs and Remote-Controller provide separate native interfaces. XT calls [JobsEndpoint](../src/Tlachihuani.Windows/JobsEndpoint.cs) for [Torrenter](torrenter.md) and [RcEndpoint](../src/Tlachihuani.Windows/RcEndpoint.cs) for [Remote-Controller](remote-controller.md#storage-and-native-control). The installed service pipe names are `XAIHT.Tlachihuani.Jobs.v2.<installation-id>` and `XAIHT.Tlachihuani.RC.v1.<installation-id>`. Each uses its own installation ID. `Tlachihuani.Jobs.exe --control` and `Tlachihuani.RC.Server.exe --control` are command-line clients. Each reads one JSON request and forwards it to the appropriate running service. XT, Flow Pills and HandGI also expose [session pipes](#scm-and-pipe-roles).

`Tlachihuani.Control.exe --api` is a separate door for Tlamatini's agent Tlachihuani-Controller, new in 1.15.0. See [the door](controller-door.md).

The primary service accepts local named-pipe connections. Windows SCM handles its lifecycle operations.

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

## SCM and pipe roles

`Tlachihuani.Control` queries SCM for installation, state and PID even when the service is stopped or its pipe is unavailable. Start, Stop and Restart use SCM. Health and bounded event history use `\\.\pipe\XAIHT.Tlachihuani.v1.<installation-id>`. The primary service and controller read the installation ID from the protected [installation manifest](../src/Tlachihuani.Windows/Installation.cs) and format it as 32 hexadecimal digits without hyphens.

[LocalPipe](../src/Tlachihuani.Windows/LocalPipe.cs) rejects remote clients. Windows checks the connecting token against a pipe access list granting full access to SYSTEM, Administrators and the server account. The configured operator gets client rights that exclude creating new instances. All accepted primary requests are read-only. The controller checks the pipe server against the SCM process and installation image before sending a request.

Each primary pipe message starts with a four-byte little-endian length followed by one UTF-8 JSON object of up to 65,536 bytes. The service hosts 16 listeners. The client allows three seconds including connection. The server starts its own three-second timer after connection and requires byte `0x06` after the reply. Requests need major version 1, a nonnegative minor version, a nonempty request GUID, a supported operation, a nonnegative cursor and a limit of 1–100 (default 50).

## Closed operation set

| Surface | Allowed operations |
|---|---|
| Primary controller CLI | `status` (default), `start`, `stop`, `restart`, `events [--cursor N]` |
| Primary service pipe | `hello` and `status` return health. `events` also returns a page of recent events. |
| XT Stop Services | Requests shutdown for the registered services and closes the verified session processes. XT checks the SCM process identity before escalating a service stop. |
| XT controls for HandGI | `status`, `arm`, `disarm`, `show` with a page (`signs`, `camera`, `try` or `expert`), `stop` |
| [Controller door](controller-door.md) | `Tlachihuani.Control.exe --api` reads a JSON line. It can answer locally or send `do` and poll `result` over the HandGI, Flow Pills or XT session pipe. |

Start, Stop and Restart use SCM even when the primary service's pipe is unavailable. The controller serializes them with an installation-specific mutex. On contention it returns `busy`. Each operation queries SCM again under the lock and has a 30-second deadline. [Controller](../src/Tlachihuani.Client/Controller.cs) · [Lifecycle gate](../src/Tlachihuani.Windows/LifecycleGate.cs)

**Session pipes.** [UserPipe](../src/Tlachihuani.Windows/UserPipe.cs) uses `\\.\pipe\XAIHT.Tlachihuani.<part>.v1.<user-SID>.<session-id>`, where `<part>` is `HandGI`, `FlowPills` or `XT`. An explicit `TLACHIHUANI_USER_DIR` adds a path-derived suffix immediately after `v1`. The server account is the signed-in user. The client checks the recorded PID, process creation time and executable, then verifies the pipe server PID and executable. The records are `HandGI\service.json`, `FlowPills\process.json` and `XT\process.json` under the user folder.

[ControlPipe](../src/Tlachihuani.Windows/ControlPipe.cs) runs two listeners per application. Each client exchange has a five-second deadline. The server sets a ten-second cancellation timer after connection. The client sends `0x06` after reading a reply. The session server reads one byte without checking its value. A pending ability is polled in a new exchange after 300 ms. A later HandGI launch can forward a page request to the running process and exit. See [HandGI](handgi.md#how-xt-and-handgi-work-together).

## Request and result

A primary service pipe request uses snake-case fields. For example, a client can request the first page of events with this body, preceded by its binary length.

```json
{"protocol_major":1,"protocol_minor":0,"request_id":"00000000-0000-4000-8000-000000000001","operation":"events","cursor":0,"limit":50}
```

The service reply carries request and installation IDs and observation time. Successful replies include a health snapshot. `events` selects entries after the cursor from the latest 256 events. `next_cursor` is the last sequence returned, or the supplied cursor for an empty page. A nonzero cursor older than the retained history sets `cursor_expired`. Each service boot starts a new instance and event sequence. Reset the cursor to zero when the instance changes.

The controller checks the reply major version, request and installation IDs, held process, and current SCM PID. A successful reply also needs a matching service PID and nonempty instance ID.

The primary CLI emits a `ControlReply` on standard output. It carries the operation, phase, observation time, mode, installation ID, observed service state, capabilities and any error. Status can successfully report that the service is absent or stopped. The exit code is 0 for success, 2 for invalid input, 3 for an absent installation, 4 for access denial, 5 for contention or identity change, 6 for timeout, 7 for an incompatible protocol and 8 for other failures. The separate `--api` interface uses its [own result and exit codes](../src/Tlachihuani.Client/Door.cs).

[Wire records and framing](../src/Tlachihuani.Contracts/Protocol.cs) · [Primary service exchange](../src/Tlachihuani.Service/ServiceWorker.cs) · [CLI arguments and exit codes](../src/Tlachihuani.Control/Program.cs)
