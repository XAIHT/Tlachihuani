# Installer folder release · 6 December 2026

The reported removal left an empty installed `Tray` directory while an XT process
was still alive. Controlled recovery released that process and removed the two
verified empty product directories. The rebuilt 1.2.1 installer passed package
verification. Two fresh installation cycles exercised the corrected setup on
this machine using the isolated QA product. Times use America/Mexico_City.

## Observed failure and recovery

The visible read-only inspection found XT PID 25124 after the installed files had
gone. CIM retained its original executable path,
`C:\Program Files\XAIHT\Tlachihuani\Tray\Tlachihuani.Tray.exe`, and `--show`
arguments. Querying the held native process handle instead returned
`C:\Config.Msi\5149c01.rbf`, a Windows Installer rollback-file path. Native creation
time was `2026-12-07T03:28:57.2089086Z`; the CIM creation time differed by less than
one millisecond. Discovery by name alone, or requiring its former executable path
after removal, would not establish the retained process identity correctly.

The recovery verified that identity through its retained handle before ending
only that process. The visible job confirmed its exit and that no other process
was stopped. Initial nonrecursive directory cleanup lacked permission. At 22:49,
the elevated follow-up rechecked the remnants and removed the exact empty
`C:\Program Files\XAIHT\Tlachihuani\Tray` and
`C:\Program Files\XAIHT\Tlachihuani` directories. It did not recursively remove
application data, downloads, other directories or Windows Installer rollback
files.

The old startup code inherited its working directory. The lingering empty
directory is consistent with that directory handle being retained, but the
recovery did not read the orphan's process environment to prove its CWD directly.
The corrected startup's working-directory release was measured independently in
the owned-process checks below.

Evidence under `artifacts/setup-folder-lock/`:

- `jobs/001-readonly-lock-inspection.ps1.log`: original process and empty directory.
- `jobs/003-inspect-orphan-handle.ps1.log`: CIM/native image and creation identities.
- `jobs/004-release-msi-retained-orphan.ps1.log`: exact-process exit.
- `msi-acceptance-transcript.txt`, 22:49 run: elevated empty-directory removal.

## Source correction

Tray now sets its working directory to the Windows system directory at entry in
every mode. Relative Flow Pills filenames are resolved against the original
directory first. A tray whose overview has never been opened still creates a
hidden top-level HWND for Windows Restart Manager. A shutdown query or cancelled
shutdown keeps it running; confirmed maintenance shutdown exits its message loop
and cancels the normal restart guards. Ordinary Close and Hide keep resident work
running.

The first maintenance test exposed another defect: a direct `WM_CLOSE` is labelled
`TaskManagerClosing` by WinForms, bypassing a handler limited to `UserClosing`.
That could destroy the overview HWND while its application context remained
alive. `StatusForm` now handles ordinary `WM_CLOSE` by hiding unless explicit exit
has set `AllowExit`. The regression distinguishes process exit from loss of the
HWND, and exercises direct close before any title-bar close can mask the problem.

Removal now verifies the registered machine installation, captures only the
installed XT/HandGI executable identities and retains their process handles. It
requests maintenance shutdown, waits, and uses a bounded termination fallback on
those same handles if necessary. Both the wizard and native MSI removal perform
this preparation before file removal; Windows Installer still owns service
shutdown. The repair does not add a general permission to terminate processes
found under `Config.Msi`; recovery of this already-removed installation was a
separately verified operation.

Interactive uninstallers launched inside the installation relocate to a
byte-verified private copy in application-owned ProgramData storage outside user
profiles. The copy uses the system directory as CWD. Its cleanup waits for the
verified copy process and removes only that executable and its empty folder.
Unexpected content is retained. Unattended in-place removal still may require a
restart. Neither path promises restart-free removal when other locks remain.

Application shutdown happens before MSI rollback can protect installation
changes. Cancellation, failure or a busy installer does not restart applications
that already exited. Result wording now reports that distinction, including a
lost helper where the shutdown outcome may be unknown.

## Verification

The initial visible sweep compiled the solution and passed the setup unit suites
before reaching the direct-close regression failure. After its correction, the
visible tray-maintenance rerun passed **15/15** checks. Owned child processes
measured the system-directory CWD and allowed their former empty working
directories to be deleted while they stayed alive. Both never-shown and shown
overviews survived ordinary close; query and cancelled maintenance preserved
them; confirmed maintenance ended each process in approximately **0.08 seconds**,
without a 75-second restart-guard delay or service mutations. Camera access stayed
off. Evidence: `jobs/005-project-sweep.ps1.log`, `sweep-resume.log`, and
`tray-maintenance/tray-maintenance-result.json`.

The five mode arguments exercise the real common startup preparation and then an
isolated resident `TrayContext` with inert service dependencies. They do not run
the real Remote-Controller, Flow Pills or stop-helper mode handlers. This is
process-lifecycle coverage, not installed-service acceptance.

The first isolated MSI run passed the Installer Overview working-directory
rename/deletion check and reached a held success result. Windows PowerShell 5.1
unwrapped the single registry row, causing the harness to miscount the matching
registrations. After the array handling was corrected, the harness verified the
installed QA ProductCode, folder, uninstaller bytes and three service identities.
The external removal then exposed an installer defect. The MSI execution log
records `ProductUnregister` before `InspectRemove`. Querying the MSI registration
again from that deferred action rejected the matching product and rolled removal
back with error 1722 (transaction result 1603).

The project sweep passed 24 core lifecycle groups, 43 native error checks, 319
Remote-Controller checks, the HandGI decision, runtime, UI and background suites,
31 Python integration tests and the workspace table tests. With settings closed,
synthetic Open hand and Closed fist reports traversed the resident HandGI service
and closed a real Explorer window with Alt+F4 before cleanup. The compact display
showed recognition and the action result. A separate Chrome run established that
Practice left Chrome open and armed dispatch closed its disposable window.

Additional checks reproduced low-confidence thumb reservations and changes of
Pause or Arm during camera startup. After correcting those paths, a separate
camera-off run passed the engine and background checks and 11 preview-process
checks, including startup with a saved `StartArmed` preference. The camera stayed
off throughout. Physical-hand recognition on the operator's camera remains untested.

## Final MSI acceptance and package

The external helper checks machine MSI registration before starting removal. The
deferred MSI action checks the protected discovery record while it still exists.
It verifies the product code, version, operator and installation path before it
can close a resident. Both paths retain the verified process handles. The final
setup unit run passed 658 checks in each of the installer and uninstaller builds.

At 23:03 the corrected registered MSI had successfully removed the recovered QA
installation. Two further clean installs tested external wizard removal and
Windows' registered MSI removal with all three QA services running. Each removal
stopped the installed tray and HandGI fixtures, including a fixture that ignored
the exit request. The unrelated same-name process survived. All six identity
files retained their hashes. The QA service registrations, installed files and
directories were gone without a reboot. The external wizard still displayed its
success page when the folder rename and nonrecursive deletion probe passed.
The production installation snapshot matched before and after the campaign.

The full release builder published all six components and verified 1,787 runtime
files and all maintenance files against the MSI. The ZIP and its extracted
manifest passed verification. The published HandGI executable passed 12
process-lifecycle checks with the camera off. Isolated MSI tests used inert
service and camera fixtures. The production package is available for the
operator to install.

- Release build and verified extracted installer: `artifacts/release-builds/20261207-045754-44069e51/`
- Distribution: `dist/Tlachihuani-1.2.1-windows-x64.zip`
- ZIP SHA-256: `2910db1b2343dda59d6e51744e1929ecf6d58938d9ef402d6f799e83ceceea53`
- MSI evidence: `artifacts/setup-folder-lock/qa-recovery-20261207-050213-d928e8fc7c174810a1a597c7cfc5ae8a/fresh-acceptance/folder-release.txt`
- Camera-off package evidence: `artifacts/setup-folder-lock/packaged-camera-off/preview-lifecycle-result.txt`
