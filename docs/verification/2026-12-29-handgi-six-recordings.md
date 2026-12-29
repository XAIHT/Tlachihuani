# HandGI · Six more recordings

29 December 2026 · Local development checks with the camera off

For the later baseline and the comparison across 25 videos, see [palm-down tracking and repeat checks](2026-12-29-handgi-palm-continuity.md).

## What the camera saw

The files were identified by the capture time in their names and checked against time-labelled pictures at half-second intervals. The tracker processed every decoded picture in each recording. Each started with fresh tracking state. The original timestamps were retained. The analysis used 1280 × 720 BGRA, DirectML, fine sampling and a search for the second hand on every picture.

| Capture time | Frames | Observed content | Use |
| --- | ---: | --- | --- |
| 08:48:01 | 2,844 | One long left-palm-down sweep at different heights and distances | Fit the sweep from 15 to 89.5 s. Learn background through 14 s. |
| 08:49:43 | 805 | A faster left sweep, with another apparent track near the neck | Learn background through 6.5 s. Score the separate sweep from 7.5 to 22.75 s. |
| 08:50:16 | 1,368 | Left palm very close to the lens, passing across the face and darkening the picture | Score 0.5 to 42.75 s. Entire clip excluded from fitting. |
| 08:51:28 | 54 | A brief face touch | Excluded from fitting. Check for unintended palm completions. |
| 08:51:51 | 368 | No hands visible | Excluded from fitting. Check false tracks and completions. |
| 08:54:49 | 6,888 | Two palms, alternating turns, crossings, fists, face contact, finger counts, circles and pointing | Excluded from fitting. Compare the sequence of results without assuming an intended binding. |

The first three recordings show continuous movement. The working label is **one presentation per sweep**. There is no reliable sequence of timed releases in these clips. The mixed recording changes from mostly horizontal palms to other gestures around 79 seconds. In particular a finger circle can resemble a claw. Assigning the whole clip to one class would give the models incorrect targets.

## Reproducing the fit

Use the [visible execution procedure](../development-execution.md) and the private calibration inputs, tool versions and folder layout in [the earlier network checks](2026-12-29-handgi-networks.md#reproducing-the-fit). The earlier collection has 35,038 video pictures and 2,520 rendered comparison images. The additional 12,327 pictures bring the video total to 47,365 across 25 recordings.

Run `python -B scripts/train_handgi_sweeps.py <previous> <six> <output>`. The first argument is the earlier calibration folder. The second contains the six paired `points.jsonl` and `observations.jsonl` logs from the earlier network build. Use the order above with zero-based IDs, frame numbers starting at zero and original timestamps relative to each clip in 100 ns units. Compare the generated file with [PalmSweeps.g.cs](../../src/Tlachihuani.HandGI.Core/Vision/PalmSweeps.g.cs). The trainer checks alignment, per-clip picture counts and the counts of reviewed examples. The labels depend on the specific recordings.

The [training script](../../scripts/train_handgi_sweeps.py) reuses the original normalization, two selections of joints, architecture, seeds and optimizer. The two new sweep models add 2,140 left observations and 78 other-lane examples from the first active interval. An opposite-lane observation is a negative for that lane even when the real hand was visible. The two background models use the 100 false right-hand observations in the two idle intervals. Earlier assigned hands and high-side-confidence left observations act as counterexamples. Rejected proposals from the old empty recording do not count as real hands. No recording ID, time, face, absolute location or file name is a model input.

The measurements below compare the [previous networks](2026-12-29-handgi-networks.md) with these additions. The excluded material was used for evaluation and development decisions. These are local regression results from one person's recordings. They cannot estimate accuracy on a new user or camera.

## What changed

- The original two networks and the raw crop retries are unchanged. [The tracker](../../src/Tlachihuani.HandGI.Core/Vision/HandTracker.cs) runs the additional checks only after saving the crop history. No previous sign or synthetic joint can replace a current observation.
- [Flat-hand geometry](../../src/Tlachihuani.HandGI.Core/Vision/FlatHandEvidence.cs) can resolve an apparent open claw when both sweep margins reach 4. The wider fingertip band also needs positive votes from both earlier networks. The hand still needs 90% presence, a consistent anatomical side, straight fingers, winding and depth agreement. Profiles, corners, tilts and opposing poses retain priority.
- A clear apparent palm up with at least 90% background confidence can be ambiguous. If both sweep margins are at most −2 with the assigned side and reach 6 after reflecting X while retaining the strength of the handedness vote, [the sign is withheld](../../src/Tlachihuani.HandGI.Core/Engine/EngineTypes.cs). Neither a new lane nor a competing claw is issued.
- A weak detector proposal with at least 90% background confidence requires two background margins of at least 4, rejection by both palm pairs and no recognized competing shape or personal classifier winner before it is withheld. A withheld track reports uncertainty. It cannot prove **Not present**, return through the primary fallback or enable one-hand Statics when there were two tracks.
- For a completed ordinary palm-down gesture, [the release check](../../src/Tlachihuani.HandGI/GestureRuntime.cs) remembers a new track ID only after a confirmed return before release. A weak observation alone cannot take over. When the opposite hand must be absent, a weak second track still blocks a new start and cannot by itself release the same held palm. The one-shot release interval is still 250 ms. Modifier holds, motion configuration, preview and personal settings are unchanged.

## Replay method

The [earlier comparison](2026-12-29-handgi-networks.md#five-most-recent-recordings) used a 55% action threshold and a 0.4 s time limit. Here the same four-direction Practice test used a 25 ms lock, 100 ms hold and **Indifferent** on the other side. The shorter left-only test used a 10 ms lock, 75 ms hold and **Not present** on the right. Each recording ran continuously at full rate, both half-rate offsets and all three third-rate offsets. Decimation occurred after tracking. These are six replays of the same footage. The harness recorded completions without executing the actions.

## Results on the new material

The first comparison used the same final tracked measurements in both builds. A separate DirectML run then decoded all six original files again. All 12,327 recognition reports and every four-direction and left-only completion matched the candidate replay. The 19 earlier comparisons used stored tracker measurements.

Every first left-down completion was preserved at its original time in the three sweeps. The table counts one intended completion per continuous sweep per schedule. Frame counts use the indicated intervals. Completion counts use the whole recording, including the approach and departure.

| Sweep | Correct down frames before → after | Extra left downs, four-direction test | Extras, left-only test |
| --- | ---: | ---: | ---: |
| Long, 2,238 pictures | 1,623 → 1,714 | 13 → 12 | 31 → 12 |
| Fast, 458 pictures | 307 → 307 | 12 → 6 | 6 → 6 |
| Close, 1,269 pictures | 849 → 850 | 13 → 7 | 13 → 7 |
| **Total** | **2,779 → 2,871** | **38 → 25** | **50 → 25** |

- The four-direction test also fired **right palm up** in the close pass on all six schedules. The revised pass withheld the 14 disputed up readings and none of those six completions remained. On full-rate playback the erroneous completion was at 33.248 s. HandGI did not silently move those readings to the other hand.
- The two sweeps outside the active training interval gained only **one** correct frame between them. Their four-direction extra left activations went from 25 to 13. The largest improvement on new movement was in avoiding repeat and wrong actions. The longer sweep accounts for 91 of the 92 additional down readings.
- On full-rate playback, the four-direction test gave nine left completions before and seven after. The left-only test gave eleven before and seven after. Each should ideally give three. In the faster sweep the first left-only completion still took until 12.88 s, compared with 7.327 s when the opposite hand was ignored.
- The longest gaps without the expected down sign were still 129, 54 and 147 pictures. A true tracking loss of about 1.7 s during the long sweep still looked like a release. The first sweep's 78 opposite-lane detections and the close pass's 113 remained in the scored intervals. In the faster sweep opposite-lane detections fell from 175 to 30.
- In the empty recording, a false right track appeared on 218 of 368 frames. Seven remained after filtering. All seven were below the 90% presence requirement. Neither the empty clip nor the face touch completed a directional gesture in any schedule before or after. This describes reported hands and completions. The detector still proposes candidates internally.
- In the mixed clip the four-direction test still completed 23 times at full rate. The shipped and saved definitions can also match actions such as **Open Start** and **Move Window** in this footage. There are no intent labels for those actions.

## Earlier recordings and still images

Across 25 recordings, six schedules and the shipped and saved libraries, all **300** comparisons preserved completion names, order and exact frames. The separate two-palm Practice binding also preserved all **150** lists. The shipped and saved libraries in this test do not bind the four palm directions.

- The 168 earlier directional trials retained 159 successes. The separate left-only trials retained 63 of 72. The eight comparison intervals had zero directional completions across 48 runs. In the next five recordings the 78 short windows retained 301 of 468 successful trials at each timing. No successful trial was lost or delayed. On the older continuous left sweep, the four-direction extras fell from 63 to 54 and the left-only extras fell from 72 to 53. All previously named signs stayed the same on those 19 videos. Eleven apparent open claws became left palm down. A custom binding using a very flat open claw can behave differently.
- On the stored hand measurements for the [400 independent control images](2026-12-29-handgi-flat-palms.md), all recognition reports matched the baseline, including hand visibility, claw states and corners. The same comparison also matched on the 2,520 rendered training images. These checks can detect a change in behavior even where an image has no reliable intent label.
- For the [43 palm photos and their reflections](2026-12-27-handgi-palm-retraining.md), clean left-down originals stayed at 28 of 36 on both devices. Reflected left-down frames rose from 22 to 23 of 32 on the GPU and 24 to 25 of 32 on the CPU. No wrong counts increased. The CPU still produced four wrong answers on noisy originals and one on noisy reflections. The clean reflections still had four wrong readings per device. Both devices completed the noisy side-hand and tilt checks without rule violations.
- The gesture runtime passed 61 of 61 checks. Both gesture libraries passed their stability checks. The separate synthetic timing sweep reported no incorrect or duplicate completions and no timing violations in 336 trials. It also reported 107 misses among 272 intended Close trials, including deliberately difficult hold and time-limit combinations. These simulated trials do not measure palm accuracy.
- An offline crop experiment tried 180 combinations of width, rotation, size and light adjustment on each of 60 sampled weak observations from the first recording. Only 15 pictures had any qualifying alternate view, and the best single setting recovered four. These 10,800 additional inferences stayed out of the running application.

## Follow-up on tracked palms

This comparison starts from the **after** column above. It uses the same models, 90% hand presence minimum, gestures and timing. Two checks apply to an apparent open claw on an assigned track. They cannot be used together.

- With a clear side vote, the little finger can start nearer the wrist. Its tip must still reach beyond 1.2 times the wrist-to-middle-knuckle distance and 1.65 times its own wrist-to-knuckle distance. The straight-line length must cover at least 97% of its three bones combined. Both network pairs must support the pose. The other fingers keep the original 1.35 threshold.
- With all four fingers passing the original reach check, a side vote above 50% and below 70% can support the existing lane. All four margins must reach 6 and both reflected sweep margins must be at most −6. A tie or a vote for the other hand cannot qualify. This check cannot assign a hand, change a track or request another crop.

| Left palm down | Before | After | Pictures in interval |
| --- | ---: | ---: | ---: |
| Long sweep | 1,714 | 1,725 | 2,238 |
| Fast sweep | 307 | 307 | 458 |
| Close sweep | 850 | 867 | 1,269 |
| Total | 2,871 | 2,899 | 3,965 |

The little-finger check alone recovered 14 readings in the close sweep. The side check added three more there, 11 in the long sweep and 24 in the earlier recordings. All 52 changes came from **Claw open**. A very flat claw is still a potential conflict for a custom gesture. No other sign was replaced.

The 78 short left-hand windows from 04:50:09 improved from **301 to 309 of 468** at each timing. Eight new successes came from four windows starting at frames 200, 560, 960 and 1,060. Eleven previous successes finished earlier at each timing. None was lost or delayed. Sampling offsets reuse the same frames. The 168 earlier direction trials stayed at 159 successes and the 72 left-only trials stayed at 63.

All 300 saved and factory completion lists and 150 two-palm Practice lists matched the previous build. The three new sweeps still had **25 extra completions** across 18 presentations at each timing. Their first completions and longest gaps were unchanged. Recognition improved on visible hands. These checks cannot recover a missing track.

The 400 independent controls and 2,520 rendered training images retained identical recognition reports. CPU and GPU photo results also matched the preceding build for the palm, profile and tilt checks. This includes the existing misses and wrong answers under noise. All tests used local recordings or synthetic inputs with the camera off.

A fresh DirectML pass over the six original files reproduced all 12,327 final recognition reports and all directional completion times. A visual review of the 52 changed source frames showed the extended left hand in four recordings. The other 19 comparisons used saved tracker measurements. No new network weights were fitted in this follow-up.

### Why a visible palm can still wait

A single left-palm-down Practice binding was tested with the right hand set to **Not present** or **Indifferent**. The 50 combinations paired those two choices with locks of 10, 25, 50, 100 and 150 ms and holds of 75, 100, 150, 200 and 300 ms. All used 55% confidence, a 0.4 s time limit and the same six sampling schedules. Every combination completed at least once in each sweep and schedule. None fired in the face-touch or empty clip.

| Right hand | Lock / hold | First completion in fast clip, full rate | Extra completions in 18 sweeps | Mixed clip, full rate |
| --- | --- | ---: | ---: | ---: |
| Not present | 10 / 75 ms | 12.880 s | 25 | 0 |
| Indifferent | 10 / 75 ms | 7.295 s | 25 | 7 |
| Indifferent | 100 / 300 ms | 7.456 s | 21 | 5 |
| Indifferent | 150 / 300 ms | 9.791 s | 19 | 4 |

**Not present** requires evidence that the second hand is absent. In the fast clip, uncertainty about a second hand prevented the first left reading from completing the gesture. **Indifferent** removes that requirement, including when another hand really is visible. The mixed clip has no labels for intended shortcuts. Its counts illustrate the trade-off. No combination eliminated repeats. The installed settings and shipping defaults stayed unchanged.

## Repeatable checks

Use [the camera-off test project](../../tests/Tlachihuani.HandGI.Checks/) with the verified local models and isolated settings. The [geometry checks](../../tests/Tlachihuani.HandGI.Checks/FlatHandEvidenceChecks.cs) exercise reflection, scale, translation, invalid inputs and clearing reused observations. The [runtime tests](../../tests/Tlachihuani.HandGI.Checks/GestureRuntimeChecks.cs) exercise an actual change of tracker ID, weak and clear second hands, deliberate release and switching from a palm to a claw. Run `--gesture-runtime-regressions`, `--gesture-stability <settings>`, `--gesture-timing-sweep` and `--engine-regressions`. The private video comparisons require the original files and the separate local replay harness.

No live camera, real application shortcuts, installation changes or publication were needed.
