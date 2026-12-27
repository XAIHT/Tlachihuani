# HandGI · Side hands and picture noise · 27 December 2026

The local Windows checks used saved pictures, an offline recording and isolated settings.
The camera stayed off. Keyboard events were simulated. The Release configuration of the checks built with zero warnings and errors.
[Tlachihuani 1.12.0](../releases/v1.12.0.md) adds
[Left-side Hand and Right-side Hand](../handgi.md#side-hands) to the built-in signs.
Both start disabled in Statics. No installed settings or shipped gesture assignments changed.

## What counts as a side hand

The little-finger edge faces the camera. All four fingers are extended and close
together, with the combined direction within 25° of vertical. The hand can move
across the picture. The thumb direction and landmark depth identify the anatomical
hand. A confident conflicting lane blocks the sign. A clear profile excludes
Open hand, Back of the hand, tilted hands, claws and frames on that hand.

## Calibration

The earlier detector found 10 of 17 originals. The seven misses were pictures
5, 7, 9, 11, 13, 15 and 16 in the order below. They guided the search for
better crops and contrast. After recovery, the fit used the originals and
their reflections, 12 tilted controls and their reflections, and parts of
the recording. Frames 0–18 and 300–312 supplied 19 right and 13 left profiles.
Frames 175–185 and 475–482 supplied 17 clear palms. Only clear observations
with measurable finger geometry contribute to the fit.

[SideHandEvidence](../../src/Tlachihuani.HandGI.Core/Vision/SideHandEvidence.cs)
measures width across the knuckles and fingertips and the depth difference
between the index and little fingers. Both are relative to the distance from
the wrist to the middle knuckle. Extension is the smallest ratio of wrist-to-tip
distance to wrist-to-middle-joint distance across the four fingers.

The replay searches for the widest separation between profiles and controls
across weights for depth, extension and thumb offset. Both processors selected
the same score, `width − 0.5 × depth + (1.33 − extension)`. Thumb direction
still determines the hand separately. The midpoints round to **0.33**.

| Processor | Highest profile score | Lowest control score | Midpoint |
| --- | ---: | ---: | ---: |
| DirectML | 0.2837 | 0.3751 | 0.3294 |
| CPU | 0.2808 | 0.3745 | 0.3277 |

Each run used 161 profile and 113 control readings, including repeated views.
These are calibration results from one person. They do not estimate accuracy
on unseen hands. The neural network weights did not change.

The crop search tested the seven misses at different scales and offsets.
For the bright, blurred fifth picture, an offline search varied crop geometry
and RGB contrast. The two resulting highlight views use a gain of 1.8 and
RGB offsets of −1.06, −0.97 and −0.82, clipped to the model's input range.
At runtime all crop locations are relative to a palm detection. Regular
tracking uses unit gain and zero offsets. The extra attempts can take longer
on the CPU, particularly when first finding a hand.

## Replay results

Every still starts with tracking reset. Acquisition means at least one correct sign
in four identical frames. Steady means all four. Mirrored views reverse the expected
hand. All originals matched on the first frame and remained correct.
Some reflections needed another frame. No side-hand still yielded a wrong sign.

| Input | DirectML · RTX 4070 Laptop GPU | CPU |
| --- | ---: | ---: |
| Side-hand originals acquired before recalibration | 10/17 | 10/17 |
| Side-hand originals acquired and steady after recalibration | 17/17 | 17/17 |
| Matching readings of originals | 68/68 | 68/68 |
| Horizontal reflections acquired before recalibration | 8/17 | 8/17 |
| Horizontal reflections acquired after recalibration | 17/17 | 17/17 |
| Reflections steady across all four frames | 10/17 | 10/17 |
| Matching readings of reflections | 59/68 | 59/68 |
| Tilted palm and back controls correctly named, including reflections | 24/24 | 24/24 |
| Correct hand in the labeled video profiles used for calibration | 32/32 | 32/32 |
| Video frames reporting Right-side Hand | 40 | 38 |
| Video frames reporting Left-side Hand | 40 | 49 |
| Longest continuous run on one track, right / left | 22 / 20 | 22 / 20 |
| Selected palm-facing frames reporting Open hand | 35/42 | 35/42 |

The 552-frame recording includes turns, motion blur, hand changes and empty
pictures. The video counts describe detections only. There
were no side calls for the opposite hand, during the 42 palm-facing frames
(175–200 and 475–490, zero-based), or from frame 535 to the end. Frame 275
separates the right and left portions. A partly hidden thumb, cropped fingers,
fast movement or low presence can still cause misses. The replay did not
exercise a live camera or simultaneous physical use of both side signs.

## Denoising

The model sampler combines samples in the current picture. A soft trim reduces
isolated bright and dark pixels. Fine sampling uses 4 × 4 interpolated points
for the palm and 3 × 3 for landmarks. Light sampling uses 4 × 4 and 2 × 2
individual pixels. During acquisition a weak proposal can trigger a second
look at different scales, angles and offsets relative to the detected palm.
For bright, blurred pictures with only a small part of the hand detected,
one pair of crops also boosts contrast. An inconclusive search can trigger
a reflected search on the next frame. Handedness is converted back to the
original image. A small, weak detection on the fingertips of a clear profile
cannot claim the other hand. A separate wrist or an established second track
remains eligible. A tracked profile can be checked at its last clear position
with new pixels. A hand below 90% presence cannot start a named sign or
supply a training sample.

The stress test adds deterministic grain from −18 to +18 and replaces 4% of
pixels with black or white in memory. The same 34 views were used for each run.

| Stress replay | Acquired views | Steady views | Matching frames |
| --- | ---: | ---: | ---: |
| Initial side-hand implementation on DirectML | 3/34 | 2/34 | 10/136 |
| Before recalibration on DirectML | 12/34 | 12/34 | 48/136 |
| After recalibration on DirectML | 15/34 | 14/34 | 59/136 |
| Before recalibration on CPU | 10/34 | 8/34 | 38/136 |
| After recalibration on CPU | 13/34 | 9/34 | 48/136 |

The comparison includes changes to sampling and tracking retries together.
Heavy noise still caused many misses. In both final runs the remaining
side-hand readings returned no sign. None of the 24 noisy tilted control
views triggered a side sign.
The sampler self-test checked bright and dark impulses, flat color, grain and
balanced edges. Across 13 pixel layouts and two transforms, 25,681 comparisons
agreed with the CPU reference within 0.0000052. It skipped 5,519 exact
rounding boundaries.

## Compatibility and controls

- [MediaPipe test photographs](https://github.com/google-ai-edge/mediapipe/tree/master/mediapipe/tasks/testdata/vision)
  provided additional hands for regression checks. The six files were
  `thumb_up.jpg`, `fist.jpg`, `victory.jpg`, `pointing_up.jpg`,
  `left_hands.jpg` and `right_hands.jpg`. The last two show the backs of the hands.
  The 960 CPU and DirectML replay frames included reflections, crops, pairs,
  an unsupported sign and empty pictures. No side hands fired in this set.
- The editor checks at 96 and 144 DPI covered hand-specific icons, sign previews,
  normal window locks, modifier choices, undo, redo and reopening saved changes.
  Last signs listed each side hand once. Simulated Alt and Ctrl sessions kept the
  modifier down across two Tab presses, released on a palm turn and logged the names.
- All 18 DirectML self-tests passed, including the general training test with
  synthetic examples. The CPU run passed 16 checks with training omitted.
- Synthetic checks covered transitions to the 16 other signs, 768 jittered
  negative examples and duplicate fingertip detections. They rejected wrong
  lanes, weak presence, curled or inclined fingers, the opposite edge, invalid
  coordinates and an ambiguous thumb.
  The shipped configuration and old profile checks used copies.

## Repeating the checks

Build `tests/Tlachihuani.HandGI.Checks` in Release. Follow the
[visible execution policy](../development-execution.md) and use an isolated test folder.
[SideMediaChecks](../../tests/Tlachihuani.HandGI.Checks/SideMediaChecks.cs) takes
`--side-replay OUTPUT DEVICE INPUT` followed by the 17 profile paths and 12
tilted control paths in chronological order. DEVICE is `cpu` or `gpu`.
Use `--noise` as INPUT for the stress pass. For the clean pass, decode the
27 December 11:21:32 MP4 in presentation order to headerless 1280 × 720 BGRA,
one packed frame after another. The run used PyAV with no frame skipping.
The 11:19:12–11:19:20 stills are the nine left examples. The 11:19:22–11:19:28
stills are the eight right examples. For each duplicate timestamp, pass the
plain filename before the copy marked `(2)`. The controls are the 22 December
16:29:23–16:30:19 series. No private media is included in the repository.

The other checks use `--tilt-checks`, `--tilt-photos`, `--tilt-photos-cpu`,
`--real-hand-replay`, `--tab-sessions`, `--ui-regressions` and `--tilt-ui`,
plus the app's camera-free `selftest` and gesture regression suites.
