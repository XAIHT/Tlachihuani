# HandGI · Palm directions and picture noise · 27 December 2026

These measurements cover the initial fit. The [follow-up comparison](2026-12-27-handgi-palm-retraining.md)
uses the same labeled intervals and additional public controls.

The [four palm directions](../handgi.md#palm-up-and-palm-down) bring the local
checkout to 22 built-in signs. They start disabled with no action in Statics.
The camera stayed off throughout. Tests used saved media, simulated keystrokes
and isolated settings. The installed profile and release settings stayed intact.

## What was trained

The existing palm, landmark and gesture neural networks supply the observations.
Their weights are unchanged. Two small regularized logistic classifiers were
fitted offline for [palm direction](../../src/Tlachihuani.HandGI.Core/Vision/PalmDirectionEvidence.cs).
One separates a flat hand from other poses. The other distinguishes up from down.
The sign of the vertical component of the hand's normal, combined with the
direction, determines the proposed hand. The wrist, index and little finger
must give consistent orientations at the knuckles and tips. An established track
keeps its identity. A tracked crop is always read from the current picture.

Landmarks are relative to the wrist, scaled by the distance to the middle
knuckle. The 36 shape inputs and 18 direction inputs include straightness,
finger extension, thumb position, spread, depth and surface orientation.
There is no absolute screen position input. A nearly level palm viewed edge-on
uses the two surface normals and confident handedness directly. Recognition
assumes an upright camera. A single camera cannot resolve every occlusion.

The fit included repeated observations, reflections, alternate crops, grain
and labeled video segments. The minimum hand presence was 90%. The final
shape fit used 3,731 observations including 3,015 palm examples. The direction
fit used 2,904 consistent palm observations, 1,006 facing down. Both fits used
L2 regularization with C = 12 and tolerance 10⁻⁷. The shape fit weighted
negative stills 90 times and older video controls 20 times relative to a
positive. The final refit removed a depth term that changed sign under a
horizontal reflection. All remaining signed horizontal inputs are paired
with the winding. The direction score must be at least 3 in magnitude,
and a proposed side needs at least 3% support from the landmark model.
The identity tracker still arbitrates the assignment. Coefficients are
rounded to three decimal places in the implementation.
The last part of the long recording after frame 800 was excluded from the
coefficient fit but inspected during development. All results here describe
calibration and regression checks. They do not estimate accuracy on new users.

## Pictures and recordings

The 27 December photos run from 17:01:50 through 17:03:17 in capture order.
For matching timestamps use the plain file before the copy marked `(2)`.
There are 14 right palm up, 11 left palm up, 8 right palm down and 9 left
palm down examples, followed by an empty control. Some hands extend outside
the frame. Each still starts with tracking reset. Acquisition means at least
one correct reading in four consecutive copies. Steady means four correct
readings. A horizontal reflection of the input reverses the expected hand.
The application's preview mirror does not alter the input.

Two recordings contain 1,688 frames. The following inclusive, zero-based
intervals were labeled from the saved videos. Transitions outside them
are excluded from the hit counts.

| Recording | Left palm up | Left palm down | Right palm up | Right palm down |
| --- | --- | --- | --- | --- |
| 17:03:21 | 0–75 | 98–164 | 192–264 | 314–339 |
| 17:09:50 | 90–290, 890–1148 | 703–861 | 318–390, 404–444 | 458–670 |

Six other available recordings supplied 4,057 control frames. They were
16 December at 14:44:01, 15:00:06 and 15:00:25, 22 December at 09:09:46
and 09:09:59, and 27 December at 11:21:32. Earlier recordings mentioned
in historical reports were unavailable. The comparison decoded all eight
clips in order, sized each frame to 1920 × 1080 BGRA, reset tracking at
each clip boundary and checked both lanes every frame. The dedicated
[side-hand replay](2026-12-27-handgi-side-hands.md#repeating-the-checks)
also runs at 1280 × 720. Neither pass opens a camera.

## Recognition results

The first experimental detector acquired 19/42 original poses. It returned
68 correct readings and two wrong readings in 168 attempts. The final fit
acquired 30/42, with 116 correct readings and no wrong readings on the same
DirectML inputs. One intermediate fit acquired only 18/42. A hard cutoff on
apparent thumb length was rejecting hands aimed toward the lens. Matching
the runtime feature cap to the training calculation recovered those views.

| Stills | Acquired | Steady | Correct readings | Other sign | No sign |
| --- | ---: | ---: | ---: | ---: | ---: |
| DirectML original | 30/42 | 26/42 | 116/168 | 0 | 52 |
| DirectML reflected | 25/42 | 24/42 | 99/168 | 4 | 65 |
| DirectML with added noise | 27/42 | 22/42 | 101/168 | 4 | 63 |
| DirectML reflected with added noise | 26/42 | 22/42 | 96/168 | 0 | 72 |
| CPU original | 30/42 | 26/42 | 116/168 | 3 | 49 |
| CPU reflected | 25/42 | 23/42 | 98/168 | 4 | 66 |

On clean DirectML originals there were 32/44 left-up, 16/36 left-down, 39/56
right-up and 29/32 right-down matches. The reflected errors came from
one photo with a partly cropped hand. It gave three opposite-hand readings
and one tilt. The noisy originals gave four opposite-hand readings. On the
CPU three readings of a right-down pose gave a left tilted back of hand.
The empty still gave no sign. A reflected photograph goes through landmark
inference again, which can produce different joint estimates even though
the direction calculation is symmetric for exactly reflected landmarks.

| DirectML recording | Left up | Left down | Right up | Right down | Total | Tilted sign | No sign |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 17:03:21 | 76/76 | 33/67 | 47/73 | 20/26 | 176/242 | 2 | 64 |
| 17:09:50 | 326/460 | 88/159 | 87/114 | 122/213 | 623/946 | 12 | 311 |

Of 1,188 labeled frames, 799 matched, 375 had no sign and 14 gave a tilt.
No labeled frame reported a different one of the four palm directions.
No sign appeared in the 144 empty frames from frame 365 of the short clip.
The two recognition paths agreed on exclusivity in every replay.
The fully cropped or blurry pictures and left palm down remain difficult.

The baseline and refitted DirectML tracker returned identical named signs
or no sign on **both hands in 4,057/4,057 older frames**. This comparison
covers recognition only. It does not establish identical tracking coordinates,
latency or desktop actions. The before and after results also agreed on
232 readings of earlier side and tilt stills and 104 public-image readings,
including reflections. The 960-frame CPU and GPU public fixture suite
passed with no false side or horizontal palm sign.

The public controls used [MediaPipe vision fixtures](https://github.com/google-ai-edge/mediapipe/blob/master/mediapipe/tasks/testdata/vision/BUILD).
The [six earlier photos](2026-12-27-handgi-side-hands.md#compatibility-and-controls)
were supplemented by `left_hands_rotated`, `right_hands_rotated`,
`pointing_up_rotated`, `male_full_height_hands`, `portrait`, `pose`
and `cats_and_dogs` from the same public test collection. No private
picture or recording was sent out for training.

## Picture filtering

[ImpulseDenoiser](../../src/Tlachihuani.HandGI.Core/Vision/ImpulseDenoiser.cs)
samples up to 64 × 64 locations for bright or dark pixels unlike all eight
neighbors. It requires at least eight hits, at least one in 160 probes
and coverage in at least three quadrants. Only then does a reusable buffer
receive a 3 × 3 median filter. The preview and original bytes stay unchanged.
After two filtered pictures without a clear hand, the next fresh picture
goes directly to the ordinary model sampler. This recovers fine edges that
the median can remove. A clear hand or a tracking reset clears the counter.
The probe found no widespread impulse noise in the 5,745 original video
frames or the 85 original and 85 reflected stills in the full HD comparison.

| [Side-hand stress replay](2026-12-27-handgi-side-hands.md#denoising) | Acquired views | Steady views | Correct readings |
| --- | ---: | ---: | ---: |
| Earlier DirectML | 15/34 | 14/34 | 59/136 |
| Current DirectML | 21/34 | 18/34 | 80/136 |
| Earlier CPU | 13/34 | 9/34 | 48/136 |
| Current CPU | 22/34 | 18/34 | 84/136 |

Both processors kept 17/17 clean originals steady, acquired 17/17 reflections
and correctly identified 24/24 tilted controls. All 32 labeled side-hand
video frames matched. The noisy side-hand replays gave no incorrect sign.
Both processors acquired every previously acquired noisy view. Two GPU
views and one CPU view had fewer correct readings out of four than before.
Seven GPU views and thirteen CPU views had more.
Keeping the median active after every miss had lost one previously acquired
GPU photo. The unfiltered retry recovered it on the third reading.
The filter preserves alpha, row padding and shared chroma. Tests cover
BGRA, RGBA, NV12, YUY2 and grayscale, including reversed rows.

On the packed 146 × 98 BGRA synthetic fixture the sum of absolute errors
fell from 593,070 to 205,158. Outlier channels fell from 1,656 to 9.
In a 21-frame 1080p run the median time was 0.023 ms for a clean picture
and 4.830 ms when filtering. These figures exclude inference. The extra
crop searches also take time, particularly on the CPU.

## Desktop and compatibility checks

The 96 and 144 DPI checks included all four color icons, sign previews,
per-hand choices, window locks, simulated Alt and Ctrl holds, Undo and Redo,
and reopening saved settings. Last signs listed each direction once. The
layout pass covered all 22 built-ins and two taught entries. The GPU self-test
passed 18 checks including the separate synthetic personal-sign training test.
The processor passed 16 checks with training omitted. These runs do not
verify a live camera, installed shortcut delivery or simultaneous physical
use by two hands.

## Repeating the checks

Follow the [visible execution policy](../development-execution.md). Build
`tests/Tlachihuani.HandGI.Checks` in Release and use a separate test folder.
[PalmMediaChecks](../../tests/Tlachihuani.HandGI.Checks/PalmMediaChecks.cs)
accepts `--palm-replay OUTPUT DEVICE --photos` with the 43 paths above.
Use `cpu` or `gpu`. Substitute `--noise` for deterministic grain from −18 to
+18 and 4% black or white pixels. Use `--short-video` or `--long-video`
with packed BGRA on standard input and no file arguments. Supply exactly
509 or 1,179 full HD frames respectively. The checks print aggregate counts.
Private pictures, clips and landmark files are excluded from the repository.
