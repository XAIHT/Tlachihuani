# HandGI hand frames and the two-hand hold · 16 December 2026

Ángela asked for four new signs, two for each hand, that frame the corners of a window, and for a hold
that moves and resizes the window while both hands keep two opposite corners. She recorded the signs in
26 photographs and three videos. This work comes after [Tlachihuani 1.7.1](../releases/v1.7.1.md) and is
released in [Tlachihuani 1.8.0](../releases/v1.8.0.md).

## The signs

| Sign | What the camera sees | Corner |
|---|---|---|
| Front Left Hand Frame | Left palm, index pointing right, thumb down | Upper left |
| Back Left Hand Frame | Back of the left hand, index pointing right, thumb up | Lower left |
| Front Right Hand Frame | Right palm, index pointing left, thumb down | Upper right |
| Back Right Hand Frame | Back of the right hand, index pointing left, thumb up | Lower right |

`CornerEvidence` measures them from the hand's joints: a straight index finger within 35° of level, the
thumb apart from it, and at least two of the other three fingers folded. Which hand it is and which side
faces the camera decide the corner. A frame starts on these values and is kept on looser ones, as the
claws are.

The sign classifier has no such sign. In the recordings it called the back of a framing hand **Thumb up**
in 43 % of the readings and the palm of a right one **Thumb down** in 38 %. A hand with a straight index
finger is therefore never a thumb sign or a fist, in Dynamics and in Statics.

## The hold

- `GestureHandCondition` gives each hand only its own two frames. Two locked frames must hold opposite
  corners; the editor and the file reader refuse any other pair and say why.
- `CornerGrip` turns both hands into the window's edges. Both hands use the same gain on each axis,
  between 1.25 and 2.5 screens per camera width or height. Only what both hands share carries the window; the rest
  resizes it. Taking hold, and coming back after a pause, starts from where the window is, so it never jumps.
- `WindowCornerGrab` places the window at display rate. It waits for an application that has not drawn
  the last size, learns the smallest size the application insists on, and keeps part of the window on a screen.
- Opening a hand freezes the window at that first frame. The hold ends after at least three such frames
  and 130 ms. A hand that leaves the camera or is crossed by the other one is waited for, up to 1.2 seconds.
- Windows' own drag cannot resize from two corners, so this hold does not snap.

## The action Resize window

The hold was first an extra of **Move window**. Ángela asked for an action of its own, so the two are not
confused. **Resize window** stands after Move window in the lists and is used only for two locked frames
on opposite corners in every finish stage. The editor refuses Move window for such a gesture and names
the right action. It is the last value of `GestureDesktopAction`, so saved gestures keep their meaning,
and a two-hand gesture saved or exported with Move window becomes Resize window when it is read.
An earlier HandGI cannot read a library that contains the new action.

## Checks

Camera off, visible windows, Release build with 0 warnings and 0 errors, on a 2560 × 1600 screen at
150 % and a 1920 × 1080 screen at 100 %.

| Check | Result |
|---|---|
| `--hand-frame-regressions` | Passed: the signs and what is not one, classifier conflicts, rules, the action and its change from Move window, preset, grip, letting go, Practice, pictures, and owned windows on both screens for a program that ignores the screen's scale |
| `--hand-frame-windows` | Passed: the editor with the preset, and the same windows on both screens for a program that follows each screen's scale |
| `--windows-snap-drag` | Passed: the claw still snaps as the mouse does |
| Window layouts, gesture editor, Practice, optional hands, examples, coordinator, delivery, notifications, runtime, start index, recorded Close, library, decisions, graphs, engine, host, control pipe, release settings, claw, window actions, UI | Passed |

The recorded joints, replayed through the same signs and hold:

| Recording | Camera frames | Result |
|---|---|---|
| Photographs | 416 | Front Left and Back Right recognized; no hold, as each photograph shows one framing hand |
| First video | 916 | Front Left recognized; the right hand's index points up, which is not a frame; no hold |
| Second video | 447 | One hold, Front Left with Back Right, 230 frames; largest step 72 px of 1920 |
| Third video | 764 | One hold, Back Left with Front Right, 525 frames; largest step 124 px of 1920 |

The photographs, videos and joints are private and are not in the repository.

## Found on the way

- A hand sliding out at the camera's edge could be read as letting go. Too little of a hand inside the
  picture now counts as unsure, and the window waits.
- A maximized window of an older program came off wider than the screen. It now fills it.
- The longer names did not fit the gesture editor at its smallest size. The editor's smallest width is
  now 1120 instead of 1000, and the stage list shows a padlock instead of the word Lock.

## Limits

- Ángela used the two-hand hold in her installed HandGI and confirmed that it works. That was before
  Resize window became its own action.
- Only Ángela's hands were measured, in one room and at one distance.
- `--ui-regressions` fails one row-height check of **Last signs** when its window opens on the 100 %
  screen, and `--gesture-timing-sweep` ends with 54 violations. Both do the same in the build from
  before this work, and neither was changed.

[Using it](../handgi.md#move-and-resize-a-window-with-both-hands) ·
[The claw and Windows snapping](2026-12-16-handgi-windows-snap.md)
