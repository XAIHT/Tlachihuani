# HandGI · Tilted signs and Tab shortcuts · 22 December 2026

The Windows checks for [Tlachihuani 1.10.0](../releases/v1.10.0.md) ran in a visible foreground console with the camera off. The working tree included the four tilted signs, the upright rule for Open hand, and the [Alt and Ctrl holds](../handgi.md#cycle-through-applications-or-tabs). The final Release build of the checks had zero warnings and zero errors.

## Photo replay

The [photo check](../../tests/Tlachihuani.HandGI.Checks/TiltPhotoChecks.cs) read twelve 1,920 × 1,080 photographs of a right hand. Six showed its back and six showed the palm. Horizontal reflections of the same images exercised the left-hand path. Tracking restarted for each image. On each of four consecutive readings, the expected hand had to be the only one detected, Statics and Dynamics had to agree on the tilted sign, and Open hand had to fail both the start and hold checks.

| Check | Right tilted back of hand | Right tilted palm | Left tilted back of hand | Left tilted palm |
| --- | ---: | ---: | ---: | ---: |
| `--tilt-photos` on NVIDIA GeForce RTX 4070 Laptop GPU | 6/6 | 6/6 | 6/6 | 6/6 |
| `--tilt-photos-cpu` on the processor | 6/6 | 6/6 | 6/6 | 6/6 |

The first replay scored 21/24. Some tilted palms received the wrong side or lost their track. Changing the crop alone left the score unchanged. An intermediate correction reached 23/24. The final [orientation code](../../src/Tlachihuani.HandGI.Core/Vision/TiltEvidence.cs) uses thumb and knuckle depth to reconsider uncertain hand assignments only when both measurements agree. These photos helped calibrate the thresholds. The underlying neural model remained unchanged.

The separate `--tilt-checks` suite used synthetic joints for both hands and faces, landscape and portrait frames, bent or missing fingers, taught replacements and release of an upright hold. The upright rule requires four extended fingers pointing up with a mean direction within 12° of vertical. Tilt starts at 18° and extends to 100° on either side. The interval between the two ranges selects neither sign.

## Switching and release

The [session checks](../../tests/Tlachihuani.HandGI.Checks/GestureTabSessionChecks.cs) passed with saved definitions and a simulated keyboard. In `--tab-sessions`, both a single paired gesture and separate gestures produced **four Tab taps during one Alt hold**. A steady triggering hand produced no extra taps. Two different right-hand signs could advance the same selection. Releasing Alt discarded a queued tap.

The reverse arrangement held Ctrl with the right hand and tapped with the left. Changing the active window released Ctrl. The checks also covered tracking loss, pause, timeout, stalled observations, editing, practice, conflicting keys, partial delivery and shutdown.

The library and matcher accepted both modifiers for every sign available to the holding hand, including Present paired with a named sign. They rejected locks on Indifferent or Not present, two simultaneous key holders and mismatched actions. In the static decision checks, each shortcut fired once per sign entry.

## Compatibility and reruns

| Check | Recorded result |
| --- | --- |
| `--gesture-runtime-regressions`, `--decision-regressions`, `--gesture-graph-regressions`, `--gesture-library-regressions` | 59/59, 32/32, 24/24 and 12/12 passed respectively. |
| `--gesture-optional-hands` | The first run passed 24/25. Updating the old catalog assertion to 16 signs and 3 separate presence conditions gave 25/25. |
| `--tilt-ui` | At 96 and 144 DPI the editor passed sign preview, hand selection, key and window locks, Undo/Redo and save/reopen checks. |
| `--shipped-gestures` | All seven default gestures passed at 15, 24, 30 and 60 Hz. Paired and independent Alt+Tab definitions also worked alongside them. |
| `--hand-frame-regressions`, `--hand-frame-windows` | A corner check initially sampled before the 200 ms display correction. The exact-position check passed after waiting 260 ms. Both diagonal holds passed with disposable windows at 1,707 × 1,067 logical pixels and 2,560 × 1,600 physical pixels. |
| `--release-settings-package` | The first invocation lacked the expected directory layout. In an isolated layout the reader verified one profile, seven gestures, model bytes and saved overrides. The CPU self-test with training and camera disabled passed 16/16. |

The initial build lacked a reference to `GestureModifier`. Subsequent builds compiled successfully. One foreground check timed out before starting work. The later verified runs completed the affected checks, including the corrected catalog assertion.

## Limits

These are calibration and regression results on the supplied images. A separate left-hand recording, new participants, changing light and continuous motion still require live validation. The simulated keyboard checked the event sequence without switching real applications or tabs. The isolated settings check did not build or install an MSI. See [release building](../release-building.md) for package verification.
