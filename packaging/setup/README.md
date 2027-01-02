# Windows setup

Latest version: **[1.15.0](../../docs/releases/v1.15.0.md)**, released 29 December 2026; 1.0.0 was the first official release after several pre-releases.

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

Use Windows 11 x64. [Verify the checksum](../../docs/releases/v1.15.0.md#download-checksum) of `Tlachihuani_Release_v1.15.0_Win11x64.zip` against its `.zip.sha256` file. Unpack the verified archive with **Extract All** and read `START-HERE.html`. This package carries private .NET 10 and CPython/libtorrent runtimes; clients do not need to install a runtime or SDK. Sign in as the intended operator. Open **Installer.exe**, choose **Review**, confirm version **1.15.0**, the operator and destination, and select **Install**. Approve UAC. If a different administrator supplies credentials, the operator shown in the original review remains the delegated operator.

**Show XT at Windows sign-in (all users of this PC)** is checked by default. Clear it before **Review** to skip the common Startup shortcut. Review displays your choice. After a successful interactive installation with no restart needed, the original unelevated wizard tries to open XT once. All three services remain stopped. The **Start menu and Desktop shortcuts** reopen XT. If you ran the wizard as administrator or used unattended mode, open XT from your normal Windows session. Choose **Start Services** when needed.

The package installs three Manual Windows services: the primary service, Jobs/Torrenter and Remote-Controller. **Start Services** attempts all three, plus HandGI and Flow Pills in the signed-in session. Each component is attempted even if another fails. **Stop Services** includes all five. [Remote-Controller guide](../../docs/remote-controller.md).

Since 1.14.0 Remote-Controller has checked for revoked permissions and old accounts hourly. The seven-day inactivity period starts when an account is first observed. Reinstalling with retained state can preserve an earlier observation. For earlier removal, open Tlamatini and choose **Show panel → Services… → xaiht.org → Accounts…** on an online connection. **Erase old accounts…** appears when one account is ready and another is offline without permission for that connection. Review all names before confirming. Removal affects the listed accounts' remote permissions across connections, prompts, answers and schedules on this PC. See [what is erased and when](../../docs/xaiht-link.md#old-connections-and-accounts).

Since 1.14.1, XT can keep up to eight xaiht.org connections on the same PC. Each person uses their own key in **Show panel → Services… → xaiht.org → Connect…**. Once XT identifies two keys for the same website user, the newer connection replaces the earlier one. Approve local accounts for the new key in **Accounts… → Save account access**. See [several people on one PC](../../docs/xaiht-link.md#several-people-on-one-pc).

**HandGI** runs in the signed-in session. A fresh launch attempts to start the selected or available camera. The standard profile starts with hand control paused. **Camera → Turn the camera off** stops capture. Stop HandGI before removing or reinstalling Tlachihuani.

- **Try it** shows each hand’s sign. For **Open hand**, face your palm toward the camera and point your fingers straight up. Angle your straight fingers to show a tilted palm, or turn the hand over to show a tilted back of hand. Each hand has its own two tilted signs.
- To try [palm up and palm down](../../docs/handgi.md#palm-up-and-palm-down), pause hand control and open **Try it → Last signs**. Hold either hand flat and turn the palm toward the ceiling, then the floor. Keep the wrist and fingers in view. The standard **Statics** profile enables **Right-Palm-Up Hand** for volume up, **Right-Palm-Down Hand** for volume down and **Peace and love** to toggle mute. The left palm and both thumb signs are off.
- To try [**Left-side Hand** or **Right-side Hand**](../../docs/handgi.md#side-hands), keep your fingers together and pointing up. Turn the little-finger edge toward the camera and check **Try it → Last signs**. The name follows the hand wherever it appears in the picture. Both signs start off in **Statics** and are available immediately in **Dynamics**.
- **Gestures → Statics** assigns sound, Page Up, Page Down, Alt+Tab or Ctrl+Tab to an individual sign. A Tab shortcut fires once per sign entry.
- **Gestures → Dynamics** creates one- or two-hand sequences to move, resize, close, minimize, maximize or restore a window, open Start, or send a keyboard shortcut. The **⋯** menu offers **Add preset · Close with right hand**. You can also [hold Alt or Ctrl and advance with the other hand](../../docs/handgi.md#cycle-through-applications-or-tabs). **Practice** previews actions without sending keys. Enable the gesture and turn on hand control to use it.

The [standard library](../../docs/handgi.md#gestures-on-first-use) contains eight sequences. Seven are enabled and **Move Window 2** is off. All eight use 55% sign confidence and a 25 ms lock. None assigns a Tab shortcut. Custom captures can differ. An existing library, even an empty one, takes precedence when you reinstall. Review the saved signs for gestures that use **Open hand**. A tilted palm no longer satisfies that step.

The optional per-machine Startup shortcut displays only XT at sign-in. With the option unchecked, no login shortcut is installed. The services use Manual startup under separate virtual accounts and stay stopped after reboot. Signing out/in does not stop services already started by the operator. Windows enforces service permissions separately.

## Remove and reinstall

Save work and stop active flows before removal. Start the version-matched **Uninstaller.exe**, choose **Review**, then **Uninstall**. Review can be cancelled before applying changes. Removal preparation asks the verified installed XT and HandGI processes to exit, waits for them, and can end those exact processes if they do not respond. It verifies the registered installation and executable paths while retaining process handles; an executable name or PID alone never authorizes termination. Windows Installer owns service shutdown and file removal. Native Windows removal uses the same resident-process preparation before removing files.

During Apply, the progress bar and step name come from Windows Installer. **Abort** requests rollback of installation changes; it does not restart applications that already exited during removal preparation. The window stays open while the transaction finishes or rolls back. The result describes the observed installation state and any application shutdown requests, and offers **Try again** after a problem.

Interactive Uninstaller.exe launched from the installed directory first starts a byte-verified copy in a private application-owned ProgramData folder outside user profiles. The copy uses the Windows system directory as its working directory, allowing the installed executable and its directory to be removed while the wizard remains open. After that copy exits, bounded cleanup removes only its known executable and then its empty private folder. Other locks or Windows Installer's pending operations can still require a restart; relocation is not a promise that every removal is restart-free.

Windows Installer removes registered services, its own shortcuts and packaged files. Downloads, application-generated exports, job state and account manifests are retained. Reinstall as the original operator. Windows Installed apps also provides removal if the standalone uninstaller is lost. A different-version installation or a script-managed deployment must be maintained using the tools for that installation. An in-place upgrade is not offered by these wizards.

### Moving from an earlier wizard installation to 1.15.0

This applies to every earlier 1.x release and to the pre-releases alike: the wizards never install over an existing installation. Choose **Exit Tray… → End everything and exit**, remove the old wizard installation through Windows or its original uninstaller and run the 1.15.0 installer as the same operator. Preserve the retained identities, journal and downloads. The release builder writes the distributable to `dist/Tlachihuani_Release_v1.15.0_Win11x64.zip` when its selected numeric tag is 1.15.0. Existing historical packages and tags remain unchanged.

For a legacy PowerShell installation, use its [unregister scripts](../windows/README.md) first. Disable its per-user XT startup entry. Preserve the legacy program directory and both ProgramData directories under separate backup names before a fresh wizard install. A journal in a renamed legacy folder is a backup, not an imported queue. Leave it intact.

## Failures and recovery

Installation and removal use one Windows Installer transaction, run inside the wizard's administrator helper with its own message handler (`Transaction.cs`). Errors and **Abort** request rollback of the transaction's files, services, registry values, shortcuts and product registration. If the setup window or helper disappears, Windows Installer can finish or roll back; the result must be established from its log and the checked machine state. Application shutdown during removal preparation precedes that transaction and is not undone by rollback. The protected identity folders, which Windows Installer cannot undo by itself, are covered by a write-ahead journal bound to the transaction (`TLSTAMP`): the `UndoIdentity` rollback action removes exactly the folders this transaction created, and only while they hold nothing but what setup put there; the `ForgetIdentity` commit action closes the journal once the installation is final. Identities that existed before are never removed. Identity and job data are retained separately. Never delete a job journal to retry setup.

* Each transaction writes a verbose log `%SystemRoot%\Logs\<product>-<id>.log` (the detail of `/L*v`); the wizard and its helper also write `Tlachihuani.log`. The result page gives the Windows Installer log path. Declining the Windows permission prompt produces no Windows Installer log.
* After every run the wizard checks the PC itself (product registration, program files, the three services, discovery values and new identity folders) and names any difference.
* Results are plain language: what happened, why, the state of the PC and what to do next. Windows Installer's own error follows as "Windows Installer reported: ...", and a refused safety check is quoted in its own words. A number only appears as a reference after the words.
* Review checks ownership and free space for every step before anything changes: the unpacked package, Windows Installer's own copy of it, the installed files and a working margin. A shortage names the drive, the space needed and the space to free.
* Declining the Windows permission prompt leaves the installation unchanged. If removal has already requested an application shutdown before a refusal, busy result or cancellation, its result says so; it does not describe the whole PC as unchanged. Applications that exited remain stopped.
* If the administrator helper is ended (for example in Task Manager), the window waits for Windows Installer to finish or undo its transaction, checks the PC and reports which of the two happened.

### Unattended use

`Installer.exe --unattended [--no-tray-startup]` and `Uninstaller.exe --unattended` advance through a visible wizard automatically. The unattended installer enables the sign-in shortcut unless you specify `--no-tray-startup`. It skips the immediate launch of XT. Windows still asks for administrator permission unless the caller is already elevated.

Exit codes are **0** for success, **3010** for success requiring restart, **1** for refusal or no start, **2** for failure with rollback, **3** for cancellation with rollback, **4** for a result needing attention and **87** for invalid arguments. Read the result and log for application shutdown requests. `--hold <seconds>` keeps the result visible for 0–600 seconds (default 5). For unattended removal use the release's Uninstaller.exe or Windows' own `msiexec /x`. An installed copy runs in place when unattended and may need a restart for deletion. The transaction tests use `--pause-at <step>` to wait at a Windows Installer step for Abort.

If Review reports an existing service, unexpected image, different operator, or unmanaged state, preserve it and investigate its original installation. If Windows reports another installation in progress, finish it and retry. Choose **Exit Tray… → End everything and exit** for an orderly shutdown before removal. Reboot when Windows reports pending file replacement or removal.

## Reproduce a build

For the complete release, run **`Build-Release.cmd`** from a visible Command Prompt at the repository root (or `.\Build-Release.cmd` in PowerShell). It reads the latest numeric local release tag, stamps product versions, rebuilds into fresh staging, checks the payload and writes the ZIP plus SHA-256 into **`dist/`**. The tag must be an ancestor of the current checkout; uncommitted changes in the working tree are built, and `source.json` records that they were present. It performs no Git writes or publication. See [the full command guide](../../docs/release-building.md).

The release builder selects numeric tags and ignores suffixes such as `-rc.1`. It replaces the offline guide’s `{{VERSION}}` token with the package version.

For lower-level component development:

From a verified visible foreground PowerShell console in the repository, keep the console open and run:

```powershell
.\scripts\Build.ps1 -Mode Publish
.\scripts\Build-Setup.ps1
.\scripts\Test-Setup.ps1
```

Building setup requires Windows PowerShell, 64-bit Windows, Python 3.10 or later, the .NET SDK and the Windows .NET Framework 4.x compiler. The build installs WiX 4.0.6 under `artifacts/setup-tools` on first use. Distribute only the ZIP and `.zip.sha256` that the release launcher copies into `dist/`. `Build-Setup.ps1` writes development output under `artifacts/setup/<version>/` without the release launcher's tag selection and package verification.

The archive allows six public files. Installer.exe embeds the MSI, including the [HandGI release settings](../../docs/release-building.md#handgi-release-settings). Review profiles, gestures and enabled actions before distributing a custom capture. The local build is unsigned. Authenticode signing and verification require the publisher's certificate.

`tests/integration/check_setup_zip.py <zip> <fresh-app-owned-folder> [verified MSI]` checks ZIP CRC, exact contents, extracted hashes, sizes and version, and, given the MSI, that Installer.exe embeds exactly that MSI. `check_setup_payload.py <msi> <scratch> <publish> [HandGI checks DLL]` verifies cabinet bytes against published runtimes, the startup choice, shortcuts, Manual services, registration, the packaged `Setup/HandGI.ReleaseSettings.json` bytes and, with the DLL, HandGI's first start with the camera off. Run both from the visible console.

All `Test-Setup.ps1` modes first check for Installer.exe and Uninstaller.exe under `artifacts/setup/<version>/windows-x64`. The default test opens the shipping executables visibly, checks their version labels and exercises Review and Cancel.

For an automated test of both login-startup choices, run
`tests\integration\Test-SetupStartup.ps1 -PublishDirectory <fresh-publish-directory>`
from a visible administrator PowerShell console. It uses separate QA service and
product names, installs with startup off and on through real MSI transactions,
checks Start/Desktop/login shortcuts and stopped Manual services, then removes
each installation through its Windows product registration. It preserves QA
identity state and does not touch the production installation or downloads.

* **Isolated SCM test on a developer workstation.** Run `.\scripts\Test-Setup.ps1 -Isolated` in an elevated, verified foreground PowerShell console. It builds a separately named QA package with inert test services, independent product and service IDs, paths and shortcuts. The real Windows Installer engine installs and removes that package twice. The test checks startup policy, virtual accounts, ARP fields, application discovery values and shortcuts. It opens Programs and Features for a separate visual row check, then runs the registered MSI uninstall command with services still running. It verifies removal and retained identity before reinstalling. Its protected QA state remains for inspection.
* **Full product acceptance in a disposable guest.** Run `.\scripts\Test-Setup.ps1 -WindowsSandbox` in a verified foreground console with Windows Sandbox enabled. The guest receives read-only mappings of the bundle and harness and a dedicated writable results folder. Keep the guest visible. The test installs the shipping binaries, starts the primary and Jobs services, checks the Jobs API, removes the software and reinstalls it with the retained identity. Results are under `artifacts/verification` in a separate directory for each run.

A successful workstation review or isolated SCM test does not certify production Jobs startup. Use the guest test or a clean Windows QA machine for that release gate.

* **Setup unit checks.** `tests\setup\Run-SetupUnitTests.ps1` compiles the wizard sources with `tests\setup\SetupTests.cs`, once as the Installer and once as the Uninstaller, and checks result wording, Windows Installer messages and private-copy cleanup. Fixtures use owned scratch/processes; they do not install or remove the production product.
* **Transaction checks.** `tests\desktop\SetupTransactions.ps1 -Bundle <QA package>` runs from an elevated, verified foreground console on the isolated QA package only. It installs and removes it, aborts an installation and a removal in the middle (holding Windows Installer at a step read from the previous run's log, where the progress bar must show how far Windows Installer really is), closes the setup window and ends the administrator helper mid-transaction, starts a second installation while a first one holds Windows Installer, refuses an unmanaged program folder, removes with the installed Uninstaller.exe's temporary copy and repeats install/remove cycles, checking the PC after each. Its clicks reach a button only while it is visible on screen, as one input batch, and never twice. Shoter photographs every checkpoint.

## Native Windows registration

Windows Installer owns exactly one x64 per-machine entry at `HKLM\Software\Microsoft\Windows\CurrentVersion\Uninstall\{ProductCode}`. It supplies DisplayName, DisplayVersion, Publisher, a cached XT product icon, EstimatedSize and the native `/x` UninstallString. Setup adds InstallLocation, HelpLink, URLInfoAbout and contact information through MSI properties. Modify and Repair are disabled; Uninstall remains available. The setup does not overwrite the system-owned uninstall command or create a duplicate entry.

`HKLM\Software\XAIHT\Tlachihuani` contains InstallLocation, ProductCode, Version, OperatorSID and TrayAtLogin. Those values and setup-owned shortcut markers are MSI components and disappear on removal. Protected ProgramData identities/history are separate and preserved. Start provides XT (with `--show`), the setup guide and native Uninstall. The public Desktop always provides XT with `--show`. Common Startup opens XT only when setup receives `TLTRAYSTARTUP=1`; silent MSI installation defaults to `0`. No setup or login action starts a service.

The installed directory includes the matching Uninstaller.exe and offline guide. Native Control Panel removal uses cached MSI metadata and works even if the original ZIP has been deleted. Removal preparation closes verified installed resident processes; Windows Installer stops the services and manages files in use. A restart may be required if a file remains locked. The [6 December folder-release investigation](../../docs/verification/2026-12-06-installer-folder-release.md) distinguishes source checks, recovery of the reported installation, and installer acceptance still to be completed.

References: [Windows uninstall registration](https://learn.microsoft.com/en-us/windows/win32/msi/uninstall-registry-key), [native uninstall command](https://learn.microsoft.com/en-us/windows/win32/msi/arpnomodify), [self-contained .NET deployment](https://learn.microsoft.com/en-us/dotnet/core/deploying/).
