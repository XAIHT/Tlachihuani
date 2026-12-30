# Local control protocol v1

In **[1.15.0](releases/v1.15.0.md)** the primary controller returns a synchronous JSON result. XT also implements verified shutdown of its services and session processes. The original proposal for a browser-requested elevated helper and durable lifecycle receipts is documented in [the integration design](tlamatini-integration.md).

Jobs, Remote-Controller and HandGI have their own native interfaces: XT manages Torrenter providers over the Jobs pipe ([Torrenter](torrenter.md)), `Tlachihuani.RC.Server.exe --control` serves trusted native adapters and XT over an installation-specific, ACL-protected pipe ([Remote-Controller](remote-controller.md#storage-and-native-control)), and XT drives HandGI over a pipe of the signed-in user ([HandGI's pipe](#scm-and-pipe-roles)). None accepts browser-supplied commands.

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

`Tlachihuani.Control` queries SCM to discover installation/state/PID even while the service is stopped or its IPC is broken. Start, Stop, and Restart use SCM. Health and bounded event history use the service's named pipe, `\\.\pipe\XAIHT.Tlachihuani.v1.<installation-id>`. The installation ID is generated once by the installer, not supplied by a browser.

Use an explicit ACL and reject remote pipe clients. A single pipe can serve authorized local sessions; authenticate the connected Windows identity on every connection and authorize each operation. Do not trust a JSON `user`, `role`, or `pid` claim. Verify the pipe server identity against the live SCM service before trusting responses. Do not let a pipe-squatting process impersonate a stopped service.

Each message starts with a four-byte little-endian length and carries one UTF-8 JSON object of up to 65,536 bytes. The primary service hosts 16 pipe instances. Each exchange has a three-second deadline and ends after the client reads the reply and acknowledges it with byte `0x06`. Events accept a nonnegative cursor and a limit of 1–100 (default 50). The server validates the major version, request ID and operation.

## Closed operation set

| Surface | Allowed operations |
|---|---|
| Primary controller CLI | `status` (default), `start`, `stop`, `restart`, `events [--cursor N]` |
| Service pipe | `hello`, `status`, `events`; later workload methods require separate design |
| XT Stop Services | Requests shutdown for the registered services and closes the verified session processes. XT checks the SCM process identity before escalating a service stop. |
| HandGI pipe | `status`, `arm`, `disarm`, `show` with one page (`signs`, `camera`, `try` or `expert`), `stop`; XT refuses anything else before sending, and no caller names a program, path or PID |

Start, Stop and Restart use SCM even when the primary service's pipe is unavailable. The controller serializes them with an installation-specific mutex. On contention it returns `busy`. Each operation queries SCM again under the lock and has a 30-second deadline. [Controller](../src/Tlachihuani.Client/Controller.cs) · [Lifecycle gate](../src/Tlachihuani.Windows/LifecycleGate.cs)

**HandGI's pipe (implemented in the current source).** HandGI runs camera, sound and desktop gesture controls in the signed-in user's session. Its pipe is `\\.\pipe\XAIHT.Tlachihuani.HandGI.v1.<user-SID>.<session-id>`; a test folder adds its own name. Only that user, SYSTEM and Administrators can open it, and Windows refuses remote clients. XT reads HandGI's `service.json` record, opens the process it names and trusts a reply only when the pipe's server is that process (same PID and executable). Each exchange is one request, one reply and XT's one-byte acknowledgement, and has a five-second deadline. A second HandGI start uses the same pipe to hand over, then leaves. No service in Session 0 talks to HandGI. See [HandGI](handgi.md#how-xt-and-handgi-work-together).

## Request and result

A primary service pipe request uses snake-case fields. For example, a client can request the first page of events with this body, preceded by its binary length.

```json
{"protocol_major":1,"protocol_minor":0,"request_id":"00000000-0000-4000-8000-000000000001","operation":"events","cursor":0,"limit":50}
```

The service reply carries the request and installation IDs, observation time, health snapshot and, for events, the page and cursor. The controller verifies the pipe server's PID and executable, checks the reply IDs, then checks that SCM still identifies the same process. Each service boot has its own instance ID.

The CLI emits a separate `ControlReply` on standard output. It carries the operation, phase, observation time, mode, installation ID, observed service state, capabilities and any error. Status can successfully report that the service is absent or stopped. The exit code is 0 for success, 2 for invalid input, 3 for an absent installation, 4 for access denial, 5 for contention or identity change, 6 for timeout, 7 for a protocol mismatch and 8 for other failures.

[Wire records and framing](../src/Tlachihuani.Contracts/Protocol.cs) · [Primary service exchange](../src/Tlachihuani.Service/ServiceWorker.cs) · [CLI arguments and exit codes](../src/Tlachihuani.Control/Program.cs)
