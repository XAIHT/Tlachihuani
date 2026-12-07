# HandGI startup and XT exit · 5 December 2026

Ángela reported that **Start Services** failed immediately after installation,
followed by an inability to exit XT normally. The attached report identifies XT
`1.2.0+d90d0b0c82c908176368ea504a03aa3e1d17c201` and a
`Win32Exception` whose native error is **0**, displayed as “The operation completed
successfully.” The main service, Jobs/Torrenter and Remote-Controller were healthy
in that report; the failed path was HandGI's recorded-process check.

## Cause and correction

`HandGIEndpoint.IsRunning()` reads HandGI's saved process record and calls
`ProcessIdentity.Open()` in `src/Tlachihuani.Windows/LocalPipe.cs`. When the recorded
process no longer exists, `OpenProcess` reports Windows error **87**. The existing
identity verifier treats that result as absent without acting on another process.

The line-tracing weaver inserted `TraceLog.Step` between the native call and
`Marshal.GetLastWin32Error()`. Logging's native operations replaced the thread's
cached error with **0**. The identity verifier therefore received an unexpected
error instead of recognizing the stale record. This blocked both starting HandGI
and confirming that user-session processes had stopped during XT exit. Keeping XT
open after an unverified shutdown was the intended behavior; the underlying
identity error was wrong.

The correction is confined to `TraceLog.cs` and `TraceLog.Passes.cs` in
`Tlachihuani.Contracts`. A small allocation-free scope saves and restores
`Marshal.GetLastPInvokeError()` around injected method entry, statement and exit
tracing, writer/pass operations, exception callbacks and first-use initialization.
Callbacks preserve the error before reflection or message formatting begins.
Current native-error consumers use the managed cached error; no direct native
`GetLastError` consumer was found in the product source.

Tracing remains enabled. The fix preserves the original failure instead of
swallowing exceptions, ignoring access denial, weakening process identity checks,
or deleting process records to make the symptom disappear. Source version **1.2.0**
is retained; this repair does not bump versions or change gesture recognition.

## Visible, camera-off verification

Evidence is under `artifacts/handgi-startup-repair/`. Development builds and checks
ran through the verified foreground console. All process fixtures and scratch
folders were outside Windows user profiles. No test opened the camera or changed
an installed service or installed process record.

| Check | Result and evidence |
|---|---|
| Corrected tracing and native process errors | **43 passed, 0 failed**; `final-native-errors/trace-native-errors.txt` |
| Installed baseline in a copied test bundle | **14 passed, 29 failed**, as expected; `final-baseline-native-errors/trace-native-errors.txt` |
| Stale HandGI and Flow Pills records during startup/exit | **8 passed**; `final-tray-stale-records/stale-record-result.json` |
| General lifecycle and process-ownership regressions | **23 passed**; `jobs/006-complete-verification.ps1.log` |
| Actual staged HandGI lifecycle with camera off | **7 passed**; the same job log |
| Visible XT exit dialog | Cancel, Hide, End everything, cancel-start and failure/retry passed; the same job log |
| Final source verification summary | `final-regressions.txt` |

The baseline bundle used the installed `Tlachihuani.Contracts.dll` and
`Tlachihuani.Windows.dll`, with the same test executable. It reproduced native
error **87 → 0** and the same stale-record exception reported by Ángela. It also
reproduced a first-use error overwrite **87 → 203** during logger initialization.
The corrected bundle retained the original errors. A first-chance exception test
uses a message getter that deliberately changes the cached error, proving that
the callback restores it before returning.

Stale-record tests cover normal and forced user-process shutdown without launching
or terminating any process. The separate real HandGI lifecycle uses an isolated
staged application: verified identity and pipe, second-launch handoff, named
settings pages, camera enumeration without capture, normal stop, forced stop and
record removal. These results do not certify recognition with live hands.

The visible exit checks also confirm that a genuine shutdown failure retains XT,
shows the report and permits retry. The repair does not turn a failed shutdown
into a false success.

## Binary identity

`Tlachihuani.Contracts.dll` SHA-256:

- Installed baseline:
  `1394F7FC1B0925D144377C356AC09E996E92ACD1B994F3386F2FD0C30B877812`.
- Tested correction:
  `85E1CA83CC92A9EE92163922C580EEF3AD7D12B7964C9CDC6D679D7FDC25937F`.

The tested hash is also retained in `tested-contracts-sha256.txt`. Native tracing
regressions are available through `Tlachihuani.Checks.exe --trace-native-errors
<output>`, and stale-record regressions through `--tray-stale-records <output>`.
Run them in a verified visible console with output outside Windows user profiles.

## Installed repair status

The six installed `Tlachihuani.Contracts.dll` copies were repaired in place on
5 December (03:49 UTC on 6 December), retaining version **1.2.0**. Each installed
hash matches the tested correction above. Original DLLs and their security
descriptors are retained under
`installed-repair-20261206-034924-330f68c2/`; its `receipt.json` confirms all six
replacements and exact original owner, group and access permissions. The repair
did not alter settings, process records, registry entries or the Windows Installer
cache. All services remained stopped and no camera was started by replacement.

Two earlier attempts are retained in the evidence directory: an empty backup-path
binding in Windows PowerShell stopped the first before any replacement, and an
owner/group difference caused the second to restore the one replaced DLL. The
successful attempt uses explicit replacement backup paths and reapplies the
original security descriptor before verification.

### Installed startup acceptance

The actual executable under `C:\Program Files\XAIHT\Tlachihuani\HandGI` passed
the seven camera-off lifecycle checks. An artifact-only reflection host then loaded
the actual installed Tray, Contracts, Windows, Client and FlowPills assemblies,
recording their paths and hashes. It invoked the installed
`TrayServices.StartAsync` with the normal installed settings and real SCM services;
no fake service delegates were used. The primary service reported healthy,
Torrenter's authenticated provider and HTTP health checks passed, and
Remote-Controller reported a ready listener.

To keep the camera off, installed HandGI was prelaunched with
`--service --camera-off --show signs`. The empty installed Flow Pills window was
also prelaunched. Their verified process identities remained unchanged through
Start Services, and HandGI's status was `camera_off` both before and afterward.
This checks actual installed startup while preserving the camera-off requirement;
it is not a live-camera or gesture-recognition test. Evidence:
`installed-start-result.json` and `installed-verification.log`.

### Installed tray exit acceptance

The installed Service overview visibly showed the healthy primary service and
ready Torrenter API. The desktop tool could capture that overview but could not
select it reliably while several processes shared the same executable path.
After the empty Flow Pills window was closed, Ángela clicked **Exit tray → End
everything and exit** in the real installed XT window. The visible observer
retained the launched process handles and confirmed XT exited with code **0**,
HandGI ended, Flow Pills remained closed, and all three SCM services were
**Stopped**. The camera stayed off. Evidence:
`installed-lifecycle-result.json`, completed at 21:57:52 local time on 5 December.
This establishes actual installed shutdown, separately from the simulated-service
exit regression checks above. The application and services were left stopped;
development consoles remain open.

### Corrected installer

`dist/Tlachihuani-1.2.0-windows-x64.zip` now contains the corrected package.
Its SHA-256 is
`7088CBA6AE487E0598556D8B59800086BE0C6C712213A7ED5012CF6E41673FC3`.
The package derives from the exact frozen build used by the failed installation:
six Contracts DLLs changed, and the other **1,817 runtime files** were verified
byte-identical. MSI cabinet/registration and ZIP validation passed. The original
ZIP and checksum are retained under
`dist-promotion-20261206-035438-62e483be/original-dist/`; the promotion receipt
confirms unrelated files in `dist` were preserved.

The installed repair is an in-place binary correction, not an MSI reinstallation.
The old Windows Installer cache was not altered. Use the corrected package for
future installations; reinstalling or repairing from the older package can
restore the defective DLL. No commit, tag or publication was made.
