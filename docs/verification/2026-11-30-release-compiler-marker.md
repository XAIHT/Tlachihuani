# Release compiler-marker repair · 30 November 2026

Version: **1.2.0**. This repair concerns the Windows release checks and the
builder's own trace location; it does not change the production flow compiler.

## Confirmed failure

Angela's `Build-Release.cmd` completed compilation but failed during the Flow
Pills parent-exit check. `CompilerLifetimeChecks.Observe` read `compiler.pid`
after its name appeared but before its writer released the file. Windows raised
an `IOException` sharing violation, which aborted the checks and prevented ZIP
publication. File existence alone was not a readiness signal.

A regression deliberately held the marker open with `FileShare.None`. Against
the original observer it reproduced the same exception, without relying on
timing or an antivirus assumption.

## Repair

- Fixture processes write their complete PID and UTC start-time identity to a
  unique file in the same directory, close it, then rename it into place.
- The observer retries sharing/lock errors, missing-file races and incomplete
  JSON within a deadline. Other I/O errors still fail. A timeout names the marker
  and retains the last read exception.
- The observer retains the process handle before checking start time and the
  test executable. A stale marker cannot authorize termination of another process.
- Cleanup waits for owned child processes to exit and tolerates an exit that
  races with cleanup. Tests never terminate processes by image name.
- `Build-Release.ps1` sets `TLACHIHUANI_USER_DIR` to
  `artifacts/release-cache/user-state` before tracing starts, and restores the
  previous environment value afterward. Developer build logs and test state
  therefore stay in the checkout instead of AppData.

## Visible verification

Evidence is retained locally under
`artifacts/verification/compiler-marker-20261130/` (not packaged for users).

| Check | Result |
| --- | --- |
| Original observer with an exclusively locked marker | Reproduced the reported sharing-violation failure |
| Release compilation of the repaired checks | Passed; zero warnings and errors |
| Five marker regressions | Passed: released lock, persistent lock, malformed identity, missing marker, stale start time |
| Ten consecutive complete compiler-lifetime runs | Passed all twelve checks per run, including parent-exit cleanup |
| Real Python compiler and harmless Starter | Passed with spaces and accented characters in paths |
| Independent source review | No blocker found |
| Complete `Build-Release.cmd` | Passed: 24 native check groups and 319/319 Remote-Controller checks |
| Installer payload | Passed: 1,787 runtime files and maintenance files checked byte-for-byte; MSI registration properties verified |
| Public ZIP | Passed: CRC, exact contents, extraction, versions, file sizes and SHA-256 checks |

The first full release retry passed the native and Remote-Controller check
stages (319/319 RC checks), then stopped because another window was in front at
the packaging visibility gate. That is separate from the repaired marker
failure; the gate was not disabled. Its log is retained as
`complete-release-foreground-paused.log`.

The subsequent complete build finished on 30 November 2026 at 17:57 Mexico City
time (23:57 UTC), with exit code 0. Its complete log is retained under
`artifacts/release-builds/20261130-235422-6e41d7f1/build.log`; the verification
folder also contains `complete-release.log` and `release-result.json`.

Generated file: `dist/Tlachihuani-1.2.0-windows-x64.zip`, **213,655,783 bytes**.
The independently calculated digest matches its `.zip.sha256` companion:

```text
f16a5c9aab59688cfa9a4fe84e9a792e9ba58431f62a845e94cbb15ad58b828e
```

This verification does not certify installation, reboot behavior or physical
phone acceptance. No services were installed and no commits were created.
