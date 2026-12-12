# HandGI claw grab and Lock · 11 December 2026

Ángela asked for a way to hold and move what is on the screen with the hand. A claw
sign closes on the active window's top-left corner; a shape is drawn at that corner
for as long as the window is held; the window follows the hand in the same direction
and at the same speed; and it is let go when the index finger and the thumb separate.
She also asked for a **Claw** sign in the catalog, pictures for every sign in the
selection boxes, and a **Lock** checkbox for each sign. Ten photographs of her right
hand (three closed claws, seven open) are the reference for the sign. This work ships in
[Tlachihuani 1.5.0](../releases/v1.5.0.md).

## Research

### Measuring the claw

MediaPipe's hand model returns 21 landmarks per hand; the thumb tip is landmark 4 and
the index fingertip landmark 8. Sources: [MediaPipe hand tracking](https://research.google/blog/on-device-real-time-hand-tracking-with-mediapipe/)
and the [Hand Landmarker guide](https://developers.google.com/edge/mediapipe/solutions/vision/hand_landmarker).
The distance between the two tips changes as the hand moves toward or away from the
camera, so it is divided by a length of the hand itself. HandGI divides the gap by the
larger of two lengths: wrist to middle knuckle, and 1.5 × the knuckle width (index to
little-finger knuckle). A palm turned sideways keeps its length and a hand pointing at
the camera keeps its knuckle width, so one of the two is always usable.

On Ángela's photographs the gap measured 0.11–0.17 hand lengths for a closed claw and
0.36–0.85 for an open one. Median per photograph: 0.11, 0.12 and 0.17 closed; 0.71,
0.81, 0.76, 0.62, 0.43, 0.36 and 0.53 open.

### Separate start and stop thresholds

Meta's hand-tracking grab measures the same thumb-tip-to-index-tip distance and uses a
different threshold to start and to stop, so the grab does not flicker when the hand
sits near the boundary; its palm grab starts at 90% finger curl and lets go below 85%.
Source: [Meta grab specifications](https://developers.meta.com/horizon/design/grab_specs/).
Ultraleap recommends a release value below the activation value for both pinch and
grab. Sources: [Ultraleap pinch and grab detection](https://docs.ultraleap.com/xr-and-tabletop/xr/unity/plugin/features/pinch-and-grab-detection.html)
and the [Pinch Detector](https://docs.ultraleap.com/xr-and-tabletop/xr/unity/plugin/features/pinch-detector.html).

HandGI starts a **Claw closed** at a gap of 0.22 or less and keeps it up to 0.32. It
starts a **Claw open** at 0.33 or more and keeps it down to 0.27. Every closed
photograph is below 0.22 and every open one above 0.33.

### Letting go without dragging the window

The movement that confirms a selection also moves the tracked hand. Wolf et al.
analysed this "Heisenberg effect" of spatial interaction ([CHI 2020 paper](https://www.uni-ulm.de/fileadmin/website_uni_ulm/iui.inst.100/institut/mitarbeiterbereiche/wolf/HeisenbergCHI20.pdf)),
and a 2026 study attributes 71.86% of direct bare-hand selection errors to it
([arXiv 2602.01061](https://arxiv.org/abs/2602.01061)). Releasing has the same
problem: a Unity issue reports objects that keep moving after a pinch is released
([Unity issue](https://issuetracker.unity3d.com/issues/xr-hands-object-continues-to-move-after-pinch-release-in-hand-tracked-interactions)).

HandGI therefore stops the window on the first camera frame in which the claw is
measurably opening, and leaves it where it was last held. The release itself is
confirmed only after two opening frames spanning at least 60 ms (the third frame at
30 fps), so one noisy frame cannot drop the window. The window follows the palm centre
(wrist and the four knuckles), not the fingertips, so opening and closing the fingers
barely moves it.

### Smoothing the hand

Hand landmarks jitter by a few pixels from frame to frame. The One Euro filter
(Casiez, Roussel and Vogel, CHI 2012) changes its cut-off with speed: low at rest to
remove jitter, higher in motion to keep lag small. Its authors recommend tuning the
minimum cut-off around 1 Hz for a still hand, then the speed coefficient for fast
movement. Source: [1€ filter](https://cristal.univ-lille.fr/~casiez/1euro).
HandGI filters the palm centre with a 1 Hz minimum cut-off, a speed coefficient of 10
(in camera-frame widths per second) and a 1 Hz derivative cut-off.

### The window's real corner

Windows 10 and 11 windows have invisible resize borders. `GetWindowRect` includes
them; `DwmGetWindowAttribute` with `DWMWA_EXTENDED_FRAME_BOUNDS` returns the visible
frame, in physical pixels. Sources: [GetWindowRect](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getwindowrect)
and [The Old New Thing, 26 March 2012](https://devblogs.microsoft.com/oldnewthing/20120326-00/?p=8003).
OpenJFX moved its window bounds to the same attribute in January 2026
([JDK-8372415](https://mail.openjdk.org/pipermail/openjfx-dev/2026-January/058704.html)).

HandGI draws the lock shape at the visible frame's top-left corner and moves the
window by its visible frame. Those calls run per-monitor DPI aware, so positions are
physical pixels and the shape stays on the corner at 100% and 150% scaling. On
Windows 11 the shape follows the window's own corner rounding.

### Direct manipulation elsewhere

Apple Vision Pro moves a window by pinching its window bar, dragging, and letting go
([Use gestures with Apple Vision Pro](https://support.apple.com/117741)). HandGI's
grab is the same hold, move and let go, with a claw. There is nothing to point at
first: the target is always the active window, as for every HandGI window action.

## Implemented behavior

### Claw signs

Two signs join the catalog. **Claw open**: thumb tip apart from the index tip, the
other fingers up. **Claw closed**: thumb tip on the index tip, the other fingers up;
this is the grip. Both are measured from the hand's landmarks rather than recognized
by the sign model. They need at least two of the middle, ring and little fingers up
(fingertip at least 1.15 × as far from the wrist as that finger's middle joint), so a
fist or a loose hand is never a claw. A fingertip just past the edge of the camera
picture still counts, up to one knuckle width outside; the middle joint must be in
view. A hand whose thumb tip, index tip or knuckles cannot be measured is neither.

A wide-open hand can show both **Claw open** and **Open hand**, so the editor does not
accept them as two alternative branches from the same stage.

### Pictures for every sign

Every sign and hand condition has a small vector picture: in the four sign lists, with
a one-line description in the open list; inside the diagram's nodes; and on the Lock
checkboxes. The right hand is drawn as the camera preview shows it and the left hand is
its mirror. **Claw open** and **Claw closed** are drawn as one movement: the same three
fingers up, the ring between thumb and index open or closed.

### Lock

Each stage has a **Lock** checkbox for each hand, beside its hold time. Lock belongs
to a sign, not to a gesture: it keeps hold of what the gesture grabbed while that hand
keeps its sign.

- Lock is offered only in a finish stage and only for a hand sign, never for Present,
  Not present or Indifferent.
- A gesture with a Lock must use the **Move window** action.
- Lock is saved and reloaded with the gesture. It is written only when it is on, so a
  gesture without Lock saves exactly as before. Older libraries load unchanged, with Lock
  off. A locked node in the diagram carries a padlock badge.

### Grabbing the active window

When a gesture with a locked sign finishes, for example
**Indifferent / Claw open → Indifferent / Claw closed** with the right hand's Lock:

1. HandGI grips the active window at its visible top-left corner and draws the lock
   shape there: a teal bracket around the corner with a padlock.
2. While the claw stays closed, the window follows the palm in the same direction. On
   11 December, moving the hand across a tenth of the camera view moved the window a
   tenth of that screen's working area; since 12 December the camera's edges are the
   screen's edges (see [Knowing the camera's limits](#12-december-2026--knowing-the-cameras-limits)),
   and the old mapping remains only for a hand whose joints cannot tell its room. The
   window is moved at the display's refresh rate and eases into each new position over
   about 28 ms.
3. Opening the claw stops the window at once and turns the shape amber. The window is
   let go on the third opening frame; the shape fades with its padlock open.
4. A hand that leaves the camera freezes the window and greys the shape. After 0.4 s
   the window is let go, or after 1.2 s if the hand left through an edge of the camera
   (since 12 December). The same hand returning in time picks the grab up again from
   where it stopped, without a jump.
5. A maximized window is restored first. Once two consecutive camera frames agree on the
   restored window's size and borders, it is peeled off at the working area's corner and
   then follows the hand.
6. At least 160 × 48 pixels (at 100% scaling) of the window stay on a screen.
7. Switching to another application lets the window go. One grab lasts at most two
   minutes.
8. While a window is held, other gestures do not act: a completed gesture is logged
   and ignored until the window is let go.

The on-screen status reads **Window held. Move your hand to move it; open the claw to
let it go.** while held, and names the reason when it lets go.

### Practice

Practice shows the claw reading for each hand (for example **Claw closed · gap 0.14**)
and instructions for both claw signs. Its sample window follows the same grab: held,
gliding, letting go, waiting for the hand, placed, with the lock shape and the camera map
on its corner. Practice never moves a real window.

## Verification

All checks ran camera-off in visible consoles on Ángela's desktop (150% primary
display, 100% secondary display). The photographs were converted to landmarks only;
neither the images nor the landmark file are committed.

| Check | Result |
|---|---|
| `--claw-grab-regressions` with the landmarks of the ten photographs | PASS: 3 closed and 7 open claws read correctly in every frame; claw evidence and hysteresis bands; Lock rules, saving and reloading; runtime latch; grab tracking; One Euro filter; sign and lock-shape galleries |
| `--claw-grab-demo`, twice, the second time after the maximized-window fix | PASS: an owned window grabbed, moved along an arc and photographed while held, with the lock shape on its visible corner (932, 369 physical). The hand drifted while the claw opened; the window was placed exactly where it was last held |
| `--claw-editor-preview` | PASS, 12 checks: both claw signs in all four lists, a picture beside every sign, Lock offered only in a finish stage and never for an Indifferent hand, ticking Lock locks the right hand's Claw closed, the gesture can be accepted |
| `--gesture-window-regressions`, seven consecutive runs after the maximized-window fix | PASS: native grab at the visible corner at gain 1, freeze while letting go, a maximized window peeled off at the working area's corner with the lock shape on that corner, a focus change ends the grab. Two earlier runs stopped before the grab, at the existing Restore check, because another window took the focus during the test; repeated, they passed |
| `--gesture-graph-layout 96dpi`, `--gesture-practice-layout 96dpi` and `desktop` | PASS |
| Runtime, graph, library, optional-hands, coordinator and UI regressions | PASS |

The last full run of all eleven checks above passed. One change came after these runs: Lock
is now written only when it is on (see the last item below). All of these checks, and the
release first-run check, passed again on 12 December with that change and the camera-limit
work (see below).

Found and fixed while testing:

- **Fingertips above the picture.** In the sixth photograph the raised hand reached the top
  of the camera picture: the middle and ring fingertips were 27 and 31 pixels above it, so the
  open claw was read as having no raised fingers. A fingertip up to one knuckle width outside
  the picture now counts, as long as its middle joint is in view.
- **150% display scaling.** A grabbed window moved 1.5 times too far when the process moving it
  was not DPI aware. Every grab call now works in physical pixels.
- **Maximized windows.** One early run read the restored window while Windows was still
  restoring it. The grab now waits until two consecutive frames agree on its size and borders.
- **Smoothing at rest.** The filter settles the last pixel or two while the hand is still, so
  "where it was last held" is the position just before the claw opens.
- **Release settings check.** Found after the runs above, while checking the release build. Its
  first-run check compares every saved gesture, field by field, with
  `config/HandGI.ReleaseSettings.json`, which was made before Lock existed. Lock was written in
  every stage, even when off, so that check would have failed. Lock is now written only when it
  is on, so a gesture without Lock saves exactly as before.

Local evidence (not committed): the sign gallery and lock shapes in
`artifacts/claw-build/run17/claw/`, the held-window photograph
`artifacts/claw-build/run16/demo/grab-holding.png`, and the editor photograph
`artifacts/claw-build/run12/editor/claw-editor-screen.png`.

Not yet verified: a live grab with Ángela's camera and hand. The photographs set the
thresholds for her hand, camera and lighting; other hands, cameras and lighting need
live testing. Grabbing a window that runs as administrator was not tested; Windows
does not let a program without those rights move it.

## 12 December 2026 · Knowing the camera's limits

Ángela found that a grab could end with no visible reason. She closed the claw near the
camera's top-left while the window sat low on the right of the screen. Her hand reached the
edge of the camera long before the window reached the edge of the screen; her fingertips left
the picture, the claw could no longer be measured, and 0.4 s later the window was let go. It
looked like HandGI losing her hand, but the hand had left the camera, and nothing on the
screen showed where the camera's edges were.

### Options

| Option | Decision |
|---|---|
| 1. A faint grid that maps the camera's edges onto the screen while the claw is closed (Ángela) | Kept, made small: the **camera map** in the held window's corner shows the camera's edges and the hand without covering the screen |
| 2. Put the window at once where the hand is, in percent of the camera view (Ángela) | Not used as such. It is the absolute mapping of Kinect's physical interaction zone and Leap Motion's interaction box, but closing the claw would make the window jump, the worst moment for a jump. The same goal is reached without the jump: the camera's edges are the screen's edges, anchored where the claw closed |
| 3. Show the camera's picture faintly on the screen (Ángela) | Rejected by Ángela for privacy: in a meeting with a shared screen, the camera's picture could be broadcast for a moment. The grab draws only shapes computed from the hand's joints, never the picture |
| 4. Keep the window moving while the hand is at the camera's edge (added) | Used: rate control at the edge of the input space, as RubberEdge does at the edge of a touchpad and as workspace drift control does for haptic devices |

Sources: Casiez, Vogel, Pan and Chaillou, *RubberEdge: Reducing Clutching by Combining
Position and Rate Control with Elastic Feedback*, UIST 2007
(<https://arxiv.org/pdf/0804.0556>, <https://hal.archives-ouvertes.fr/hal-00269408>); Conti and
Khatib, workspace drift control (<https://cs.stanford.edu/people/conti/workspace.html>);
Microsoft, Kinect for Windows 1.8 human interface guidelines, physical interaction zone
(<https://learn.microsoft.com/en-us/previous-versions/windows/kinect-1.8/hh973078(v=ieb.10)>);
Leap Motion `InteractionBox`
(<https://docs.ros.org/en/indigo/api/leap_motion/html/classLeap_1_1InteractionBox.html>); Unity XR
Hands gesture design
(<https://docs.unity3d.com/Packages/com.unity.xr.hands@1.5/manual/gestures/gesture-design.html>);
Ultraleap design principles
(<https://docs.ultraleap.com/xr-guidelines/Getting%20started/design-principles.html>); Meta,
hand tracking limitations and mitigations
(<https://developers.meta.com/horizon/design/hands-limitations-mitigations/>). The tracking
guidelines agree on two points used here: show people where tracking ends, and give a hand
that leaves the tracked space time to come back.

### What changed

1. **The camera's room, from the joints.** Every camera frame, HandGI measures how far each
   hand can move left, up, right and down before the camera stops seeing what a held sign
   needs. For a claw: the thumb tip, the index fingertip and the index, middle and little
   knuckles inside the picture, the wrist up to one knuckle width outside it (exactly the
   rule the claw reading uses). For any other sign: every joint inside the picture.
   (`FrameRoom`, carried by `HandFrame`, the gesture observation and the gesture sample.)
2. **The camera's edges are the screen's edges.** When the grab starts, each axis gets a map
   anchored at the hand's place and the window's place. The hand's room to each side, less
   0.02 for the smoothing lag and a 0.07 band, matches the window's room to that side of the
   working area that holds its corner. The gain toward each side stays between 0.5 and 3 times
   the 11 December mapping, so a still hand keeps the window still and a small movement never
   throws it. With less than 0.2 of the camera's room on an axis, or no measurement, that axis
   keeps the 11 December mapping. (`CameraReach`.)
3. **The edge band glides.** In the band just inside the camera's limit, the window keeps
   moving toward that edge at up to 0.8 screen widths or heights per second, growing with the
   square of the depth. The map starts again where the window is after every glide step, so
   it never jumps; the glide crosses onto other screens and stops at the last screen's edge,
   where it is no longer reported. A claw closed inside a band must first go deeper than where
   it closed, so closing the claw near an edge never sets the window gliding by itself.
4. **The camera map** is drawn inside the held window's corner, next to the lock shape: its
   outline is where the camera stops seeing the claw, the dashed frame inside is the range
   that spans the screen, and the dot is the hand: teal inside the frame, amber in the band.
   The side being pushed turns amber; the side the hand left through turns red, with a red
   ring for the hand. Only these shapes are drawn.
5. **Leaving through an edge.** A hand last held within 0.06 of a camera limit and then lost
   left through that edge. The message names it (*Your hand left the camera on the left. Bring
   it back to keep moving the window.*), and the grab waits 1.2 s instead of 0.4 s. A hand lost
   in the middle of the picture is still let go after 0.4 s.
6. **Practice** uses the same map, with its practice area as the screen.

The room is computed at run time and never saved: gestures, profiles and the release
settings file are unchanged.

### Checks, 12 December

All camera-off, in visible consoles on Ángela's desktop (2560 × 1600 at 150%), build and
checks in `artifacts/claw-build/run19`.

| Check | Result |
|---|---|
| `--claw-grab-regressions` with the photographs' landmarks | PASS: every earlier check, and: each side of the room is how far the claw slides before it can no longer be measured, to the pixel (one pixel less is measured, one more is not), and the same for the whole hand; the room travels with the hand frame. No jump when the claw closes; the camera's usable corners put the window flush with the screen's corners; gains stay within 0.5–3×; the band glides only past where the grab began; a map made while gliding carries the glide on; the glide stops at the last screen edge; a stalled camera cannot throw the window. Limits measured on every frame, mirrored, shared by two hands; a hand leaving through an edge is waited for 1.2 s, one lost mid-picture 0.4 s. Practice's sample window glides to its area's edge and names the edge the hand left through. Camera-map gallery |
| `--gesture-window-regressions` | PASS, with a new test on a real window: grabbed low on the right with the hand near the camera's top-left, it did not move when the claw closed; the hand in the top-left band glided it flush to the screen's top-left, the message saying *up and left*; the hand at the camera's usable bottom-right brought it to the screen's bottom-right; a hand gone through the left edge for 1 s was named and waited for; it came back elsewhere and the window did not jump; gone through the top edge, the window was let go after 1.2 s. The 11 December grab, without a measured room, still moves at gain 1 |
| `--claw-grab-demo` | PASS: held, photographed with the camera map, placed where last held |
| `--release-settings` and `--release-settings-package config\HandGI.ReleaseSettings.json` | PASS: the 1.4.0 release settings still load field by field (1 profile, 3 gestures). The package check reads the file from a release package's `Setup` folder; run from a plain build it stops before testing anything, so it was run with the file placed there |
| `--gesture-graph-layout 96dpi`, `--gesture-practice-layout 96dpi` and `desktop` | PASS |
| Runtime, graph, library, optional-hands, coordinator and UI regressions | PASS |

Local evidence (not committed): `artifacts/claw-build/run19/claw/camera-map-150.png` (the
camera map in each state), `artifacts/claw-build/run19/window-test-live.png` (the real
window during the new test) and `artifacts/claw-build/run19/demo/grab-demo-held-camera-map.png`.

### Limits

- Not tried live with Ángela's camera and hand.
- The room is measured for the hand as it is. The map takes it when the grab starts, when the
  hand comes back and after each glide step. A hand that comes closer to the camera, or moves
  away from it, during a grab changes its room, and the map follows only at its next restart.
- The room assumes the hand moves without turning; a hand that turns may leave the picture a
  little earlier or later than the map expects. The band and the 1.2-second wait absorb some
  of this.
- While a window is held, the camera map covers its icon and the start of its title.

## 12 December 2026 · Every sign in the Try it list

Ángela asked that **Try it → Last signs** show every sign each hand makes, not only the
thumbs: Closed fist, Open hand, Peace and love, Claw open and Claw closed, and when a hand is
Present or Not present. Indifferent must never appear, and a moving hand must not flood the
list.

### What changed, Try it list

- `HandSignWatch` reads each hand from the latest camera frame with the gesture stages' own
  rule: `GestureHandCondition.Matches` at 55% confidence, with its contradiction check. A sign
  already listed continues on the weaker `Sustains` evidence, so it does not flicker.
- A change is listed only once it settles: a sign after 300 ms, **Present** (a hand in view
  without a sign) after 800 ms, and **Not present** after 500 ms without the hand, the time a
  gesture waits for a missing hand. A different reading lasting less than 150 ms, the stage
  lock, does not restart the wait while the new reading still shows in two frames out of three.
- A frame in which the camera could not tell where a hand went is ignored, not listed as gone.
  Turning the camera off or on starts the list's reading over.
- Each line names its hand and shows the picture of each sign. Signs that hold together share
  a line, for example *Open hand + Claw open*. Indifferent is never listed.
- The built-in thumbs are listed under their hand. Their sound action still adds its own line
  saying what it did, and the same sign is not listed a second time.

### Checks, 12 December, Try it list

All camera-off, in visible consoles on Ángela's desktop (2560 × 1600 at 150%), build and
checks in `artifacts/claw-build/run20`.

| Check | Result |
|---|---|
| `--ui-regressions` | PASS: every earlier UI check, and the new list checks. For each hand, each of the nine conditions is listed once, and Indifferent never. Ten seconds of Present gives one line, and ten seconds of a held sign one line. Moving between signs lists only the signs. A 200 ms blink is not listed as gone; a hand that leaves is listed as Not present. Measured settle times: Thumb down 330 ms, Present 825 ms, Not present 528 ms. A sign lost for 100 ms every 400 ms is listed once; a sign shown for 200 ms is not. Five seconds of wavering between two signs adds no line, and the sign it settles on is listed; a flickering open claw adds no line. Uncertain hands are not listed as gone, the same frame read 100 times does not settle a sign, turning the camera off and on lists signs again, and a clock jump still lists the sign. In the real **Try it** window at 144 DPI (42-pixel rows), all 10 expected lines appeared, each naming its hand and drawing its pictures, and none says Indifferent. A volume sign added no second line, its line saying what it would do appeared with its picture, and the window was in front for its photograph |
| `--layout 96dpi` and `--layout desktop` | PASS: every HandGI window, including **Try it** at its usual and smallest sizes and after resizing. Camera off |
| Release build of 12 December, 13:58, made before this change with `Build-Release-With-Installed-HandGI.cmd` and stamped 1.4.0 | PASS with the newly captured four-gesture master: the MSI's single `Setup/HandGI.ReleaseSettings.json` matches the versioned source byte for byte, and first use loads 1 complete profile and 4 desktop gestures with the camera off |

Local evidence (not committed): `artifacts/claw-build/run20/photos/handgi-try-last-signs.png`.

### Limits, Try it list

- Not tried live with Ángela's camera and hand.
- The settle times are fixed. A sign held for less than 300 ms is not listed, even when a
  gesture stage with a shorter hold used it.
- The list keeps the last 14 lines.
