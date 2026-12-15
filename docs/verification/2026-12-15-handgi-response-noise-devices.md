# HandGI response, noise and other computers · 15 December 2026

Ángela reported that a correct gesture sometimes did nothing, not even in Practice's sample
window. She asked whether the picture analysis is free of noise and whether recognition and
response can improve. HandGI is open source, so it also has to work on computers without an
NVIDIA card. This work follows [Tlachihuani 1.6.0](../releases/v1.6.0.md).

## What was wrong

- **Practice missed finished gestures.** It read only the newest camera picture each time its
  window updated. A gesture that finished on a picture between two updates was correct but never
  reached the sample window: 9 of the 22 correct gestures in that morning's log.
- **The last check before a live action was stricter than the recognizer.** A noisy last picture
  could refuse a gesture already accepted. That morning's log holds no such case; a check
  reproduces it.
- **Pictures waited for a window timer** before they were judged, usually about 17 ms.
- **Camera grain reached the models.** Each point of their small picture came from a single point
  of the camera picture.
- **Without an NVIDIA GTX 1060 or newer the camera did not start**, unless the user found the
  processor setting in the expert view.

## What changed

- Practice and live control judge every picture, in order, as soon as it has been read: 0.6 ms
  after the models finish. The last check accepts the evidence that completed the gesture.
- The picture is averaged before the models read it: 9 and 4 interpolated points on an NVIDIA
  card, 16 and 4 single pixels on another chip or the processor.
- HandGI chooses its device: an NVIDIA card, else another DirectX 12 chip, else the processor. A
  chip of another maker gets ready while the processor already reads the camera. It takes over only
  if it reads a test picture as the processor does (within 0.005 on a scale from 0 to 1), the
  processor is not more than 20% faster, and no hand has been in view for a second.
- The processor and small chips save work: a second hand is looked for in every third picture, and
  an empty view is read about ten times a second when no camera picture is on screen.
- On those devices the part of a gap between two pictures beyond 1/30 s counts as held time. Two
  readings in a row must still agree.

NVIDIA users keep the timing rules and the device they had.

## The claw and older programs on a second screen

Windows enlarges or shrinks the window of an older program itself. Between two screens with
different scales the claw let such a window down on the wrong screen: taken at the corner of a
100% screen beside a 150% main screen, it landed 851 pixels away, on the main screen. Photographs
of both screens by Shoter show the window exactly where Windows says it is.

The cause, measured on those two screens: Windows decides from the window's place in the program's
own units. It picks the screen that holds most of the window there and applies that screen's scale.
Then it picks again, in real pixels, and draws the window at the scale of this second pick. HandGI
asked in real pixels, and Windows turned those into the program's units with the scale of the
screen under the window's outer corner, often the neighbour.

| Windows' rule, tried on the real screens | Places | As predicted |
|---|---|---|
| Places asked in real pixels | 156 | 156 |
| Every switching point, unit by unit, with Windows asked beforehand | 216 | 214; the other two are exact ties |

The claw now works out the place in the program's own units and asks Windows beforehand which
screen it will pick. While the border between two scales runs through the middle of the window, no
scale can draw some places. The window waits beside them: at most 59 pixels from the hand on these
screens, for a window 560 units wide. Its corner also passes the edge between the screens without
the jump of 160 units that other windows make there. Programs that follow each screen's scale
themselves, and computers whose screens share one scale, keep the path they had.

- On the real screens, a maximized window of each of the three kinds of older programs was taken at
  the second screen's corner, carried to the main screen and back, and let go. It was never a pixel
  away from the lock shape. Finding a place takes about 0.01 ms.
- On 590 simulated layouts of two and three screens, from 100% to 300%, all 179,950 places are right
  at once. The simulation must first repeat the wrong places measured on the real screens.
- When the farther screen has the higher scale, it shares units with the main screen, and a small
  window can mean either. No such pair of screens was at hand. There HandGI looks where the window
  was drawn and places it again if Windows decided otherwise; 506 simulated layouts pass.

## Measurements

All on one laptop: GeForce RTX 4070 Laptop, the Intel Arc chip built into its processor, and that
processor alone. Six recordings hold seven actions. They were replayed as recorded and with noise
added. The gestures are the quick ones HandGI ships (25 ms lock, 100 ms holds).

| Picture | Before, NVIDIA | NVIDIA | Intel chip | Processor |
|---|---|---|---|---|
| As recorded | 7 | 7 | 7 | 7 |
| Grain | 5 | 7 | 7 | 7 |
| Strong grain | 1 | 7 | 7 | 7 |
| Blotches | 7 | 7 | 7 | 7 |
| Dim | 1 | 7 | 7 | 6 |
| Dim with grain | 0 | 6 | 5 | 5 |
| **Recognized of 42** | **21** | **41** | **40** | **39** |

No run produced an action that was not in the recording.

A slow computer, imitated by giving the processor fewer pictures a second (as recorded, grain and
dim, of 7 each):

| Pictures a second | Without the slow-picture rule | With it |
|---|---|---|
| 15 | 7, 5, 5 | 7, 5, 6 |
| 10 | 4, 3, 3 | 7, 5, 5 |
| 7.5 | 4, 2, 2 | 4, 3, 3 |

At 7.5 pictures a second the calmer gestures of 8 December reach 6, 5 and 5 of 7. Below about ten
pictures a second, hold each sign a little longer or raise the gesture's time limit.

| While following a hand | Time for one picture |
|---|---|
| NVIDIA card | 6 ms |
| Intel chip | 17 ms |
| Processor | 24 ms |
| Four of its small cores only | 35–37 ms, 27–28 pictures a second |
| Two of its small cores only | 42–54 ms, 19–24 pictures a second |

The Intel chip and the NVIDIA card answered the test picture within 0.0000015 of the processor. An
imitated chip that reads colours wrongly was 0.032 to 0.033 away and stayed out. The processor read
the first picture after 0.17 to 0.28 seconds. The Intel chip was ready after about a second, and
after 14 seconds the first time, when Windows prepares its programs.

## Checks

- All 20 HandGI check groups pass on the final source, in visible windows on the main screen and
  with the camera off: delivery, coordinator, runtime (59 rules), engine, decisions, start index,
  recorded close, claw, graph, editor layout, optional hands, notifications, library, Practice at
  two scales, window layout, window actions, host, background service and user interface. The window
  actions also pass on the second screen, where they failed before.
- The final build replayed the six recordings as recorded and with strong grain, with the shipped
  and the December gestures, on all three devices: 84 of 84 actions, none false.
- Ángela practiced with her camera on the installed build that afternoon: 6 of 6 correct gestures
  (Next Page, Minimize Window twice, Prev Page three times) showed their action in the sample
  window. HandGI read 30 pictures a second and logged no warning or error.
- She then installed a build of the final source, used it with her camera and reported that
  everything works. In Practice all 22 recognized gestures showed their action. With hand control
  on, the claw took hold of a window 9 times, Page Down was pressed 8 times and Page Up 3 times,
  Minimize Window acted 5 times, Open Start 3 times and Thumb up twice. HandGI read 30 pictures a
  second, about 48 ms from the picture to the decision, and logged no warning or error.
- The self-test passes on the NVIDIA card and on the processor. On the Intel chip one part fails,
  learning your own signs: its sums over 256 examples at once are up to 4% away from exact
  arithmetic. HandGI therefore learns on the processor there. Reading learned signs, one hand at a
  time, the chip is exact.

## Not covered

- No other real computer and no AMD or Qualcomm chip. The log of the live use does not record on
  which screen a window was held, or whether Windows was scaling it.
- The old timing sweep check fails as it did before; it was written before the lock time existed.
- On a second screen with another scale the user interface check fails, in code this work did not
  change: **Last signs** keeps the line height of the main screen.
- A window that follows each screen's scale itself still jumps 160 units when the claw carries its
  corner to the left over the edge between two screens side by side, also when both have one scale.
