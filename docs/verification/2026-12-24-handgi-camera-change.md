# HandGI · Camera change · 24 December 2026

The Windows checks for [Tlachihuani 1.11.1](../releases/v1.11.1.md) ran in a visible foreground console with the camera off. They close a camera object from a real window thread, the step that ended HandGI when the camera was changed. No check used a live camera.

## What failed

HandGI could end with access violation `0xc0000005` in `coreclr.dll` when another camera was chosen in **Camera** settings, or when the camera was turned off from a HandGI window. It ended while closing the camera that had been in use.

Windows' `MediaCapture` object was created on a pool thread and closed on the window's thread. Removing its `Failed` notice from the window's thread ended the process.

## What changed

| Source | Change |
|---|---|
| [CameraCapture.cs](../../src/Tlachihuani.HandGI.Core/Capture/CameraCapture.cs) | `OpenAsync` starts the camera through `Task.Run`. `DisposeAsync` hands the close to `Task.Run`, so the `Failed` notice is removed and the camera object is released on a pool thread. |

Gesture recognition, settings and saved profiles are unchanged.

## Window-thread close

A small probe creates a `MediaCapture` object without starting a camera, attaches HandGI's own `Failed` handler and asks the engine's `DisposeAsync` to close it from a real window thread. Each run is a separate process.

| Engine | Runs | Result |
|---|---:|---|
| Changed code | 12 | 12 passed. |
| Installed 1.11.0 (control) | 12 | 10 failed: 4 ended with an access violation and 6 reported a false out-of-memory error. 2 passed. |

## Regression suite

| Check | Result |
|---|---|
| Build of the changed code | Passed, exit code 0 |
| `--engine-regressions` | Passed: frame validation, inference clearing, audio shutdown, lifecycle cancellation and ownership, and verified bounded downloads |
| `--host-regressions` | Passed: the command-line run keeps a failure exit code through cleanup, and ordinary completion succeeds |

## Limits

The probe closes a camera object that was never started. A change from one live camera to another, such as from the built-in camera to an external one, was not exercised. It needs a hands-on try with the installed program.

No camera was turned on. No release package was built or installed for these checks. See [release building](../release-building.md) for package verification.
