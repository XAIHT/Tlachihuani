# HandGI · separating flat palms from an open claw

29 December 2026 · Camera off · local playback with isolated settings

## What changed

A flat hand with the thumb away from the index finger often satisfied **Claw open**. That broke a palm-down hold, even while the hand was in view. Reducing the hold time alone could not fix a stream of different signs.

- [FlatHandEvidence](../../src/Tlachihuani.HandGI.Core/Vision/FlatHandEvidence.cs) checks the four extended fingers, the depth order of index and little finger at all four joints, the thumb, two surface directions and the width of the band occupied by the fingertips. Distances are relative to the length from wrist to middle knuckle. Height and the side of the picture do not select the hand.
- [HandFrame](../../src/Tlachihuani.HandGI.Core/Engine/EngineTypes.cs) uses the same decision in Statics and Dynamics. Existing side-hand and direction checks run first. The extra check resolves an otherwise unnamed open claw only when the hand model and assigned hand agree and the six-class model gives at least 70% to its background class. A tilt, upright pose, fist or window corner can veto the change. A palm cannot also start an open claw.
- [HandTracker](../../src/Tlachihuani.HandGI.Core/Vision/HandTracker.cs) can request one more view of the same picture when a single assigned hand is weak and there is no unresolved second hand. The view is 82% as wide across the fingers, rotated by 0.25 radians in opposite directions for the two hands. It must independently reach 90% presence, agree on physical hand, anatomical side and palm direction, and keep all joints in view. Identity, tracking history and filtering keep the original observation. A failed confirmation gives no new sign.
- Both paths use the [existing noisy-edge check](../../src/Tlachihuani.HandGI.Core/Vision/PalmDirectionEvidence.cs). The filter, neural weights, saved confidence settings, hold durations and desktop actions are unchanged by this work.

## Recordings and method

The five additional recordings contained 1,632, 2,021, 3,027, 6,876 and 2,615 pictures in recording order. All 16,171 frames and 18,867 frames from the [14 earlier recordings](2026-12-29-handgi-stability.md) were decoded locally. The camera stayed off and replay issued no desktop commands. The personal video files, extracted landmarks and isolated settings were kept out of version control.

The offline comparison used 1280 × 720 packed BGRA, DirectML, fine sampling, both hands checked every picture, original presentation times and fresh tracking at clip boundaries. The baseline included the earlier timing changes. The two passes used the same recordings. Final checks ran the stricter rejection rules on the paired landmark streams. Those guards rejected none of the confirmed views. The synthetic motion, photo and public image tests used the final build. Sampling tests selected every picture, every second picture at both offsets, and every third picture at all three offsets. The latter two used slow-picture compensation. These schedules change the pictures seen by the gesture matcher after tracking.

## Checking a completed gesture

The first recording sweeps one hand through different heights and angles. A replay divided the first 1,560 pictures into 78 non-overlapping groups of 20, about one second each. Each group started with an empty gesture history. A hit required a completed left-palm-down gesture in that group. This measures opportunities to lock within the sweep. The groups are correlated and do not represent 78 separate commands.

| Replay with a fresh start | Earlier | Revised |
| --- | ---: | ---: |
| 25 ms lock and 100 ms hold, full rate | 27/78 | **53/78** |
| Same timings, all six schedules | 152/468 | **299/468** |
| 10 ms lock and 75 ms hold, full rate | 31/78 | **56/78** |
| Same shorter timings, all six schedules | 153/468 | **295/468** |

Both tests used one stage with a 0.4 second time limit and no desktop action. The 25 ms test enabled all four directions and ignored the other hand. The 10 ms test used left palm down alone and required the right hand to be absent. Each used 55% confidence. Neither lost a previously successful group or gave a second completion or a wrong direction inside one group. With the 25 ms lock the first half went from 12 to 31 successful groups at full rate and the second from 15 to 22.

Replaying the whole sweep without resetting tells a different part of the story. The 25 ms test completed 14 times before and 15 times after, and the shorter test went from 18 to 16. Gaps still let the matcher rearm. One long sweep is not a reliable way to request a single shortcut. The longest gap in the revised pass spanned 83 pictures. In 44 the left track was absent and in 38 it was unclear. Reusing an earlier pose through such gaps would risk continuing a hold after the hand left.

## What each recording contributed

| New recording in capture order | Result |
| --- | --- |
| Left-hand sweep | Left palm down rose from 338 to 670 pictures. Of the 332 additional readings, 254 replaced an open claw and 78 came from a second view. Right palm down still appeared seven times. The last 52 pictures had neither palm-down sign. |
| Open hands and turns | No changed sign on either hand. |
| Fists and finger shapes | No changed sign on either hand. |
| Two hands and crossings | Left palm down went from 24 to 102 readings and right from 182 to 206. Simultaneous readings went from zero to 17. |
| Movement near the face | No changed sign on either hand. |

A separate one-stage Practice gesture required **both** palms down with a 25 ms lock and 100 ms on each hand. The fourth recording initially gave no completion. It now completed once in each of the six schedules. At full rate the two hands agreed at 49.008, 49.056, 49.104 and 49.152 seconds. The earlier two-hand recording kept its existing completion on every schedule. An intermediate rule also accepted touching hands in the earlier everyday-movement control. Requiring the vertical fingertip spread to stay below a quarter of the palm length removed those four readings.

On the 14 older recordings, 38 open-claw readings became palm down and 24 additional readings were confirmed from weak crops. The 28 previously labelled palm intervals kept 159 successful trials out of 168 schedules. Extra completions fell from 32 to 29. Four wrong completions remained. Eight comparison intervals, including an unlabelled recording, kept the same five completions across 48 trials.

With the shipped gestures and the saved library tested separately, **all 228 comparisons** (19 recordings × six schedules × two libraries) kept the same ordered completion names and picture numbers. Neither library had a horizontal palm binding. Some attempted starts changed in the shipped library. No other named sign, track identity, hand visibility or window corner changed in the paired comparison. Open-claw readings did change, so these tests cannot rule out a difference for a custom gesture that uses a very flat claw.

## Cost and limits

The crop experiment tried 72 combinations of rotation, size, width and contrast on 171 weak candidates from the first 780 pictures of the left-hand sweep. The best single view gave 60 confirmations in that experiment. Only one extra model call is used at runtime. The additional view ran on 279 of 16,171 new pictures and 188 of 18,867 older pictures. Of the 467 attempts, 105 confirmed a palm. On the 279 new pictures that needed the extra view, median tracking time was 8.07 ms before and 12.12 ms after. That is tracker time for this local run, excluding decoding, display and desktop delivery.

The recordings helped select the rule. They show calibration and regression behavior for one person. HandGI can still lose a hand when the fingers point toward the lens, hands overlap or the wrist leaves the frame. No live camera, installed configuration or application shortcut delivery was tested here.

## Repeating the checks

Use the [visible development procedure](../development-execution.md), build `tests/Tlachihuani.HandGI.Checks` in Release and use isolated settings. Keep the test examples alongside the executable. `--engine-regressions` includes [synthetic hands and two-hand motion](../../tests/Tlachihuani.HandGI.Checks/FlatHandEvidenceChecks.cs). It checks both sides, three heights, three scales, noisy edges, collapsed joints, a displaced hand and rejection of weak or clipped confirmations. `--tilt-checks` exercises the existing noise filter and the competing poses.

For the [palm photo replay](2026-12-27-handgi-palm-directions.md#repeating-the-checks), each group used 42 poses, four observations per pose and a separate empty control. Reflections reverse the expected hand. The clean and noisy runs had zero Statics/Dynamics disagreements and zero signs on empty pictures.

| Device and pictures | Acquired poses | Steady poses | Correct readings | Wrong sign |
| --- | ---: | ---: | ---: | ---: |
| GPU original | 35 | 30 | 135 | 0 |
| GPU reflected | 28 | 27 | 110 | 4 |
| GPU noisy | 27 | 24 | 104 | 0 |
| GPU noisy and reflected | 29 | 23 | 104 | 0 |
| CPU original | 34 | 29 | 131 | 3 |
| CPU reflected | 28 | 28 | 112 | 4 |
| CPU noisy | 29 | 24 | 110 | 4 |
| CPU noisy and reflected | 29 | 24 | 107 | 1 |

Compared with the [27 December results](2026-12-27-handgi-palm-retraining.md#directml-photos), the number of wrong signs stayed the same in each group. On both devices the original left-down poses yielded 28 correct readings out of 36. Misses remain, particularly on noisy input. The [side and tilt controls](2026-12-27-handgi-side-hands.md#repeating-the-checks) also ran on both devices.

The gesture runtime, decision, sign tuning, shipped gestures, coordinator, simulated delivery, tab sessions, start index, resize, grip, claw and hand-frame checks passed. The engine tests included the synthetic two-hand hold. The runtime passed 60/60 cases and the decision tests passed 32/32. The timing sweep met all 336 expectations, including deliberate rejections. No incorrect or duplicate actions occurred in that sweep. The recording comparisons used a separate local harness and require the original recordings.

The public comparison used 372 images from [Laurence Moroney’s Rock Paper Scissors test set](https://laurencemoroney.com/datasets.html), verified against the [TensorFlow Datasets checksum](https://raw.githubusercontent.com/tensorflow/datasets/master/tensorflow_datasets/datasets/rock_paper_scissors/checksums.tsv), and the [14 earlier Wikimedia Commons controls](2026-12-27-handgi-palm-retraining.md#training-and-controls) with their reflections. With a fresh track per image, both versions agreed on named signs, claws, corners, visibility and uncertainty for all 400 inputs. This comparison checks for changes, including on data used in earlier calibration. It does not establish population accuracy.
