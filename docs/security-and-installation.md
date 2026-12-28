# Privileges, installation and ownership

Tlachihuani **[1.14.1](releases/v1.14.1.md)** uses a machine-wide Windows Installer package and a signed-in operator for its interactive features. Follow [Windows setup](../packaging/setup/README.md) for installation, removal and recovery.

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

## Identities

The three Windows services each run under their own virtual account, registered Manual: `NT SERVICE\Tlachihuani`, `NT SERVICE\Tlachihuani.Jobs` and `NT SERVICE\Tlachihuani.RemoteController`. Remote-Controller listens only on loopback (`127.0.0.1:12481` by default), uses P-256 device proofs and short-lived in-memory sessions, and keeps its installation manifest protected from service and operator writes. See [Remote-Controller storage and native control](remote-controller.md#storage-and-native-control).

The interactive tray runs unelevated as the signed-in user. So does HandGI (`Tlachihuani.HandGI.exe`), one per Windows session, because camera, audio and keyboard actions belong to that user. HandGI never runs in Session 0. Setup grants control rights to the operator selected in the unelevated review. An administrator who supplies UAC credentials does not replace that operator.

Named-pipe DACLs explicitly allow the appropriate service or user identities, administrators and the configured operator. Reject network clients; the default pipe DACL is insufficient. Use precise rights that do not accidentally grant pipe-instance creation to clients. See [Microsoft's named-pipe security reference](https://learn.microsoft.com/en-us/windows/win32/ipc/named-pipe-security-and-access-rights).

## Force termination

**Implemented in the current source: XT's Stop Services.** Each Windows service grants
the configured operator the right to end its own process when it starts
(`OperatorProcessAccess.AllowOperatorStop`: query, terminate and wait only; no right to
read or change the process). **Stop Services** asks every service to stop.
[Shutdown deadlines](lifecycle.md#deadlines-and-recovery) give Jobs extra time to save
progress while stopping. XT can end a service only through a held handle to the process
named by Windows after verifying its executable against the installation. A service started from a binary older than this change has
not granted that right, so XT waits for it and names it; installing Tlachihuani again
allows it. Per-user processes (HandGI and Flow Pills) are ended through the record each
one published, whose PID, creation time and executable must all still match
([ForcedStop.cs](../src/Tlachihuani.Windows/ForcedStop.cs),
[UserProcess.cs](../src/Tlachihuani.Windows/UserProcess.cs)). HandGI's control pipe is
created for that user and session only, and XT accepts a reply only when the pipe's
server is the process HandGI's record names. A separate administrator consent helper for a proposed Tlamatini lifecycle panel remains an [integration design](tlamatini-integration.md).

## Installation, removal and reinstall

**Current package:** HandGI ships in the `HandGI` folder beside the other parts, with its three hand models. It is not a service, so setup creates no service or account for it. Installing or repairing stops with a message while an installed HandGI is running: choose XT → **Stop Services**, then **Exit Tray…** → **End everything and exit** ([setup](../packaging/setup/README.md)). Installing or repairing also stops while any installed `Tlachihuani.Tray.exe` is still running (XT, even hidden, the Flow Pills window or the Remote-Controller panel) or while any of the three services is not stopped.

The elevated setup transaction registers three own-process services as Manual and stopped. Start menu and Desktop shortcuts open the unelevated XT tray. Setup can also add an all-users sign-in shortcut. For a different wizard version, remove the installed product before installing the new one as the original operator.

Removal verifies the installed XT and HandGI processes, retains their handles and requests shutdown before MSI removes the registered services and package files. A slow process can be ended through its verified handle. An interactive uninstaller launched inside the installation relocates to a private ProgramData copy so the wizard can stay open while its installed files are removed. MSI can roll back transaction changes. Applications that exited before the transaction stay closed. Downloads, exports, job state and account manifests are retained. [Setup and recovery](../packaging/setup/README.md) · [December removal and reinstall checks](verification/2026-12-06-installer-folder-release.md)

## HandGI keyboard input

**Alt+Tab** and **Ctrl+Tab** act on the local interactive desktop. HandGI checks the foreground window, desktop and keyboard state before sending the shortcut. A [modifier lock](handgi.md#cycle-through-applications-or-tabs) keeps Alt or Ctrl down across gestures. The held key also affects physical typing, so release the holding sign before using the keyboard. **Practice** simulates the action.

HandGI requests key release on loss of the holding hand, a pause or an interruption in tracking. A watchdog covers stalled camera input. Changing the foreground window ends a Ctrl hold. An Alt hold can continue across the Windows switcher. If Windows accepts only part of a shortcut, HandGI retries outstanding key releases without replaying the Tab press. See [the camera-off checks and their limits](verification/2026-12-22-handgi-tilt-tab.md).

## Storage and diagnostics

XT writes `Tlachihuani.log` (256 MB per file; the current file plus up to 40 older files, about 10 GB) in `%LOCALAPPDATA%\XAIHT\Tlachihuani` for each Windows user; Services → See log shows it. Since 0.38.0 each service also writes a trace log under `%ProgramData%\XAIHT\<service>\logs`, which setup makes writable by the service and readable by the operator; XT copies those lines into Tlachihuani.log, and keys, tokens and passwords are masked. Each service log also rotates at 256 MB and keeps 4 older files; the full copy is in Tlachihuani.log. Since 0.37.0 XT can be connected to xaiht.org: it makes outgoing HTTPS requests only, with no listening port or firewall rule, and keeps its computer keys in `xaiht-link.json`, each protected with Windows DPAPI for that user. Since 1.14.1 it can keep [one key for each of up to eight website accounts](xaiht-link.md#several-people-on-one-pc). xaiht.org stores only each key's SHA-256. Diagnostic messages are logged and never executed. The separate typed prompt channel additionally requires explicit local account approval; its durable grants and receipts are in the RC service's ProgramData state. Since 1.14.0 that service [erases revoked permissions and replaced accounts](xaiht-link.md#old-connections-and-accounts) with their prompts, answers and schedules. This cannot be undone. Prompts, answers and RC native frame contents are not written to XT's log. The website is a trusted HTTPS intermediary, not an end-to-end or PQ transport. See the [xaiht.org link](xaiht-link.md).

### HandGI user files

HandGI keeps its files in `%LOCALAPPDATA%\XAIHT\Tlachihuani\HandGI` for each Windows user: `service.json` (its running process, for XT), `settings.json` (camera and start choices) and `profiles\` (taught signs). The dynamic gesture library alternates between `gestures.library.json.slot-a` and `gestures.library.json.slot-b` in the same directory. Its log goes to that user's `Tlachihuani.log` as component `handgi`. It works only on this computer and never saves or sends pictures of the user ([HandGI](handgi.md)).

Jobs and Remote-Controller have their own loopback endpoints and authorization boundaries. See [Torrenter](torrenter.md) and [Remote-Controller](remote-controller.md) for their supported operations.
