# Windows setup

Latest version: **[1.2.1](../../docs/releases/v1.2.1.md)**, released 6 December 2026; 1.0.0 was the first official release after several pre-releases.

The two x64 Windows wizards use Tlamatini's dark setup palette, Segoe UI and the original XT icon. Their title and version label use the compiled assembly version sourced from the project's `Directory.Build.props`. Installer.exe contains a compressed Windows Installer package. Uninstaller.exe targets the corresponding registered product. Neither needs the source tree at runtime.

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
installation or release-acceptance claims. This pass changes documentation only;
existing version identifiers and installed services remain unchanged.

## Install and operate

Use Windows 11 x64. Extract the matching `Tlachihuani-1.2.1-windows-x64.zip` with **Extract All** and read `START-HERE.html`. This package carries private .NET 10 and CPython/libtorrent runtimes; clients do not need to install a runtime or SDK. Sign in as the intended operator. Open **Installer.exe**, choose **Review**, confirm version **1.2.1**, the operator and destination, and select **Install**. Approve UAC. If a different administrator supplies credentials, the operator shown in the original review remains the delegated operator.

Before Review, choose **Show XT at Windows sign-in (all users of this PC)** or leave it unchecked. Review displays that choice. After **Installation complete**, the original unelevated wizard opens the gray tray icon once; all installed services remain stopped. **Start menu and Desktop shortcuts** always reopen XT. If the entire wizard was launched as administrator, use either shortcut from your normal Desktop session. Choose **Start Services** in XT when needed.

The current packaging source adds `RCServer` and the independent **Remote-Controller**
service, alongside the original service and Jobs. It is Manual/stopped. The user's explicit
Start Services attempts all components, including RC; Stop Services includes it too.
See [its implementation boundary](../../docs/remote-controller.md);
the source change does not certify an already distributed or installed package.

The package also carries **HandGI** (`HandGI/`, with its three models). It is a
per-user program, not a Windows service: Start Services always attempts it, preserving
camera and pause choices, and Stop Services ends it. Installing or repairing stops
with a message while an installed HandGI is running. See [HandGI](../../docs/handgi.md).

The optional per-machine Startup shortcut displays only XT at sign-in. With the option unchecked, no login shortcut is installed. The services use Manual startup under separate virtual accounts and stay stopped after reboot. Signing out/in does not stop services already started by the operator. Windows enforces service permissions separately.

## Remove and reinstall

Stop all services from XT. Exit the tray in every active Windows session. Start the version-matched **Uninstaller.exe**, choose **Review**, then **Uninstall**. Review can be cancelled before applying changes. During Apply, the progress bar and the step name come from Windows Installer itself, and **Abort** (after a confirmation) stops the transaction and undoes every change; the window does not close while work is running. The result page says what happened, why, the checked state of the PC and what to do next, and offers **Try again** after any problem. Started from the installed folder, Uninstaller.exe first runs from a verified temporary copy, so every installed file, Uninstaller.exe included, is removed without a restart; the copy deletes itself afterwards.

Windows Installer removes registered services, its own shortcuts and packaged files. Downloads, application-generated exports, job state and account manifests are retained. Reinstall as the original operator. Windows Installed apps also provides removal if the standalone uninstaller is lost. A different-version installation or a script-managed deployment must be maintained using the tools for that installation. An in-place upgrade is not offered by these wizards.

### Moving from an earlier wizard installation to 1.2.1

This applies to every earlier 1.x release and to the pre-releases alike: the wizards never install over an existing installation. Stop Services, exit XT, remove the old wizard installation through Windows or its original uninstaller and run the 1.2.1 installer as the same operator. Preserve the retained identities, journal and downloads. The release builder writes the distributable to `dist/Tlachihuani-1.2.1-windows-x64.zip` when its selected numeric tag is 1.2.1. Existing historical packages and tags remain unchanged.

For a legacy PowerShell installation, use its [unregister scripts](../windows/README.md) first. Disable its per-user XT startup entry. Preserve the legacy program directory and both ProgramData directories under separate backup names before a fresh wizard install. A journal in a renamed legacy folder is a backup, not an imported queue. Leave it intact.

## Failures and recovery

Installation and removal are one Windows Installer transaction, run inside the wizard's administrator helper with its own message handler (`Transaction.cs`). Any error, **Abort**, or the setup window disappearing makes Windows Installer roll everything back: files, services, registry values, shortcuts and the product registration. The protected identity folders, which Windows Installer cannot undo by itself, are covered by a write-ahead journal bound to the transaction (`TLSTAMP`): the `UndoIdentity` rollback action removes exactly the folders this transaction created, and only while they hold nothing but what setup put there; the `ForgetIdentity` commit action closes the journal once the installation is final. Identities that existed before are never removed. Identity and job data are retained separately. Never delete a job journal to retry setup.

* Each transaction writes a verbose log `%SystemRoot%\Logs\<product>-<id>.log` (the detail of `/L*v`); the wizard and its helper also write `Tlachihuani.log`. The result page gives the Windows Installer log path. Declining the Windows permission prompt produces no Windows Installer log.
* After every run the wizard checks the PC itself (product registration, program files, the three services, discovery values and new identity folders) and names any difference.
* Results are plain language: what happened, why, the state of the PC and what to do next. Windows Installer's own error follows as "Windows Installer reported: ...", and a refused safety check is quoted in its own words. A number only appears as a reference after the words.
* Review checks ownership and free space for every step before anything changes: the unpacked package, Windows Installer's own copy of it, the installed files and a working margin. A shortage names the drive, the space needed and the space to free.
* Declining the Windows permission prompt, another installation running (setup waits up to two minutes for it) or a refused check end with "Nothing was changed on this PC."
* If the administrator helper is ended (for example in Task Manager), the window waits for Windows Installer to finish or undo its transaction, checks the PC and reports which of the two happened.

### Unattended use

`Installer.exe --unattended [--no-tray-startup]` and `Uninstaller.exe --unattended` go through the pages by themselves in a visible window and exit with: **0** done, **3010** done and a restart completes it, **1** refused or not started (nothing changed), **2** failed and everything undone, **3** aborted and everything undone, **4** needs attention (the check found differences), **87** unknown option. `--hold <seconds>` keeps the result on screen (default 5). Windows still asks for administrator permission unless the caller is already elevated. For unattended removal use the release's Uninstaller.exe or Windows' own `msiexec /x`: the copy inside the installed folder runs in place when unattended, so Windows may need a restart to delete it. `--pause-at <step>` exists for the transaction tests only: the helper waits at that Windows Installer step until Abort.

If Review reports an existing service, unexpected image, different operator, or unmanaged state, preserve it and investigate its original installation. If Windows reports another installation in progress, finish it and retry. Stop Services and exit XT before removal. Reboot when Windows reports pending file replacement or removal.

## Reproduce a build

For the complete release, run **`Build-Release.cmd`** from a visible Command Prompt at the repository root (or `.\Build-Release.cmd` in PowerShell). It reads the latest numeric local release tag, stamps product versions, rebuilds into fresh staging, checks the payload and writes the ZIP plus SHA-256 into **`dist/`**. It performs no Git writes or publication. See [the full command guide](../../docs/release-building.md).

The latest version is 1.2.1, released 6 December 2026; 1.0.0 was the first official release. The existing builder
selects numeric tags and ignores suffixes such as `-rc.1`; the offline guide's
`{{VERSION}}` is replaced from the actual package version. The documentation
update did not regenerate installers or certify their acceptance.

For lower-level component development:

From a verified visible foreground PowerShell console in the repository, keep the console open and run:

```powershell
.\scripts\Build.ps1 -Mode Publish
.\scripts\Build-Setup.ps1
.\scripts\Test-Setup.ps1
```

Building setup requires Windows PowerShell, 64-bit Windows, Python 3, the .NET SDK and the Windows .NET Framework 4.x compiler. The build installs WiX 4.0.6 under `artifacts/setup-tools` on first use. Distribute `artifacts/setup/<version>/Tlachihuani-<version>-windows-x64.zip` and its `.sha256`. The archive contains an allowlist of six public files; it never archives the checkout, credentials or application state. The local build is unsigned. Authenticode signing and verification with the publisher's own certificate are release steps.

`tests/integration/check_setup_zip.py <zip> <fresh-app-owned-folder>` checks ZIP CRC, exact contents, extracted file hashes, sizes and version. `check_setup_payload.py` verifies cabinet bytes against published runtimes. Run both from the visible console.

The default test opens the shipping executables visibly, checks their version labels and exercises Review and Cancel.

For an automated test of both login-startup choices, run
`tests\integration\Test-SetupStartup.ps1 -PublishDirectory <fresh-publish-directory>`
from a visible administrator PowerShell console. It uses separate QA service and
product names, installs with startup off and on through real MSI transactions,
checks Start/Desktop/login shortcuts and stopped Manual services, then removes
each installation through its Windows product registration. It preserves QA
identity state and does not touch the production installation or downloads.

* **Isolated SCM test on a developer workstation.** Run `.\scripts\Test-Setup.ps1 -Isolated` in an elevated, verified foreground PowerShell console. It builds a separately named QA package with inert test services, independent product and service IDs, paths and shortcuts. The real Windows Installer engine installs and removes that package twice. The test checks startup policy, virtual accounts, ARP fields, application discovery values and shortcuts. It opens Programs and Features for a separate visual row check, then runs the registered MSI uninstall command with services still running. It verifies removal and retained identity before reinstalling. Its protected QA state remains for inspection.
* **Full product acceptance in a disposable guest.** Run `.\scripts\Test-Setup.ps1 -WindowsSandbox` in a verified foreground console with Windows Sandbox enabled. The guest receives read-only mappings of the bundle and harness and a dedicated writable results folder. Keep the guest visible. The test installs the shipping binaries, starts both services, checks the Jobs API, removes the software and reinstalls it with the retained identity. Results are under `artifacts/verification` in a separate directory for each run.

A successful workstation review or isolated SCM test does not certify production Jobs startup. Use the guest test or a clean Windows QA machine for that release gate.

* **Setup unit checks.** `tests\setup\Run-SetupUnitTests.ps1` compiles the wizard sources with `tests\setup\SetupTests.cs`, once as the Installer and once as the Uninstaller, and checks the words for every result and the reading of Windows Installer's progress, step, cancel and error messages. It changes nothing on the PC.
* **Transaction checks.** `tests\desktop\SetupTransactions.ps1 -Bundle <QA package>` runs from an elevated, verified foreground console on the isolated QA package only. It installs and removes it, aborts an installation and a removal in the middle (holding Windows Installer at a step read from the previous run's log, where the progress bar must show how far Windows Installer really is), closes the setup window and ends the administrator helper mid-transaction, starts a second installation while a first one holds Windows Installer, refuses an unmanaged program folder, removes with the installed Uninstaller.exe's temporary copy and repeats install/remove cycles, checking the PC after each. Its clicks reach a button only while it is visible on screen, as one input batch, and never twice. Shoter photographs every checkpoint.

## Native Windows registration

Windows Installer owns exactly one x64 per-machine entry at `HKLM\Software\Microsoft\Windows\CurrentVersion\Uninstall\{ProductCode}`. It supplies DisplayName, DisplayVersion, Publisher, a cached XT product icon, EstimatedSize and the native `/x` UninstallString. Setup adds InstallLocation, HelpLink, URLInfoAbout and contact information through MSI properties. Modify and Repair are disabled; Uninstall remains available. The setup does not overwrite the system-owned uninstall command or create a duplicate entry.

`HKLM\Software\XAIHT\Tlachihuani` contains InstallLocation, Version, OperatorSID and TrayAtLogin. Those values and setup-owned shortcut markers are MSI components and disappear on removal. Protected ProgramData identities/history are separate and preserved. Start provides XT (with `--show`), the setup guide and native Uninstall. The public Desktop always provides XT with `--show`. Common Startup opens XT only when setup receives `TLTRAYSTARTUP=1`; silent MSI installation defaults to `0`. No setup or login action starts a service.

The installed directory includes the matching Uninstaller.exe and offline guide. Native Control Panel removal uses cached MSI metadata and works even if the original ZIP has been deleted. Windows Installer stops the services and manages files in use; close XT before removing for an orderly shutdown. A restart may be required if a file remains locked.

References: [Windows uninstall registration](https://learn.microsoft.com/en-us/windows/win32/msi/uninstall-registry-key), [native uninstall command](https://learn.microsoft.com/en-us/windows/win32/msi/arpnomodify), [self-contained .NET deployment](https://learn.microsoft.com/en-us/dotnet/core/deploying/).
