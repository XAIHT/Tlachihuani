# HandGI · Palm-down tracking and repeat checks

29 December 2026 · Local verification with the camera off

**The biggest gain was fewer repeat actions.** In the three recent sweeps the four-direction test gave 17 extras instead of 25 over six playback schedules. Recognition rose from 73.11% to 73.29%. All 263 missing left-track frames remained. The separate classifier comparison and the full HandGI results below measure different things.

## What counts as an improvement

The baseline is the working build immediately before this round. It already includes the [six-recording calibration](2026-12-29-handgi-six-recordings.md) and the subsequent flat-hand and timing changes. Earlier improvements are outside this comparison. The two builds use the same videos, frame numbers, timestamps, gesture definitions and sampling schedules.

- **Tracking** means a reported hand on the expected side. Weak evidence in an otherwise empty picture can interrupt a release. It does not count as a recovered track or a recognized sign.
- **Recognition** counts frames with the exact sign **Left-Palm-Down Hand** in the reviewed intervals. A frame on the wrong side, a weak track or a missing detection counts against the result. The claw column counts clear left **Claw open** readings without a competing named sign.
- **Actions** count completions in Practice over the whole clip, including approach and departure. Each of the three sweeps looks like one presentation. That is an interpretation of the footage. There are no independent release markers. The mixed clip has no single intended action.
- **Other signs** are checked separately through per-frame changes, directional trials, actual claw photos, earlier noise tests and completion lists. Unchanged results only establish agreement on the tests run.

## Training and evaluation

[Train the new pair](../../scripts/train_handgi_claw.py) with the [previous calibration folder](2026-12-29-handgi-networks.md#reproducing-the-fit) and the [six paired logs](2026-12-29-handgi-six-recordings.md#reproducing-the-fit). Run `python -B scripts/train_handgi_claw.py <previous> <six> <output.cs> --validate` under the [visible execution procedure](../development-execution.md). Compare the exported values with [PalmGap.g.cs](../../src/Tlachihuani.HandGI.Core/Vision/PalmGap.g.cs).

The trainer reads all 25 videos through their paired logs. It uses weighted examples from the earlier collection, rendered images and the long sweep. The other five recent clips have zero fit weight. The fast clip's **background** was used by the earlier background classifier. Its active sweep was excluded from fitting. The close clip was excluded entirely. The evaluation clips were reviewed during development, so this is a regression comparison on one person's footage. It cannot estimate accuracy on new people or cameras.

The two small classifiers use different subsets of the hand joints, with the same normalization and training procedure as the [earlier networks](../../scripts/train_handgi_palms.py). They use 31,389 weighted observations, including 7,057 with an open thumb gap. For those observations, the trainer doubles the existing weight on palm-down examples and multiplies it by five on counterexamples. Some earlier targets come from model predictions. The gap itself never supplies a label. The original detector, landmark model, user training and saved gesture settings are unchanged.

### Classifier comparison

For each of three folds, both training objectives use identical seeds, architecture and video exclusions. Each of the 20 calibration recordings is excluded from fitting once. Rendered examples remain in the fitting data. In this comparison, both margins must reach 6. The evaluation subset has an open gap in the original log and a nonzero training weight before the exclusion. Support alone cannot issue a command.

| Excluded video group | Prior sweep pair, palm examples supported | New gap pair, palm examples supported | Counterexamples supported by either pair |
| --- | ---: | ---: | ---: |
| 1 | 39/56 | 39/56 | 0/956 |
| 2 | 42/194 | 48/194 | 0/1,666 |
| 3 | 128/152 | 127/152 | 0/3,261 |
| All | 209/402 | 214/402 | 0/5,883 |

**One group got worse by one vote.** Overall support rose from 52.0% to 53.2% on this subset. A second fit reproduced every exported parameter value. The older models remain active. The new pair supplies additional evidence for ambiguous cases.

Among the 110 apparent open claws in the three recent left-down intervals, the earlier sweep pair supported 28, 5 and 21 as palms. The new pair supported 26, 4 and 37 respectively on exactly those measurements. The entire reader also requires a consistent side, in-frame joints and agreement on its geometry. Many frames that a model supports still fail those checks.

## Replay protocol

The tracker read 47,365 frames from 25 videos at 1280 × 720 with DirectML, fine sampling and a second-hand search every frame. Tracking state was reset between files. The comparison matched the earlier logs by video, frame number and original timestamp. Sign and release changes were replayed from the new tracked joints. The changes to release behavior run after tracking.

For actions, the four-direction test uses a 25 ms lock, 100 ms hold and **Indifferent** for the other hand. The left-down-only test uses a 10 ms lock, 75 ms hold and **Not present** on the right. Both use a 55% action threshold and a 0.4 s limit. Full rate, both half-rate offsets and all three third-rate offsets give six replays per file, sampled after tracking. They reuse the same movements.

## Before and after on the three recent sweeps

| Recording and scored interval | Correct left down | Apparent left claw | Missing left track | Longest run without left down |
| --- | ---: | ---: | ---: | ---: |
| 08:48:01 · 15–89.5 s, fitted | 1,725 → 1,729 of 2,238 | 39 → 35 | 98 → 98 | 129 → 129 |
| 08:49:43 · 7.5–22.75 s, fast | 307 → 308 of 458 | 30 → 29 | 43 → 43 | 54 → 54 |
| 08:50:16 · 0.5–42.75 s, close | 867 → 869 of 1,269 | 41 → 39 | 122 → 122 | 147 → 147 |
| **Total** | **2,899 → 2,906 of 3,965** | **110 → 103** | **263 → 263** | **147 → 147** |

Recognition went from **73.11% to 73.29%**. The fast and close intervals together gained three frames, from 1,174 to 1,177 of 1,727. The long sweep still had a 52-frame gap in left tracking. A few isolated correct frames split a run of errors in that sweep, increasing the count of runs without the sign from 62 to 63. There were fewer frames without the sign overall.

| Sweep | Extra actions at full rate, four directions | Extra actions at full rate, left only | Extras in six schedules, four directions | Extras in six schedules, left only |
| --- | ---: | ---: | ---: | ---: |
| Long | 2 → 2 | 2 → 2 | 12 → 10 | 12 → 10 |
| Fast | 1 → 0 | 1 → 1 | 6 → 0 | 6 → 6 |
| Close | 1 → 1 | 1 → 1 | 7 → 7 | 7 → 7 |
| **Total** | **4 → 3** | **4 → 4** | **25 → 17** | **25 → 23** |

All 18 expected first completions at each timing were retained. None came later. The first full-rate left-only action in the fast recording moved from 12.880 s to 12.848 s. The four-direction test still started at 7.327 s. The two tests use different requirements for the opposite hand. No other direction completed on those three clips. These counts assume one intentional activation per sweep.

The intermediate replay with the new crop check and the stricter open-gap decision, before changing the release rule, had **24 extras at each timing**. The combined numbers include the release change. A gain in action stability cannot be attributed to neural training alone.

## Where the remaining gaps come from

- [The tracker](../../src/Tlachihuani.HandGI.Core/Vision/HandTracker.cs) can recheck two views of the current picture when a single established track has just failed. The search is bounded to the original six-picture budget and does not seed itself. Withheld identities and competing hands block it. The two extra inferences ran on 105 of 47,365 frames. They changed 18 apparently empty frames to uncertain. **No new hand track was confirmed by these retries.** The detector still loses hands, especially at close range.
- [Flat-hand evidence](../../src/Tlachihuani.HandGI.Core/Vision/FlatHandEvidence.cs) checks all four fingers. If there is an open thumb gap and a tilted axis without a visible face, the [sign reader](../../src/Tlachihuani.HandGI.Core/Engine/EngineTypes.cs) requires an assigned track, compatible side and agreement from all three pairs. At 95% presence with a clear side, the two older pairs must support the reading and the new pair must strongly support it. Otherwise the reader requires strong support from all six networks and rejection of the reflected joints by both the sweep and gap pairs. The 90% minimum presence remains. No hand changes sides through this check.
- If the image supports a named tilt, it remains a tilt. For a completed ordinary palm-down action, the [release rule](../../src/Tlachihuani.HandGI/GestureRuntime.cs) pauses the release timer only for a compatible tilt on the same track with flat geometry and strong agreement. This adds no hold time to a sign and cannot trigger an action. A different configured start can still complete, including a deliberate tilt or claw. The normal release time stays at 250 ms.
- An earlier, more permissive interpretation lost one successful short trial and delayed another at both timings. It was discarded. The stricter comparison above preserved those trials.

## Compatibility checks and remaining errors

- **All 25 videos.** The shipped and saved libraries produced identical completion names, order and frames in all 300 paired replays. Neither library binds the four palm directions. The separate two-palm Practice test preserved every completion. Of 150 lists, 147 matched exactly and three fired 3, 6 and 21 frames earlier. All three changes were in the simultaneous palm-down interval of 04:56:09. Without a labelled onset, earlier does not necessarily mean better.
- **Frame review.** Across the 47,365 pictures, no previously named sign or assigned hand ID changed. Twenty-six apparent left open claws became left down and one right open claw became right down. The source pictures were checked for these changes and for the 18 new uncertainty flags. A very straight intentional open claw can still resemble a flat palm. The compatibility flag used in the release test changed on 260 tilt readings without removing the tilts.
- **Older palm tests.** The 168 four-direction trials retained 159 successes, including all 42 right-down, 24 left-up and 30 right-up trials. The separate left-only run retained 63 of 72. The eight comparison intervals retained zero directional completions in 48 replays. The 78 short windows of 04:50:09 retained 309 of 468 successes at each timing, with 159 misses. No previously successful labelled trial was lost or delayed. In continuous playback the same recording still gave ten full-rate activations at each timing. Across schedules its extra activations fell from 54 to 53 and from 53 to 52 respectively.
- **Uncertain intent.** A right-down completion around frame 287 of 00:28:16 disappeared at full rate and two other offsets. The hand turned during the same movement, on the same track. A left-down completion at frame 657 of 00:25:57 disappeared at one half-rate offset at both timings. The footage shows the arm moving through a tracking gap. Neither recording supplies exact intentional release times. These events are reported separately and excluded from the claimed reduction on the three recent sweeps.
- **Other material.** No directional action completed in the face-touch or empty recording. The empty recording still contained seven weak right-hand readings. The mixed recording retained all 23 full-rate four-direction actions. Its intended shortcuts are unknown. The [400 control images and 2,520 rendered fitting images](2026-12-29-handgi-flat-palms.md) matched on the stored measurements. The ten 11 December claw photos, including reflections and four readings per view, retained 24/24 closed and 53/56 open readings, with three blanks and no palm substitutions.
- **Regression suite.** The camera-off checks include the [flat-hand tests](../../tests/Tlachihuani.HandGI.Checks/FlatHandEvidenceChecks.cs) and [release tests](../../tests/Tlachihuani.HandGI.Checks/GestureRuntimeChecks.cs). The 61 runtime and 32 decision cases passed. The synthetic timing sweep reported zero incorrect or duplicate completions and zero timing violations in 336 cases. It still missed 107 of 272 intended Close trials. This separate stress test does not measure palm accuracy.
- **Images with noise.** The CPU and GPU runs used the [43 palm photos](2026-12-27-handgi-palm-retraining.md), their reflections and the side-hand and tilt checks. Matching a baseline can preserve its errors. For example, clean left-down originals still scored 28/36 on each device. The CPU still gave four wrong readings on the noisy originals and one on the noisy reflections.

The private recordings, calibration logs and detailed event comparison remain local. The checks used isolated settings and no live camera. There was no change to the installed version.
