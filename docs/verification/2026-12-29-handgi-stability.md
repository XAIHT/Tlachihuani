# HandGI gesture stability · 29 December 2026

HandGI sometimes lost a confirmed pose after one uncertain picture. In other
cases a hand stayed visible and a gesture stopped accepting new attempts.
These checks compare the original 1.14.1 matcher with the revised source.
The work changes sequence timing and repeat suppression. The camera settings,
recognition thresholds, trained weights and shipped gesture library are unchanged.

## What the recordings showed

Five recordings supplied on 29 December contained 12,647 pictures. Nine
earlier recordings added 6,220 pictures. The newest of those nine had no
gesture labels. The five new clips were reviewed visually and decoded locally
at 20 fps. The tracker processed 1280 × 720 BGRA pictures downsampled from
1920 × 1080 using area interpolation. The replay used DirectML and checked
for a second hand on every picture.

| Recording in capture order | Pictures | What to look for |
| --- | ---: | --- |
| 00:23:01 | 1,678 | Repeated right palm and fist, then ordinary movement |
| 00:24:48 | 1,217 | Right hand turning from back to palm, then a hair adjustment |
| 00:25:57 | 1,301 | Left palm down at several heights and angles |
| 00:27:09 | 1,074 | Everyday movement around the face and hair |
| 00:28:16 | 7,377 | Several poses, both hands and transitions |

Both matchers received the same tracked observations and original picture
timestamps through `AppController.Sample`. Each clip ran at full rate, then
with every second and every third picture retained at all possible offsets.
The five reduced schedules used slow-picture compensation. They simulate
skipped observations after tracking. They do not measure how a camera or GPU
would track the same motion at another rate. No camera or desktop actions
were used for these replays.

With the seven shipped gestures and, separately, nine enabled gestures from a
pre-reset backup, the ordered list of completed actions was unchanged at full
rate on all 14 recordings. In one older recording a few reduced schedules
reported one extra raw Resize completion while a grip was already active.
The number of actual locks and releases in the grip simulation was unchanged.
The separate 1,110-picture resize check kept one lock from minimum to maximum
window size.

## Horizontal palms

Neither gesture library bound a horizontal palm. To measure these signs in
isolation, four temporary one-stage gestures used 55% confidence, a 25 ms lock,
a 100 ms hold and **Indifferent** on the other hand. They had no desktop action.
The matcher restarted for each visually selected interval. A hit means at
least one completion of the expected sign. An extra is another completion of
that sign in the same interval. This counts recognition events, not necessarily
the number of actions the person intended.

| Selected intervals across six schedules | Original hits | Revised hits | Original extras | Revised extras |
| --- | ---: | ---: | ---: | ---: |
| Left palm down | 51/60 | 51/60 | 26 | 14 |
| Right palm down | 30/30 | 30/30 | 17 | 3 |
| Left palm up | 6/6 | 6/6 | 0 | 0 |
| Right palm up | 12/12 | 12/12 | 17 | 6 |
| **All new intervals** | **99/108** | **99/108** | **60** | **23** |
| Earlier palm intervals | 60/60 | 60/60 | 39 | 9 |

In the new positive intervals neither matcher produced another direction.
Both produced five unwanted matches across 42 control replays, all during
a hair adjustment in the second recording. In the earlier intervals there
were four other-direction completions during a right-palm-up example in both
builds. Do not interpret these results as error-free recognition.

For the left-only Practice example, the other hand had to be **Not present**.
Of 675 timing combinations, the selected example uses a 10 ms lock and
75 ms holds. At full rate both matchers found 9 of 10 intervals, with extras
falling from 5 to 2. Across all schedules hits stayed at 51/60, extras fell
from 24 to 13 and neither matcher fired on the 42 control runs. This
configuration was selected on these recordings. It needs independent testing.

Six misses came from the same low pose at about 49.5–50.9 seconds in
recording three. The tracker supplied no qualifying left-palm-down reading
there. Three reduced schedules had only one qualifying observation in their
interval. Extending a hold cannot recover an unseen hand. Loosening the fist
test in a separate experiment changed some Minimize results to Maximize, so
that change was discarded.

### Repeating the interval selection

Frame indices are zero-based and inclusive. The schedule starts at the
interval's first index plus its offset.

| Recording | Expected | Intervals |
| --- | --- | --- |
| 3 | Left down | 94–155, 210–253, 270–383, 498–550, 575–614, 638–779, 786–882, 908–978, 990–1018 |
| 5 | Left down | 1323–1350 |
| 5 | Right down | 65–100, 165–244, 349–390, 440–483, 1136–1174 |
| 5 | Right up | 692–788, 811–1080 |
| 5 | Left up | 1400–1630 |
| 1 through 5 | No intended gesture | 1 · 0–40, 412–525, 1640–1677 / 2 · 940–1216 / 3 · 1030–1300 / 4 · 0–1073 / 5 · 7345–7376 |

## Next Page

In recording two, a competing **Present** stage kept an attempt open from
about 4.75 to 48.06 seconds. The original saved library showed two starts
in the whole clip. The revised matcher showed 16. A preparation alone can
no longer inherit another gesture's clock or hold the first sign's timer
still after that sign fades. A matching open claw can also leave a page
turn eligible until the next picture, strictly under 80 ms later. The
correct hand, track, claw and named sign must agree before its own hold begins.

| Library in the revised matcher | Original timing at full rate | Optional preset at full rate | Original timing over six schedules | Optional preset over six schedules |
| --- | ---: | ---: | ---: | ---: |
| Pre-reset backup | 0 | 5 | 2 | 28 |
| Shipped | 2 | 3 | 13 | 21 |

The saved Next Page had a 0.2 s limit and 50 ms holds. The optional preset
increases that limit to 0.75 s. Both use a 25 ms lock, with **Back of the hand**
then **Open hand** on the right. The shipped gesture also has a preparation,
100 and 200 ms holds and a 0.5 s limit. Replacing it changes more than the
limit. The original and revised matchers both obtained five and three
full-rate matches respectively with the optional preset in the two libraries.
The full-rate increase comes from the preset. Replacing only Next Page in
each isolated library left completion lists unchanged in the other 13 clips
at all six schedules.

Both examples were exported and imported with the HandGI library. They
start off. The left-hand example has no assigned action. In **Dynamics**
use **⋯ → Import gesture…**, select the row and choose **Practice**. Keep
the original Next Page off if enabling its replacement.

## Camera-off regression checks

Run [the checks executable](../handgi.md) in the
[visible development console](../development-execution.md) with an isolated
data directory. The new `--gesture-stability config/HandGI.ReleaseSettings.json`
check follows linear paths in a library and keeps all enabled gestures in
competition. It runs at 15, 20, 24, 30 and 60 fps with slow-picture credit
both off and on. The saved library was tested separately from a private copy.

| Test | Original | Revised |
| --- | ---: | ---: |
| Clean sequences | 160/160 | 160/160 |
| One uncertain picture per sign | 35/160 | 160/160 |
| Quick second completions after release | 40/160 | 160/160 |
| Unwanted completions after interrupted release, flash, changed track, wrong pose or lost hand | 0/800 | 0/800 |

The revised matcher can recover one isolated uncertain reading after
confirmation on a short inherited lock. Both adjacent intervals are excluded
from the hold. A compatible blurry picture of the same hand does not count
as release for a one-shot gesture. A **Present** preparation can settle during
release without giving the next sign any hold credit. A lost modifier hand
still releases the key.

A separate local simulation replayed 524,288 seeded timelines per library,
25,169,784 observations per build. It varied sampling phase, 15–60 fps,
up to 20% timing jitter, confidence, dwell and slow-picture credit. The
four positive cases included clean input, an uncertain picture, a score
dip and early uncertainty. Single flashes, lost hands, changed tracks and
conflicting finishes were negative controls.

| Simulation | Original single matches | Revised single matches |
| --- | ---: | ---: |
| Shipped positive timelines | 140,227/262,144 | 155,937/262,144 |
| Saved positive timelines | 144,707/262,144 | 159,627/262,144 |
| Negative timelines with an action | 0/524,288 | 0/524,288 |

All previously successful simulated timelines remained successful. There
were no duplicates or wrong actions in that simulation. These are generated
observations, not labelled performances or a live accuracy estimate.

The runtime checks passed 60/60 and the decision checks passed 32/32.
The timing sweep previously expected dropout recovery with zero tolerance
and counted time spent holding a sign against the transition limit. It now
tests explicit tolerance, strict rejection, the supported intervals around
one missed picture, and transitions of 760 and 1,100 ms. All 336 timing trials
met their rules. The summary's 107 missed Close results out of 272 include
deliberate rejections and sampling boundaries. No incorrect or duplicate
actions occurred in that sweep.

Sign tuning, shipped definitions, start indexing, coordinator, delivery,
simulated Tab sessions, tilt, grip, claw, hand frames, owned windows and
processor, Intel Arc and NVIDIA engine checks also passed. Only one display
was available. The optional claw photograph test had no landmark file.
The recordings, saved gestures and local replay harness are outside the
repository's tracked files. These checks do not cover a live camera session
or other people's hands.
