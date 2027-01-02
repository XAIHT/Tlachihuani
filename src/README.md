# Source components

The [1.15.1](../docs/releases/v1.15.1.md) [solution](../Tlachihuani.slnx) includes 14 source projects, three check executables and the build-time TraceWeaver. The Windows release publishes six executables.

| Release component | Role |
|---|---|
| Service | Primary SCM service with local status, events and heartbeat. |
| Jobs | SCM service that runs Torrenter, its queue and local REST workspace. |
| RC.Server | Remote-Controller SCM service for local pairing and approved Tlamatini account access. It also [erases old accounts and permissions](../docs/xaiht-link.md#old-connections-and-accounts). |
| Tray (XT) | Signed-in-user service overview, aggregate Start/Stop, website link and launch broker. XT also hosts Flow Pills in its own process. |
| HandGI | Camera capture in the signed-in session, 22 built-in signs including [four palm directions](../docs/handgi.md#palm-up-and-palm-down) and [both side hands](../docs/handgi.md#side-hands), sound and page controls, one-shot Tab shortcuts and [gesture sequences with per-hand key and window locks](../docs/handgi.md). |
| Control | Primary-service status, events, start, stop and restart. The separate [`--api` mode](../docs/controller-door.md) accepts one JSON request from Tlachihuani-Controller and returns one JSON reply. |

Contracts, Core, Client and Windows implement the shared protocol and lifecycle. Windows contains the [ability catalog](Tlachihuani.Windows/abilities.json). Client embeds the [English and Spanish guides](Tlachihuani.Client/guides) and routes controller requests. FlowPills, HandGI.Core and RC supply their respective runtime libraries. RC.Cloud is a separate loopback development host. Tlachihuani.Elevated is a design placeholder for a lifecycle helper. The installer uses its own maintenance helper. [Implementation status](../docs/implementation-status.md)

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
[current integration guide](../docs/xaiht-link.md) and [dated evidence](../docs/verification/2026-11-23-hosted-prompts.md) before making
installation or release-acceptance claims. This pass changes documentation only;
existing version identifiers and installed services remain unchanged.
