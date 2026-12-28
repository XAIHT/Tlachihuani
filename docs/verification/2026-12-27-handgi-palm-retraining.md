# HandGI palm retraining · 27 December 2026

This local comparison uses the [first palm fit](2026-12-27-handgi-palm-directions.md)
as its baseline. The camera was off. The same 43 stills, two palm recordings
and six older recordings were replayed with isolated settings. No private
media was sent to an external service. Images and per-frame landmarks are
excluded from the checkout.

## What changed

- [HandTracker](../../src/Tlachihuani.HandGI.Core/Vision/HandTracker.cs)
  tries a closer detector view and quarter turns on difficult acquisitions.
  The view changes only the detector's sampling coordinates. Landmark
  positions still refer to the original picture. Extra acquisition views
  require all 21 points inside the picture and a weak competing ready sign.
- Extra tracking attempts are limited to the same track that recently
  showed a horizontal palm. Six inconclusive pictures exhaust that budget.
  A missing hand, changed identity or competing clear pose clears it.
  Each attempt reads fresh pixels. With both tracks present, a new retry
  needs the landmark model to agree with the anatomical side before
  the geometry can refine it. A named palm still needs 90% hand presence.
- [ImpulseDenoiser](../../src/Tlachihuani.HandGI.Core/Vision/ImpulseDenoiser.cs)
  keeps the first two median attempts and the third unfiltered attempt.
  After three misses, a still-noisy picture gets a median followed by
  a horizontal three-sample average with weights 1, 2, 1. A channel is
  smoothed only if the local range is at most 24 levels. The fourth
  attempt ends the cycle. Clean input and the preview are unchanged.
- During noise recovery, two fingers near the same side of the picture
  can appear in the wrong order. Horizontal palms require clearer evidence
  when two or more fingertips fall within 3% of the shorter image dimension
  from the same left or right edge. The rejection applies only when hand
  presence is below 95% and the ready model's background score is below
  0.80. It includes the unfiltered retry. Rejecting points near any edge
  also lost good palm-up readings at the bottom of the picture, so that
  broader check was discarded.

## Training and controls

The local build uses a refit of the 36-input flat-palm classifier in
[PalmDirectionEvidence](../../src/Tlachihuani.HandGI.Core/Vision/PalmDirectionEvidence.cs).
The direction classifier and the neural networks retain their previous
weights. A candidate that changed both classifiers gave seven incorrect
left-down readings in a right-up interval and three incorrect right-down
readings in a left-down interval. It was discarded.

The shape fit used 5,905 observations, including multiple observations of
the same hand. These are calibration and regression results. They do not
estimate accuracy for new users, lighting, cameras or motion.

| Left down | Left up | Right down | Right up | Other poses |
| ---: | ---: | ---: | ---: | ---: |
| 1,657 | 1,315 | 763 | 959 | 1,211 |

Left-down positives received three times the weight of other positives.
Repeated experimental crops received a factor of 0.18. Earlier stills
carried weight 35, earlier video and new Wikimedia controls 12, and
generated controls 25. An intermediate replay changed 37 older frames.
The 33 false horizontal palm observations in those frames were added
with weight 20. The remaining differences were changes to subsequent tracking.
The next fit still reported a right-up hand on four readings of one noisy
tilted control on the CPU. Those readings joined the negatives at weight 20.

The fit minimized weighted logistic loss plus half the squared distance
from the original coefficients, including the intercept. A squared penalty
with weight 1,000 discouraged scores below 0.60 for previously correct
positive views and above −0.45 for the 37 false detections. The selected
fit used L-BFGS-B, regularization parameter C = 1 and three-decimal
coefficients. All 3,604 previously correct training views retained a positive
shape score. All 37 additional negatives scored below zero. Neither count
is an independent test.

The added public checks used 372 renders from the
[Rock Paper Scissors collection](https://www.tensorflow.org/datasets/catalog/rock_paper_scissors)
and 14 Wikimedia Commons images, each also reflected. The latter include
[a diver signaling depth](https://commons.wikimedia.org/wiki/File:Diving_signal_stay_on_this_depth.jpg),
[a two-hand example](https://commons.wikimedia.org/wiki/File:ASL000001.jpg)
and [a dorsal view](https://commons.wikimedia.org/wiki/File:Left_white_hand_%28back%29.jpg).
Ambiguous pictures and diagrams with multiple poses were reviewed separately.
One in four renders was omitted from the fit. After quality and geometry
checks, 152 render observations and five Wikimedia observations entered
training. Those 157 observations came from 76 distinct renders and three
Wikimedia pictures. None of these pictures is shipped with the application.

## DirectML photos

Each pose started with a reset and was read four times. Acquired means at
least one correct reading. Steady means four. Each row covers 42 poses and
excludes the separate empty control. Reflections reverse the expected hand.
Noise adds deterministic grain from −18 to +18 and 4% dark or bright pixels.

| Input | Acquired before → after | Steady before → after | Correct before → after | Wrong before → after |
| --- | ---: | ---: | ---: | ---: |
| Original | 30 → 35 | 26 → 30 | 116 → 135 | 0 → 0 |
| Reflected | 25 → 27 | 24 → 27 | 99 → 108 | 4 → 4 |
| Noisy | 27 → 27 | 22 → 24 | 101 → 104 | 4 → 0 |
| Noisy and reflected | 26 → 29 | 22 → 23 | 96 → 104 | 0 → 0 |

On originals, left-down rose from 16 to 28 correct readings out of 36.
Seven of nine left-down poses were steady, up from four. The seventh and
ninth left-down photos in capture order still gave no sign. Left-up rose from
32 to 35 of 44, right-up from 39 to 42 of 56 and right-down from 29 to
30 of 32. One cropped reflection produced three opposite-hand readings
and one tilt. With added noise, the edge check removed four opposite-hand
readings. The two noisy sets gave 208 correct readings out of 336, up
from 197. The remaining 128 gave no sign.

## CPU photos

The CPU noise baseline was measured by replaying the original compiled
recognizer with the same noise seeds. Its original and reflected readings
were evaluated separately, as on DirectML.

| Input | Acquired before → after | Steady before → after | Correct before → after | Wrong before → after |
| --- | ---: | ---: | ---: | ---: |
| Original | 30 → 34 | 26 → 29 | 116 → 131 | 3 → 3 |
| Reflected | 25 → 28 | 23 → 28 | 98 → 112 | 4 → 4 |
| Noisy | 29 → 29 | 23 → 24 | 109 → 110 | 4 → 4 |
| Noisy and reflected | 24 → 28 | 22 → 24 | 94 → 106 | 1 → 1 |

On clean originals, left-down improved from 20 to 28 correct readings in
36 attempts. The three wrong readings on originals were tilts. The four
errors on clean reflections were the same as on DirectML. The noisy sets
improved from 203 to 216 correct readings out of 336. One noisy right-down
photo was read as left-down four times. One reflected reading gave a tilt.

## DirectML recordings

All eight available clips were replayed at 1920 × 1080 with both hands
checked on each frame. The [first comparison](2026-12-27-handgi-palm-directions.md#pictures-and-recordings)
lists the dates, ordering and inclusive intervals. Some recordings from
earlier reports were no longer available. Counts exclude transitions.

| Sign | Short clip after | Long clip after | Combined before | Combined after |
| --- | ---: | ---: | ---: | ---: |
| Left palm down | 53/67 | 96/159 | 121/226 | **149/226** |
| Left palm up | 76/76 | 338/460 | 402/536 | **414/536** |
| Right palm down | 25/26 | 124/213 | 142/239 | **149/239** |
| Right palm up | 47/73 | 91/114 | 134/187 | **138/187** |
| All | 201/242 | 649/946 | 799/1,188 | **850/1,188** |

The two clips gained 54 correct frames and lost three. Frames 197, 507
and 775 of the longer clip changed from correct to no sign. The total
number of misses fell from 375 to 328. The number of tilts fell from
14 to 10. No labeled frame gave a different horizontal palm. The 144
empty frames at the end of the shorter clip gave no sign.

Both hand labels, including absence of a sign, matched the first fit on
**4,057 of 4,057 frames** across six older recordings. The same comparison
matched all 344 readings of the earlier side, tilt and public photos and the
empty control, including reflections. These comparisons cover recognition.
The mean number of model runs per frame rose from 5.06 to 5.39 on the older
clips, from 4.66 to 5.47 on the short clip and from 4.92 to 5.84 on the
long clip. These counts do not measure elapsed time.

## Filter checks

The packed BGRA fixture gave absolute pixel error sums of 593,070 before
filtering, 205,158 after the median and 172,407 with the grain retry.
The last step reduced remaining error by 16.0% on that fixture. This
compares both filters on identical input. During normal use the extra
work happens only after the earlier attempts fail.

The [filter checks](../../tests/Tlachihuani.HandGI.Checks/ImpulseDenoiserChecks.cs)
compare vector and scalar results on BGRA, RGBA, grayscale, NV12 and YUY2,
including reversed rows, padding and narrow images. They check original
bytes, alpha, chroma and clean bypass. The extra views and row smoothing
can increase processing time on difficult pictures.

## Earlier signs and public controls

Both devices recognized all 17 clean side-hand originals consistently,
acquired all 17 reflections, identified all 24 tilt controls and matched
32 of 32 labeled side-hand frames in the 1280 × 720 replay. With noise,
the GPU kept 80 of 136 readings correct. The CPU rose from 84 to 85, with
one more reflected pose acquired. No side-hand view lost a correct reading
in the noise replay. Neither device reported a wrong sign on this set.

The two-device MediaPipe fixture suite passed all 960 frames. The separate
DirectML check found no horizontal palms on the 372 public renders,
including the 93 held out from fitting. The 28 Wikimedia views kept the
same two-hand labels as before. Those pictures include multiple people
or poses and serve as qualitative comparisons. No accuracy score was
assigned to them.

## Replaying the checks

Use the [visible development procedure](../development-execution.md) and
the [photo order and video inputs](2026-12-27-handgi-palm-directions.md#repeating-the-checks).
Build `tests/Tlachihuani.HandGI.Checks` in Release with isolated settings.
The DirectML run used an NVIDIA GeForce RTX 4070 Laptop GPU. The camera
stays off. Run `--tilt-checks` for synthetic palms, filter
fixtures, competing poses and simulated modifier holds. The
[palm replay](../../tests/Tlachihuani.HandGI.Checks/PalmMediaChecks.cs)
checks each direction separately for original and reflected photos,
clean and noisy, on CPU and GPU. It checks both DirectML video intervals,
the empty controls, consistency across recognition paths and wrong-palm
assignments. The regression limits use the first fit on each device.
The [side-hand replay](2026-12-27-handgi-side-hands.md#repeating-the-checks)
includes controls for the earlier tilted signs. Use `--real-hand-replay`
for the earlier MediaPipe fixtures. The per-frame comparison of the six
older clips used a separate local probe with both hand labels recorded
before and after. It requires the original recordings.

The local run also checked gesture graphs, settings, key holds and delivery,
grip points, two-hand window locks and claw grab. The two-hand window test
retried after a focus change and passed. Live camera use, physical two-hand
recognition and installed shortcut delivery remain unverified.
