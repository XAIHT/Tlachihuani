# HandGI palm-down networks

29 December 2026 · Local development checks with the camera off

## What the two models do

[Two small networks](../../src/Tlachihuani.HandGI.Core/Vision/PalmNetworks.cs) evaluate a hand **after** the tracker has assigned lanes and saved its crop history. Both take wrist-relative joints divided by the wrist-to-middle-knuckle distance. A horizontal reflection and a change of anatomical side cancel each other. Neither model receives the position on screen, a recording ID or a timestamp. They also receive the model's support for the assigned side and its background score. The networks use different joint selections, separate training seeds, two hidden layers of 16 and 8 units with rectified linear activations and one output each. Their errors can be correlated.

- Both output margins must reach 4 before [the flat-hand check](../../src/Tlachihuani.HandGI.Core/Vision/FlatHandEvidence.cs) can allow more foreshortening. The hand still needs four straight fingers, consistent winding, ordered depths, a clear thumb gap and the correct hand. Clear profiles, other supported directions, tilts and window corners take priority.
- [HandTracker](../../src/Tlachihuani.HandGI.Core/Vision/HandTracker.cs) can try one additional crop from the current raw picture. The hand must be alone with no unresolved second hand. For a weak track the crop uses 82% of the ordinary width. For the first two failed tracking crops it can check a narrower reflected view. A previous location only selects the search area. The new observation must show the same hand in bounds, independently reach 90% presence and pass both neural and anatomical checks. Neither a retry nor its result feeds back into the next search.
- [HandFrame](../../src/Tlachihuani.HandGI.Core/Engine/EngineTypes.cs) withholds a palm-down decision if both margins are at most −1.5 and the six-class model gives its background class at least 70%. The veto uses −0.75 when estimated handedness has only the minimum supporting vote. It cannot switch a track to another hand or issue a competing sign.
- For an ordinary completed palm-down gesture, [the release check](../../src/Tlachihuani.HandGI/GestureRuntime.cs) distinguishes a clear release from continued motion. Positive margins on the same track can interrupt the release timer when the pose is otherwise ambiguous. A picture with an unresolved hand and no assigned hand cannot prove release. A different configured start can still proceed. This check cannot start a sign, pay for hold time or sustain a modifier key. A clear release still takes 250 ms.

The downloaded palm detector, landmark estimator, gesture classifier, personal examples and settings did not change. Inference uses the [exported weights](../../src/Tlachihuani.HandGI.Core/Vision/PalmNetworks.g.cs) in HandGI.Core. No Python runtime, network connection or download is needed for these two checks.

## Calibration data

The local collection includes [14 earlier recordings](2026-12-29-handgi-stability.md) and [five more recordings](2026-12-29-handgi-flat-palms.md), totalling 35,038 pictures. Camera-off tracking used DirectML, 1280 × 720 BGRA, fine sampling and both hands checked every picture. The baseline is the flat-palm revision described in the second report. The 475-picture unlabelled recording produced no assigned hands. Its strongest rejected presence proposals supplied background examples. This is a weak label. It does not establish the subject's intended gestures.

The additional [Rock Paper Scissors training split](https://www.tensorflow.org/datasets/catalog/rock_paper_scissors) by Laurence Moroney supplied **2,520 rendered images**, 840 per pose. The archive matched the [TensorFlow Datasets checksum](https://raw.githubusercontent.com/tensorflow/datasets/master/tensorflow_datasets/datasets/rock_paper_scissors/checksums.tsv). In filename order, odd images were reflected, then each image was resized to 560 × 560 and centred on a 1280 × 720 background. Every image began with a fresh tracker. These examples teach rejection of non-target shapes. They cannot supply a user's timing, hand identity through a crossing or evidence of a successful shortcut.

The [calibration script](../../scripts/train_handgi_palms.py) specifies the inclusive intervals. It uses selected left, right and simultaneous down intervals for positive examples, other orientations and comparison clips for negatives, and extra weight for known mistaken down readings. In mixed footage it uses selected existing predictions as weak labels and omits unclassified transitions. No personal recordings or hand measurements belong in the source tree.

## Reproducing the fit

Follow the [visible development procedure](../development-execution.md) with scratch storage outside user profiles. Use Python 3.12, NumPy 2.2.6 and CPU PyTorch 2.13.0 for this offline fit. Run `python -B scripts/train_handgi_palms.py <calibration-folder> --validate` with these private inputs in the named subfolders.

Add `--leave-one-out` to repeat the fit 19 times, excluding a different complete video each time. The public training split stays in every fit. Only the final full-data fit writes the weights.

| Input | Contents |
| --- | --- |
| `baseline14`, `baseline5` | Paired `points.jsonl` and `observations.jsonl` in chronological order within each group. Each line shares zero-based clip `id`, picture `k` and original time `t` in 100 ns units. |
| `internet` | Same files for the 2,520 training images. Each image has its own `id` and picture number zero. |
| `empty/rejects.jsonl` | Rejected presence candidates from clip 8 in the first group, with picture `k`, `Presence`, `Handedness` and the 63 landmark coordinates before the rejection. |

Point records provide `l` and `r`, each either null or a hand with `Presence`, `Handedness`, `Ready` and `Landmarks` in camera pixels. The corresponding decision records contain the observed hands from `GestureObservedHand.From`. The first training group uses indices 0–13, the second 14–18. Group 19 identifies the public training images. The script uses 72 epochs, AdamW, batches of 768 and small random perturbations of the inputs. It writes a candidate `PalmNetworks.g.cs` only in the calibration folder. Review its comparison results before copying the file to Core.

## Evidence and limitations

The fit used 26,693 observations from 21,822 video pictures, including 330 background proposals from the recording without an assigned track. Of 2,520 public training pictures, 2,478 supplied an assigned hand. Together these yielded 29,171 training rows with 3,472 positive targets. Two hands in a picture count separately. These rows include weak labels and correlated observations. Rebuilding from the saved calibration inputs produced identical weights. C# and PyTorch agreed on the positive support decision for all 40,485 assigned observations including unused transitions and the public training split. The largest absolute difference between their raw output margins was below 0.000012.

### Checking other recordings before fitting the final weights

The table measures the two networks agreeing at the positive threshold. It does not count actions. For the first row the full left-hand sweep was excluded from training. For the other three rows the three recordings were excluded together. The last column is important because model agreement alone would accept incorrect examples.

| Omitted recording | Target observations supported | Negative observations supported |
| --- | ---: | ---: |
| Moving left hand (14) | 1,110 / 1,300 | 19 / 139 |
| Earlier four directions (6) | 103 / 118 | 2 / 146 |
| Turns and hair adjustment (10) | No positive labels | 1 / 1,194 |
| Earlier low left hand (11) | 579 / 629 | 3 / 192 |

In a separate check, each of the 19 recordings was omitted in turn. Counting only predictions for each omitted video, both networks supported 2,707 of 3,472 targets and 41 of 23,221 negatives. The targets include weak labels. In the two-hand crossing recording, both networks supported only 171 of 426 targets. The training and evaluation groups include recordings of the same person, and these tests informed the design. They cannot predict accuracy for a new person or a live camera.

After these comparisons the final weights used all 19 recordings. The following replay results measure regression and calibration on that material.

### Five most recent recordings

Each run started with an empty tracker. The [same left-hand sweep test](2026-12-29-handgi-flat-palms.md#checking-a-completed-gesture) measured 78 non-overlapping groups of 20 pictures. Full rate and all offsets at half and one third rate gave six schedules. The reduced schedules dropped observations after tracking. The one-stage tests had no action, 55% confidence and a 0.4 second time limit. The 25 ms test enabled all four directions and ignored the opposite hand. The shorter test used only left palm down and required the opposite hand to be absent.

| Left palm down | Baseline | With networks |
| --- | ---: | ---: |
| Correct readings in all 1,632 pictures | 670 | 711 |
| Wrong right-palm-down readings | 7 | 0 |
| 25 ms lock and 100 ms hold, full rate | 53 / 78 | 53 / 78 |
| Same timing, all schedules | 299 / 468 | 301 / 468 |
| 10 ms lock and 75 ms hold, full rate | 56 / 78 | 57 / 78 |
| Same shorter timing, all schedules | 295 / 468 | 301 / 468 |
| Extra completions in one continuous sweep, 25 ms lock, full rate | 14 | 10 |
| Same extra completions across six schedules | 85 | 63 |
| Extra completions with the shorter timing, full rate | 15 | 12 |
| Same shorter timing across six schedules | 88 | 72 |

No previously successful short trial was lost or delayed. With the 25 ms lock, 36 trials finished earlier and 263 on the same frame. Nine additional readings came from open-claw ambiguity and 32 from weak hands confirmed on the current picture. The wrong readings were withheld. They were never moved into the left lane. **The seven corrections concern sign output. They do not correct every raw hand assignment.** The longest run without a left-palm-down reading still lasted 83 frames. The retry recovered no fully missing track in this five-clip set.

The simultaneous two-hand test in the fourth recording completed on the same frame in each schedule. The other comparison intervals still produced 184 directional completions across 24 trials with the four-direction test. These intervals include hand turns, finger shapes and movement near the face. The intended actions were not labelled. These counts did not increase, but remain a reason to test a binding in Practice before enabling an action.

Across 16,171 pictures the new pass requested one extra model call in 256 pictures. Median tracker time on those pictures went from 12.24 to 14.54 ms. Overall medians were 16.81 and 14.97 ms in separate runs. Device load varies. This comparison does not establish a speedup.

### Earlier recordings

All 18,867 pictures were decoded and tracked again from the original video. For the [previously selected intervals](2026-12-29-handgi-stability.md#horizontal-palms) the four-direction test used a 25 ms lock, 100 ms hold and six schedules. A trial succeeds on the first expected completion. Every subsequent completion of that direction within the interval is an extra. The comparison intervals use the same timing.

| Expected sign | Successful trials in both runs | Extras before → after | Wrong direction before → after |
| --- | ---: | ---: | ---: |
| Left palm down | 63 / 72 | 14 → 0 | 0 → 0 |
| Right palm down | 42 / 42 | 3 → 2 | 0 → 0 |
| Left palm up | 24 / 24 | 6 → 6 | 0 → 0 |
| Right palm up | 30 / 30 | 6 → 6 | 4 → 0 |
| All four | 159 / 168 | 29 → 14 | 4 → 0 |

Six first completions came earlier and the other 153 stayed on their original pictures. Full rate alone kept 27 of 28 successful trials. Extra completions fell from four to two. The eight comparison intervals went from five completions to zero in 48 trials, including the hair adjustment. The shorter left-only test kept 63 of 72 successes and reduced extras from 19 to six.

The tracker confirmed 18 weak observations and recovered one completely missing left-hand reading, picture 636 of the earlier low-left recording. It also changed two open claws into palms and suppressed 12 down readings. There was one additional model call in 270 of 18,867 pictures. On just those pictures median tracking time rose from 18.30 to 22.63 ms. Across the entire older group the 95th percentile was 84.44 ms before and 79.46 ms after.

### What stayed the same

All **228 comparisons** (19 recordings × six schedules × two libraries) preserved the names, order and exact frame of each completion for the shipped and saved gestures. One shipped run changed the attempted starts. Neither library binds horizontal palms, which is why the separate direction tests matter. The two-palm Practice binding also kept its completion list in all 114 comparisons.

No existing visible hand disappeared or changed track number in the paired video comparison. Other named signs and corner decisions stayed the same. In the five new clips, two isolated down readings in the finger-shape recording were withheld, and four open claws in the crossing recording became down readings. A custom gesture that depends on a particularly flat open claw may behave differently.

### Why the software does not swap a disputed hand

The left-hand sweep produced a right-hand track on 139 pictures, including 103 with only a right-hand track. Those assignments remained. The 83-picture gap on pictures 1,373–1,455 covered 4.1 seconds. Neither hand had a usable track in 44 of those pictures, 38 had a weak left reading and one had a visible hand without the needed sign.

In an offline experiment, both networks had to disagree with the assigned hand by at least 1.5, then agree by at least 4 after reversing the assumed side and preserving the strength of its vote. The background score also had to reach 70%. With the sweep omitted from training, that rule would have changed 71 of the 139 right assignments and **one expected left assignment**. A change of coordinates can manufacture a convincing score even when a hand is correctly assigned.

A second experiment went back to the 103 right-only pictures. It tested three sizes, three rotations and six aspect ratios including reflections, for 5,562 measurements. Only three pictures produced a fresh left palm down with clear presence, matching anatomy, the same physical hand and neural agreement. No single view recovered more than one picture. Neither experimental reassignment rule runs in HandGI. For a disputed palm down, the software can withhold the direction. The tracker can still show the wrong hand.

### Clean, reflected and noisy pictures

The 43-picture palm checks matched the [prior results](2026-12-29-handgi-flat-palms.md) in all eight groups. There were zero signs on the empty pictures. The original left-down poses still produced 28 of 36 correct readings on each device. Reflected pictures still gave four wrong readings on each device, and the noisy CPU sets still had four wrong readings before reflection and one after. The noisy side-hand and tilt checks also completed without rule violations on both processors.

### Checks on the other gestures

The [previous set of 400 control images](2026-12-29-handgi-flat-palms.md) gave the same named signs, claw states, corners, visibility and uncertainty in both builds. These were the 372 pictures in the separate [Rock Paper Scissors test set](https://laurencemoroney.com/datasets.html) and the [14 Wikimedia Commons photographs](2026-12-27-handgi-palm-retraining.md#training-and-controls) with their reflections. Each image started with an empty tracker. Agreement checks for changes. It cannot prove that the original answer was right.

The Release build of `Tlachihuani.HandGI.Checks` passed the runtime (61/61) and decision (32/32) checks. The 336 timing cases met their expectations, including deliberate rejections and sampling boundaries. The timing report lists 107 misses in 272 Close trials, zero incorrect completions, zero duplicates and zero rule violations. The engine, noise, stability, tilt, shipped definitions, sign tuning, coordinator, simulated delivery, Tab, start indexing, resize, grip, claw and hand-frame checks also passed. The optional claw photograph check had no landmark fixture.

A separate seeded simulation repeated the [earlier timing experiment](2026-12-29-handgi-stability.md) with 524,288 timelines per library. The shipped gestures completed once in 155,937 of 262,144 positive trials. The saved gestures completed once in 159,627 of 262,144. Both match the earlier totals. Across both libraries none of the 524,288 negative trials completed and no trial gave a duplicate or an incorrect action. These generated timelines test how gestures handle timing, missing hands and conflicts. They do not test detection on images.

### Repeating checks

Use the [camera-off checks](../../tests/Tlachihuani.HandGI.Checks/) in an isolated directory with the verified HandGI models. Run `--engine-regressions`, `--gesture-runtime-regressions`, `--decision-regressions <output-folder>`, `--gesture-stability <settings>` and `--gesture-timing-sweep`. The [photograph checks](2026-12-27-handgi-palm-retraining.md) require the original files in their specified order. The paired video replays and the large simulation used separate local tools. No camera, live binding changes, install or release were part of these checks.
