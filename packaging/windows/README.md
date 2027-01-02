# Windows packaging foundation

For a new graphical installation use the [Windows setup wizards](../setup/README.md). The scripts below maintain script-managed installations and use different ownership records.

Run `scripts/Build.ps1 -Mode Publish` from a verified visible foreground PowerShell console. This mode produces self-contained Windows x64 binaries with their own .NET runtime. For packaged installation and removal, use the release wizards.

**Independent Jobs workload.** See [the Torrenter operating guide](../../docs/torrenter.md) for first installation, updates, runtime requirements, delegated controls and verification. `Install-Jobs.ps1`, `Update-Jobs.ps1` and `Unregister-Jobs.ps1` target the separate Jobs registration. The instructions below cover the original service and tray. Agree on a test target and operator before proceeding. Use a visible elevated PowerShell console for service installation and removal and the intended user's own session for tray startup. Leave the consoles open afterward.

- Run `Install.ps1 -OperatorAccount 'MACHINE\SelectedUserOrGroup'` only for a first installation. It refuses an existing service, program folder or data folder. It copies only `Service`, `Control` and `Tray` from `artifacts\publish` to `%ProgramFiles%\XAIHT\Tlachihuani`. It creates the protected manifest `%ProgramData%\XAIHT\Tlachihuani\installation.json` and configures `NT SERVICE\Tlachihuani`, delayed automatic startup and explicit operator rights. The service remains stopped with no automatic crash restarts. If configuration fails, the script attempts to disable the newly created service and retains files for inspection.
- `Unregister.ps1` validates the installed image, requests a graceful stop through the controller, confirms the stopped state and removes only the Windows service registration. Files, data and per-user startup entries remain.
- `Set-TrayStartup.ps1` adds the owned `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` value `XAIHT.Tlachihuani`. Use `-Disable` to remove it. The script refuses conflicting values and leaves the tray and service in their current state.

After installation, run `Control\Tlachihuani.Control.exe` in the installation folder with `status`, `start`, `stop` or `restart` from the visible console. Start never installs anything. The independent `Tray\Tlachihuani.Tray.exe --show` opens the status window and XT icon. From **Exit Tray…**, choose **Hide XT and keep running** to keep services active or **End everything and exit** to request shutdown of the installed components.

The Tlamatini link is omitted from the current XT menu. If re-enabled in [TrayMenu.cs](../../src/Tlachihuani.Tray/TrayMenu.cs), it reads the optional per-user `%LOCALAPPDATA%\XAIHT\Tlachihuani\tray.json`: `{"tlamatini_url":"http://localhost:YOUR_ACTUAL_PORT/"}` with the actual port substituted. Only HTTP(S) loopback URLs without embedded credentials are accepted; with no valid URL, the restored entry is disabled. No Tlamatini source or configuration is changed by these scripts.

Next acceptance must cover virtual-account startup, operator/outsider rights, protected installation files, remote pipe rejection, Start/Stop/Restart from the tray and CLI, logon/sign-out, Explorer restart, boot behavior, partial-install recovery and registration removal. PowerShell syntax checks alone do not certify those behaviors.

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
[current integration guide](../../docs/xaiht-link.md) and [dated evidence](../../docs/verification/2026-11-23-hosted-prompts.md) before making
installation or release-acceptance claims.
