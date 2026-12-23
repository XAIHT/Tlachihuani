# HandGI · Holds through unclear pictures and brief hand losses · 23 December 2026

The Windows checks for [Tlachihuani 1.11.0](../releases/v1.11.0.md) ran in visible foreground consoles with the camera off. They used the regression suite, a recorded resize session replayed through the real hand tracker, and a control run that proves the new checks can fail. No check used a live camera.

## What changed

| Source | Change |
| --- | --- |
| [GestureGrab.cs](../../src/Tlachihuani.HandGI/GestureGrab.cs) | A tracked hand whose picture is too unclear to start a sign pauses the hold. The window stays still and the lost-hand wait runs. Such a picture no longer counts towards a release. |
| [GestureGrab.cs](../../src/Tlachihuani.HandGI/GestureGrab.cs) | A hand that returns under a new tracking identity continues the hold when its picture is clear, it still makes the sign on the confidence that keeps a hold, and its contact lies within `ReturnReach` (0.2) of the last contact. A far or unclear hand does not take over the window. |
| [HandTracker.cs](../../src/Tlachihuani.HandGI.Core/Vision/HandTracker.cs) | A tracked hand whose close-up fails is retried from its last good position for up to six pictures and reported as missing meanwhile. A close-up that now shows the other hand, or a hand of the other side, is rejected. The two close-up scales are no longer allocated on every picture. |
| [EngineTypes.cs](../../src/Tlachihuani.HandGI.Core/Engine/EngineTypes.cs), [GestureObservationBuffer.cs](../../src/Tlachihuani.HandGI.Core/Engine/GestureObservationBuffer.cs) | One shared presence level, 0.90, decides whether a hand is clear. A tracked hand below it reaches the gesture runtime marked as unclear. |

## Regression suite

`dotnet restore --locked-mode` and the Release build of `Tlachihuani.HandGI.Checks` passed. Thirteen of fourteen check groups passed.

| Check | Result |
| --- | --- |
| `--claw-grab-regressions` | Passed, including three new checks: an unclear picture neither releases nor moves the window, a hand back under a new identity continues the hold, and a far or unclear return does not. |
| `--resize-window-replay` | Passed. 1,110 pictures in 36.91 s with one lock, four measured 10 × 10 to 2,560 × 1,600 cycles and one release. |
| `--gesture-runtime-regressions`, `--engine-regressions`, `--hand-frame-regressions`, `--tilt-checks`, `--tab-sessions`, `--sign-tuning-checks`, `--gesture-coordinator-regressions`, `--gesture-delivery-checks`, `--decision-regressions`, `--gesture-window-regressions`, `--absolute-window-lock` | Passed. |
| `--grip-point-regressions` | Failed in its own setup. See [Known failure](#known-failure). |

## Recorded session through the real tracker

A local recording of a two-hand resize session, 1,110 pictures, was decoded to raw pixels and replayed with the camera off on an NVIDIA RTX 4070 through DirectML. No camera picture was drawn on screen.

`--resize-video-noise` replayed the session in thirteen variants of light, grain and patches. All thirteen kept one lock through four resize cycles, released once at picture 1,054 or 1,056 and produced no unexpected action. The table counts the pictures in which the hold waited instead of following the hands, for the variants that also have a measurement from before the change.

| Variant | Before | 1.11.0 |
| --- | --- | --- |
| 0 | 76 | 76 |
| 4 | 101 | 94 |
| 5 | 44 | 44 |
| 6 | 53 | 53 |
| 7 | 145 | 139 |
| 10 | 174 | 167 |
| 11 | 88 | 84 |
| 12 | 115 | 110 |

Variants 1, 2, 3, 8 and 9 waited 82, 38, 49, 65 and 79 pictures in 1.11.0.

`--resize-video-live` drove a disposable window from the same session: 1,110 pictures in 36.93 s, locked at picture 9, four measured 10 × 10 to 2,560 × 1,600 cycles and released at picture 1,054.

## Control run

Each new rule was switched off in turn. The grab checks were rebuilt and run, then the source was restored and compared by SHA-256.

| Rule switched off | Result |
| --- | --- |
| A hand under a new identity continues the hold | The grab checks failed with "A hand back under a new identity did not continue the grab." |
| An unclear picture pauses the hold | The grab checks failed with "An unclear picture released or moved the grab." |

With the source restored byte for byte, the grab checks passed again.

## Known failure

`--grip-point-regressions` stops in its own setup with "Left tilted palm is a left-hand sign. Choose it for that hand." The check assigns a left-hand sign to the right hand. This release does not change that check or the rule it meets, and the check was left as it is.

## Limits

These results come from synthetic observations and one recorded session. The recording contains no hand crossing the face. It shows that the tracker retry does not disturb a normal session. The benefit while a hand crosses the face in front of a live camera still needs a hands-on try. The default lost-hand wait of 0.4 seconds is unchanged. No release package was built or installed for these checks. See [release building](../release-building.md) for package verification.
