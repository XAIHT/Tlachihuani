# Privileges, installation and ownership

Tlachihuani **[1.15.1](releases/v1.15.1.md)** uses a machine-wide Windows Installer package and a signed-in operator for its interactive features. Follow [Windows setup](../packaging/setup/README.md) for installation, removal and recovery.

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

Setup registers the three Windows services for manual startup under separate virtual accounts, `NT SERVICE\Tlachihuani`, `NT SERVICE\Tlachihuani.Jobs` and `NT SERVICE\Tlachihuani.RemoteController`. Each has a protected installation manifest. The service and operator can read it. Jobs and Remote-Controller have separate service-writable `state` folders. Remote-Controller also has an operator-readable `settings` folder. See [setup ownership](../packaging/setup/Ownership.cs).

Remote-Controller listens only on loopback (`127.0.0.1:12481` by default). Its local browser access uses P-256 device proofs and in-memory sessions. [The default configuration](../src/Tlachihuani.RC/Contract.cs) allows 16 sessions in total and four per account, with a 15-minute lifetime. See [Remote-Controller storage and native control](remote-controller.md#storage-and-native-control).

The interactive tray runs unelevated as the signed-in user. So does HandGI (`Tlachihuani.HandGI.exe`), one per Windows session, because camera, audio and keyboard actions belong to that user. HandGI never runs in Session 0. Setup grants control rights to the operator selected in the unelevated review. An administrator who supplies UAC credentials does not replace that operator.

[LocalPipe](../src/Tlachihuani.Windows/LocalPipe.cs) rejects remote clients. SYSTEM, Administrators and the pipe server’s own account receive full access. For a service pipe, the operator receives client rights that exclude creating new pipe instances. For a session pipe, the user running the application is also its server account. See [local control](control-protocol.md#scm-and-pipe-roles) and [Microsoft’s named-pipe security reference](https://learn.microsoft.com/en-us/windows/win32/ipc/named-pipe-security-and-access-rights).

## Force termination

Each installed Windows service grants
the configured operator limited query, termination and synchronization rights on its process
through [OperatorProcessAccess.AllowOperatorStop](../src/Tlachihuani.Windows/OperatorProcessAccess.cs).
This grant excludes reading and writing process memory. **Stop Services** asks the three services to stop.
[Shutdown deadlines](lifecycle.md#deadlines-and-recovery) give Jobs extra time to save
progress while stopping. XT can end a service only through a held handle to the process
named by Windows after verifying its executable against the installation. If the service process
cannot be opened for termination, XT waits longer and reports the result. Earlier binaries may lack
the process grant. For **Stop Services**, XT ends HandGI and Flow Pills through the record each
one published, whose PID, creation time and executable must all still match
([ForcedStop.cs](../src/Tlachihuani.Windows/ForcedStop.cs),
[UserProcess.cs](../src/Tlachihuani.Windows/UserProcess.cs)). The [session pipes](control-protocol.md#scm-and-pipe-roles) include the user and Windows session in the name.
The client verifies the server PID and image against the process record before
sending a request. A separate administrator consent helper for a proposed Tlamatini lifecycle panel remains an [integration design](tlamatini-integration.md).

## Installation, removal and reinstall

**Current package:** HandGI ships in the `HandGI` folder beside the other parts, with its three hand models. It is not a service, so setup creates no service or account for it. Installing or repairing stops with a message while an installed HandGI is running: choose XT → **Stop Services**, then **Exit Tray…** → **End everything and exit** ([setup](../packaging/setup/README.md)). Installing or repairing also stops while any installed `Tlachihuani.Tray.exe` is still running (XT, even hidden, the Flow Pills window or the Remote-Controller panel) or while any of the three services is not stopped.

The elevated setup transaction registers three own-process services as Manual and stopped. Start menu and Desktop shortcuts open the unelevated XT tray. Setup can also add an all-users sign-in shortcut. For a different wizard version, remove the installed product before installing the new one as the original operator.

Removal verifies the installed XT and HandGI processes, retains their handles and requests shutdown before MSI removes the registered services and package files. A slow process can be ended through its verified handle. An interactive uninstaller launched inside the installation relocates to a private ProgramData copy so the wizard can stay open while its installed files are removed. MSI can roll back transaction changes. Applications that exited before the transaction stay closed. Downloads, exports, job state and account manifests are retained. [Setup and recovery](../packaging/setup/README.md) · [December removal and reinstall checks](verification/2026-12-06-installer-folder-release.md)

## HandGI keyboard input

**Alt+Tab** and **Ctrl+Tab** act on the local interactive desktop. HandGI checks the foreground window, desktop and keyboard state before sending the shortcut. A [modifier lock](handgi.md#cycle-through-applications-or-tabs) keeps Alt or Ctrl down across gestures. The held key also affects physical typing, so release the holding sign before using the keyboard. **Practice** simulates the action.

HandGI requests key release on loss of the holding hand, a pause or an interruption in tracking. A watchdog covers stalled camera input. Changing the foreground window ends a Ctrl hold. An Alt hold can continue across the Windows switcher. If Windows accepts only part of a shortcut, HandGI retries outstanding key releases without replaying the Tab press. See [the camera-off checks and their limits](verification/2026-12-22-handgi-tilt-tab.md).

## Storage and diagnostics

XT writes `Tlachihuani.log` in `%LOCALAPPDATA%\XAIHT\Tlachihuani` for each Windows user. **Services → See log** opens it. The [rotation settings](../src/Tlachihuani.Windows/LogPaths.cs) allow 256 MiB per file, with the current user log and up to 40 older files (about 10 GiB). Service trace logs rotate at 256 MiB and retain up to four older files per log.

Since 0.38.0, each service normally writes under `%ProgramData%\XAIHT\<service>\logs`. Setup gives the service write access and the operator read access. Jobs and Remote-Controller can also use `state\logs` under their service folders. [XT’s log copier](../src/Tlachihuani.Tray/ServiceLogCopier.cs) also reads `script-logs` in the user folder. It records offsets in `log-copy.json` and can finish the immediately preceding rotated file when its creation time matches. If several rotations occur between reads, the combined log may have gaps. [TraceLog](../src/Tlachihuani.Contracts/TraceLog.cs) masks recognized secret fields and patterns.

Since 0.37.0, XT can connect to xaiht.org over outgoing HTTPS. The website connection requires no listening port or firewall rule on the PC. XT stores computer keys in `xaiht-link.json`, each protected with Windows DPAPI for the current user. Since 1.14.1, XT supports [up to eight website accounts](xaiht-link.md#several-people-on-one-pc). The [website integration guide](xaiht-link.md) describes server-side key hashing and the limits of the trusted HTTPS relay.

Diagnostic messages are logged and never executed. The separate typed prompt channel requires explicit local account approval. The RC service stores durable grants and receipts under ProgramData. Since 1.14.0, [cleanup of revoked permissions and replaced accounts](xaiht-link.md#old-connections-and-accounts) can permanently remove associated prompts, answers and schedules. The RC native pipe disables frame logging. The website acts as a trusted intermediary and does not provide end-to-end encryption or post-quantum transport.

### HandGI user files

HandGI keeps its files in `%LOCALAPPDATA%\XAIHT\Tlachihuani\HandGI` for each Windows user: `service.json` (its running process, for XT), `settings.json` (camera and start choices) and `profiles\` (taught signs). The dynamic gesture library alternates between `gestures.library.json.slot-a` and `gestures.library.json.slot-b` in the same directory. Its log goes to that user's `Tlachihuani.log` as component `handgi`. It works only on this computer and never saves or sends pictures of the user ([HandGI](handgi.md)).

Jobs and Remote-Controller have their own loopback endpoints and authorization boundaries. See [Torrenter](torrenter.md) and [Remote-Controller](remote-controller.md) for their supported operations.
