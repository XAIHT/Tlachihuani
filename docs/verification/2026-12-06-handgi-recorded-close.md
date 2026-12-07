# HandGI recorded Close verification · 6–7 December 2026

Five supplied recordings show one right-hand open palm followed by one fist in each
clip. The four later recordings vary the hand's position, the time spent holding
the palm, and what the other hand is doing. All five were decoded locally at
1920 × 1080, using the original presentation timestamps. The camera stayed off.

## From pixels to a Close

The expected intervals below were marked by inspecting the recordings before
running the corresponding classifier checks. Each pass starts fresh hand tracking
and a fresh gesture matcher. A pass requires exactly one eligible Close in the
marked interval and no other action anywhere in the recording.

| Recording suffix | Frames | Expected Close, source seconds | Observed Close, source seconds |
|---|---:|---:|---:|
| 23_25_31 | 125 | 2.75–4.00 | 2.881 |
| 23_43_01 | 189 | 2.20–3.83 | 2.481 |
| 23_43_22 | 128 | 2.36–4.08 | 2.689 |
| 23_43_33 | 99 | 0.96–2.55 | 1.233 |
| 23_43_45 | 100 | 1.47–2.54 | 1.681 |

All five clips passed 100 full-pixel replays apiece on DirectML. Across 64,100
inferred frames there were 500 eligible Close completions, zero extras and zero
misses. Playing the recorded observations consecutively for 20 laps, with one
matcher and no reset between clips, also produced exactly 100 expected actions.

The baseline missed the opening stage in the first clip. A visible, extended
hand gave similar neural scores for an open palm and an unclassified hand. The
updated detector checks the tracked finger joints when these two labels compete.
On the final clip, the fixed 1.5-second clock expired while the fist was being
confirmed. The optional opening-pose pause let the matcher confirm the fist on
the same track at 1.681 seconds. The configured hold on each sign stayed at 200 ms.

In the recording with the second hand giving a thumbs-up, the right palm was
still visible at frame 40. Its usual crop gave 55% right-handedness, below the
70% threshold. Another crop of the same frame measured 75.5% and agreed with
the existing track's palm landmarks. Keeping that measured observation recovered
the previously missed opening under frame loss. In the final recording one
ambiguous frame is still discarded. The gesture completes from the other frames.

The final preset passed **735/735** timing variations of the measured observations,
with zero extra actions. These varied playback speed from 0.85× to 1.15×, sample
rates from 10 to 20 fps, sampling offsets, jitter, and dropped observations.
Each of the five recordings was scored against the same visual labels at every rate.

The shipped **Close with right hand** preset uses 51% confidence and the opening-pose
pause. In `23_43_01`, an independently authored two-hand sequence also fired
with the left thumb up through both stages. The same sequence stayed silent on
the original film with the required thumb absent. Replaying horizontally mirrored
pixels with a left-hand preset exercised the opposite lane.

The wrong hand, the reversed sequence, an open palm alone, a fist alone, and
the missing required thumb each produced zero Close events. The dynamic matcher
also passed 44 camera-off regressions including shared starts, branches,
timeouts, and releasing a gesture before it can fire again.

## Reproducing the checks

The camera-off checks executable accepts `--gesture-video-repeat` with decoded
BGRA frames, one source timestamp per line, and an exported `.handgi.json`
definition. Its `passes.jsonl` records every actual completion and timestamp.
The optical replay never sends desktop input. `--gesture-explorer-video` feeds
measured observations through the resident Windows service in the signed-in user's
session and checks a disposable Explorer window separately.

In five separate resident-service runs, one for each recording, the measured
observations triggered Alt+F4 and closed the dedicated File Explorer window.
Settings and Practice were closed. The HUD showed the gesture. Each test verified
that its window disappeared before cleanup and that all previously open Explorer
windows kept their handles and locations.

The supplied videos were read locally from their original files. The frame
timestamps, detailed hand observations and per-run results are in local test
artifacts. The generated uncompressed pixel copies were removed after verification.
These five performances cover a particular Close gesture by one person.

Two research references informed the checks. MediaPipe exposes separate hand
presence, handedness and landmark outputs, which lets us test uncertain poses
independently of a lost hand. The Jester gesture benchmark includes both inactivity
and unrelated movements as negative cases. This local verification likewise
checks incomplete and unrelated inputs for unwanted actions.
[MediaPipe Hand Landmarker](https://ai.google.dev/edge/mediapipe/solutions/vision/hand_landmarker) ·
[Jester dataset paper, ICCV Workshops](https://openaccess.thecvf.com/content_ICCVW_2019/papers/HANDS/Materzynska_The_Jester_Dataset_A_Large-Scale_Video_Dataset_of_Human_Gestures_ICCVW_2019_paper.pdf)
