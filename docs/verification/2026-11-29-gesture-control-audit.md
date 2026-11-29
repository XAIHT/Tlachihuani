# Gesture Control source audit · 29 November 2026

This audit uses `C:\Development\XAIHT\repo\Tlachihuani`. It preserves the existing
1.1.0 source/version changes and the pending tray lifecycle implementation. It does
not stamp versions, build installers, install services, commit or push. The source
solution is compiled for verification.

## Scope and reproduction

The review follows HandGI from the XT controls and authenticated local pipe through
camera startup, native capture, frame ownership, model inference, gesture decisions,
sound actions, profile storage, teaching and shutdown. It also checks the related
Settings/Expert windows, CLI, migration, model recovery and existing documentation.
The pinned ONNX/TFLite models and network math were reviewed and exercised rather
than rewritten on the basis of hypothetical parser failures.

A successful initial compilation retained the original `Tlachihuani.HandGI.Core.dll`.
The same 27 public-API regression cases were run against it in a separate copy of
the test bundle: **3 passed and 24 failed**. The repaired Core passed **27/27**.
These are failure cases, not a claim of 24 independent root causes. The comparison
does not replace the working source's build output.

Evidence root on Angela's machine:

`C:\Development\XAIHT\artifacts\handgi-audit-20261129`

`session.log` records foreground verification and execution. `run-1` preserves the
original-binary comparison and initial failures; `run-2` records the corrected
Gesture Control checks and the tray harness failure. Final focused tray results
are recorded separately in `tray-final-*.log`; failed earlier evidence is retained.
Each combined run has `results.json`, a log per step, and screenshots in `photos`.
Final tray captures are in `tray-photos-final`. Their whole-desktop Shoter capture
replaces the earlier DPI-virtualized crop, which did not correctly capture 96-DPI
windows on the 144-DPI desktop.

## Final verification results

| Verification | Result | Evidence |
|---|---|---|
| Final source compilation | Passed; zero warnings and errors | `final-build.log` |
| Original-binary comparison | 24/27 regression cases fail as expected | `run-1/original-binary-regressions.log` |
| Repaired gesture decisions/data/training preflight | 27/27 passed | `run-2/decision-regressions.log` |
| Capture/engine/audio/model transport | Six regression groups passed | `run-2/engine-regressions.log` |
| Host startup/switch/close and CLI exit code | Five groups passed | `run-2/host-regressions.log` |
| Visible teaching, publication, migration and closed controller | 31 assertions passed | `run-2/ui-regressions.log` |
| Local command dispatch cancellation | 4/4 passed | `run-2/control-pipe.log` |
| General component checks, including all-component startup | 22 groups passed | `run-2/components.log` |
| Real HandGI process lifecycle, camera off | 7/7 passed | `run-2/camera-off-lifecycle.log` |
| Pinned model integrity | All three models verified | `run-2/models.log` |
| Real CPU inference/training | 14 passed, two expected warnings, no failures/skips | `run-2/cpu-inference-training.log` |
| Real GPU inference/training | 16 passed, no warnings/failures/skips | `run-2/gpu-inference-training.log` |
| HandGI visible layouts | 14 views/states passed at each of 144 and 96 DPI | `run-2/handgi-layout-*.log` |
| Visible tray exit, restore and retry | Three scenario groups passed at each DPI | `tray-final-desktop.log`, `tray-final-96dpi.log` |
| Preservation and source hygiene | Version/lock hashes unchanged; Git whitespace and PowerShell parsing passed | `session.log`, `final-status.txt` |

CPU mode warns that it is a compatibility path and that its measured hand pipeline
is slower than the target frame budget. GPU execution uses the available adapter
with CPU fallback disabled for the operator check. These performance observations
belong to this machine and the synthetic test inputs, not a camera-accuracy claim.

## Confirmed defects and corrections

| Area | Confirmed behavior before correction | Correction and regression evidence |
|---|---|---|
| Gesture decisions | Nonfinite or shortened score buffers could retain a repeating action; malformed decision values or wrist coordinates could reach action logic. | Reject the frame/settings, reset smoothing and end the old action. Real decider tests use a fake volume sink to verify no subsequent action. |
| Capture buffers | Truncated frames could reuse trailing bytes from the preceding frame. Invalid strides/dimensions were accepted. | Validate layout, bounds and complete bytes before replacing the latest frame. Tests preserve the previous complete frame and exercise late shutdown wakes. |
| Camera lifecycle | Pending camera enumeration could finish after Stop; simultaneous starts and camera switches had separate paths. | Service intent cancellation and serialized engine start/stop; Settings and Expert use the same host path. Duplicate start, delayed enumeration, stop during switching and closed-controller regressions run without camera access. |
| Worker/resource lifetime | A worker that missed its join deadline could lose its tracker/slot references while still running, permitting unsafe restart. Failed camera initialization could leave acquired native resources behind. | Keep ownership after the five-second timeout; allow cleanup after that worker exits. Cleanup covers partial capture initialization and reader failures. A deliberately blocked test worker verifies retention and recovery. |
| Startup/fault state | Late preparation could mask camera failure. | Latch failure, disarm immediately, restore requested arming only after a successful current startup. Cancellation/fault tests verify that a stale start cannot re-arm. Review also caught and corrected an intermediate risk that the new teardown would erase requested arming. |
| Inference/profile handoff | No-hand observations retained previous landmarks/scores. Classifier replacement and action-map replacement were separate handoffs. | Clear observations, reject nonfinite inference, and replace weights plus mapping on the processing thread together. |
| Sign replacement/storage | A failed custom replacement at capacity disabled the original ready-made sign. Partial sample bytes, mismatched labels and null/nonfinite classifier arrays were accepted or crashed. | Replacement is validated before disabling the original. Validate complete finite samples, label alignment, required sections, weights and supported profile versions; valid round trips remain covered. |
| Training | Extreme validation fractions could consume every training example; zero holdout still removed samples. Invalid settings reached model setup. | Validate before GPU allocation; retain training examples and respect zero holdout; honor cancellation. Real CPU/GPU training and invalid-input tests both run. |
| Teaching publication | Duplicate Start, closing while starting/training, mutable active profiles and stale training results could publish unintended changes. | Train detached copies; cancel on close; reject results after edits/profile switches; save before activating. Visible teaching checks and real locked-file tests verify preserved profile identity and saved bytes. |
| Audio teardown | Enqueue versus Dispose could throw into recognition; invalid levels and failed audio mutations were not properly handled. | Idempotent close and guarded enqueue, finite-level validation, HRESULT checks and COM acquisition cleanup. Concurrent regression tests never open an audio endpoint; separate self-tests read it without mutation. |
| Model recovery | Shared `.partial` files collided and could remain after cancellation; transfers were not bounded by pinned size. | Bounded in-memory download, exact size/SHA validation, serialized publication and no shared scratch file. Tests cover concurrent, truncated, oversized, wrong-hash and cancelled transport without network use. |
| User feedback/migration/CLI | Late UI continuations could touch closed windows; teaching could show stale frames/unnamed signs; invalid legacy `LastProfile` values interrupted migration; cleanup could hide a CLI failure. | Closed/disposed guards, refreshed preview names, cleared stopped-camera preview, accurate Starting/Preparing/Running messages, safe legacy remapping and preserved failure exit codes. |

The broader visible run also exposed verification issues and one pending tray
layout issue. A locked-file replacement returns `UnauthorizedAccessException` on
this Windows setup, so the test accepts that or `IOException` while retaining its
unchanged-file assertions. The tray test's dismissal timer was installed too late
for a modal error report, and its manually pumped UI did not run the application's
normal message-loop lifecycle. It now uses a real `Application.Run(context)` for
each isolated tray lifetime, installs the observer beforehand, captures UI exceptions
and bounds modal/overall waits. Actual foreground visibility remains asserted.
The shared-font/icon theory was checked and discarded; no speculative product
resource change was made. The tray exit button needed extra width for text rounding at 96 DPI.
The blocked original test process was ended only after its executable, arguments
and creation time matched the isolated test; installed services were not touched.

## Repeat the verification

From a visible PowerShell console at the repository root:

```powershell
.\tests\desktop\GestureControlAudit.ps1
```

Use `-Output` for another application-owned evidence directory, `-SkipBuild` only
when using already compiled source, and `-Python` if Shoter's Python executable is
elsewhere. Dependencies must already be restored. The optional `-BaselineCore`
argument is specifically for an original known-defective DLL; its comparison is
expected to return failure. Ordinary runs do not need that argument.

## Coverage limits

- The visible console and windows, real camera-off HandGI process, model hash checks,
  CPU/DirectML graph execution, training and filesystem writes are real executions.
- Recognition regressions use synthetic frames/landmarks. The camera remains off;
  this is not physical-camera, lighting, gesture-accuracy or driver acceptance.
- No test changes speaker volume. Sound mutation checks use a fake sink; the
  self-test's real default-device check is read-only.
- Tray all-service tests use fake SCM backends and isolated helper processes.
  They do not certify a newly installed service or stop Angela's installed services.
- Model publication is validated and exclusive, but a power loss during its final
  write can still leave an incomplete file; subsequent pinned verification rejects it.
- Existing final data locations are not migrated. New verification/scratch folders
  are outside Windows user profiles. No Tlamatini edition is modified by this audit.
