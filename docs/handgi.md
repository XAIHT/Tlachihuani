# HandGI · hand gestures

HandGI controls the sound and presses Page Up or Page Down with static signs, and performs desktop actions, including Page Up and Page Down, with user-defined gestures in [Tlachihuani 1.8.0](releases/v1.8.0.md). A gesture is a timed sequence of left- and right-hand conditions. You can use either hand alone or coordinate both. HandGI runs in the signed-in Windows session where it can see the camera and the active window.

## Using it

XT → **Show panel** → **Services…** → **Runtime** → **HandGI**:

| Button | What it does |
|---|---|
| **Start** / **Stop** | Starts or stops installed HandGI. Closing its settings window keeps it running; the separate preview launcher exits when its main window closes. |
| **Pause** / **Turn on** | Pauses hand control (HandGI still watches and shows what it sees, but changes nothing) or turns it back on. **Ctrl+Alt+H** does the same. |
| **Signs…** | Opens the **Gestures** tab. **Statics** switches the ready-made signs and the signs you teach on or off and gives each one an action: a sound action, or Page Up or Page Down. **Dynamics** creates, edits, enables and practices desktop gestures; their actions include Page Up and Page Down. |
| **Camera…** | Which camera, mirror the picture, the volume display and gesture banner, start paused, or turn the camera off. |
| **Try it…** | Lists what each hand shows as you make it: every sign, and when a hand comes into view or leaves. |

**Try it → Last signs** lists, newest first, what each hand shows: every sign, **Present** when the hand is in view without a sign, and **Not present** when it leaves the camera's view. These lines name the hand and show a picture of each sign; signs that hold together share a line, such as **Open hand + Claw open**. **Indifferent** is never listed. A line is added only once the reading settles: a sign after 0.3 seconds, Present after 0.8 seconds, and a hand gone after 0.5 seconds. A hand moving between signs therefore does not flood the list. When a static sign acts, the list also says what it did, as `<sign> · <action>`, or `<sign> · would do: <action> (hand control paused)` while hand control is paused; a sign you taught is listed as `<sign> · seen`. These lines name no hand. Holding a sign repeats its action, but the same action is listed at most once every 2 seconds. The list keeps the last 14 lines.

**Statics** starts with twelve ready-made signs. Three are switched on: **Thumb up** turns the
volume up, **Thumb down** turns it down and **Peace and love** (the V sign) mutes or unmutes.
The other nine start switched off with no action; to use one, switch it on and choose its action.
HandGI works only on this computer; it never saves or sends pictures of you. The expert view
(from HandGI settings) opens the full engine tools and turns the camera on.

| Sign in Statics | Starts | Action |
|---|---|---|
| **Thumb up** | On | Turns the volume up |
| **Thumb down** | On | Turns the volume down |
| **Peace and love** | On | Mutes or unmutes |
| **Open hand** | Off | None |
| **Back of the hand** | Off | None |
| **Closed fist** | Off | None |
| **Claw open** | Off | None |
| **Claw closed** | Off | None |
| **Front Left Hand Frame** | Off | None |
| **Back Left Hand Frame** | Off | None |
| **Front Right Hand Frame** | Off | None |
| **Back Right Hand Frame** | Off | None |

Each sign, ready-made or taught, can do one of these: nothing, turn the volume up or down,
mute or unmute, work as a **Volume lever** (raise or lower the hand to set the volume), or press
**Page Up (Re Pág)** or **Page Down (Av Pág)**. No sign has Page Up or Page Down until you choose it. A gesture in **Dynamics** can press them too; it presses the key once each time the gesture completes (see the action table under [Create and edit gestures](#create-and-edit-gestures)).
A page key is pressed once when the sign is recognized and, after a short pause, repeats while you
hold the sign, at the same pace as the volume signs. HandGI never presses it while Shift, Ctrl, Alt
or the Windows key is held down, so it cannot turn into a shortcut. Page keys go to the program you
are using and do not show the volume display; the gesture banner shows the key that was pressed.
Settings from an earlier version keep their choices and taught signs and gain the new signs with
the starting values above.

**Locked signs (🔒).** A sign that an enabled gesture in **Dynamics** uses, with either hand, is
locked in Statics: its switch shows 🔒 and cannot be ticked, its row names the gestures that use it,
and it does nothing there. That gesture alone uses the sign, so making the gesture never also
changes the sound or presses a key. A sign you taught to replace a ready-made sign is locked with
it. Your own on or off choice is kept, and it applies again once no enabled gesture uses the sign:
switching that gesture off, or changing its signs, unlocks it. Two tracked hands also suppress
static actions, so a sign shown inside a two-hand sequence does not act in Statics.

Dynamics uses ten signs in each hand lane: **Thumb up**, **Thumb down**, **Closed fist**,
**Open hand**, **Back of the hand**, **Peace and love**, **Claw open**, **Claw closed** and that hand's own
two [hand frames](#move-and-resize-a-window-with-both-hands), plus the hand conditions **Present**,
**Not present** and **Indifferent**.
The two claw signs are measured from the hand's landmarks; see [Grab a window with the claw](#grab-a-window-with-the-claw).
**Open hand** and **Back of the hand** are the same open shape: HandGI tells them apart by which side
of the hand faces the camera, measured from the hand's joints together with whether it is the left
or the right hand. The palm toward the camera is **Open hand**; the back of the hand toward the
camera is **Back of the hand**. A hand held almost edge-on, where the side is unclear, counts as
**Open hand**. A hand cannot show both at once. CPU and GPU classifiers expose the five model signs
(**Thumb up**, **Thumb down**, **Closed fist**, **Open hand** and **Peace and love**) plus None; the
original model bundle remains unchanged for provenance and hash verification.

On the Gestures page, Statics and Dynamics each take half of the height. Each sign's name and hint get the
lines they need, Statics always shows at least its first two signs in full, and the page scrolls when the
window is small, so nothing is cut off. The volume display appears at the bottom of the main screen and
never takes the keyboard from the program you are using.

In **Camera**, use **Show the gesture and FPS banner** to turn the banner on or off. The setting takes effect immediately and is saved for your next session. It controls live hand feedback and gesture notifications independently of the volume display. Gestures continue working with the banner hidden.

While the camera runs, the enabled banner at the bottom-left of the active screen
shows each hand's detected sign and confidence, control on/paused, and gesture
progress. It also reports unknown signs, missing hands and stopped camera frames.
It stays visible after HandGI's windows close and does not depend on the optional
volume meter. A completed gesture briefly shows its name and action result in the
same display. Green reports recognition and the requested action; red reports an
action that could not be sent, with its reason. Amber means control is paused or
the sequence needs correction, and blue means Practice only. The display does not
activate a window or intercept mouse clicks. Holding a volume sign updates its
existing meter without repeating the same notification on every volume step.

On a fresh installed start, **Start Services** or HandGI’s **Start** opens the saved camera, or an available camera if needed, and applies the saved hand-control setting. Pausing actions keeps the camera running. To stop capture while HandGI stays open, use **Camera → Turn the camera off**. Launch with `--camera-off` to keep the camera off from startup. **Stop Services** ends HandGI at
once and asks the Windows services to stop. **Exit Tray… → Hide XT and keep running** preserves
HandGI; **End everything and exit** ends it and its resident threads.

## Gestures on first use

Tlachihuani 1.8.0 installs the HandGI master at `Setup/HandGI.ReleaseSettings.json`. The versioned configuration updated on 16 December 2026 enables the following seven gestures for a new Windows user. Each starts when the specified hand is **Present**, and the other hand is **Indifferent** throughout; Resize Window starts when both hands are **Present**.

| Gesture in Dynamics | Hand | Sequence after Present |
|---|---|---|
| **Minimize Window** | Right | Open hand → Closed fist |
| **Maximize-Window** | Right | Closed fist → Open hand |
| **Open Start** | Left | Closed fist → Open hand |
| **Move Window** | Right | Claw open → Claw closed, with **Lock** |
| **Prev Page**, presses Page Up | Left | Back of the hand → Open hand |
| **Next Page**, presses Page Down | Right | Back of the hand → Open hand |
| **Resize Window** | Both | Front Left Hand Frame and Back Right Hand Frame, both with **Lock** |

Minimize Window, Maximize-Window and Open Start use 55% sign confidence, a 25 ms lock, 100 ms holds on the participating hand and a 0.4-second time limit. Move Window uses the same confidence and lock, 100 ms holds on the right hand except 200 ms on Claw closed, and a 0.5-second time limit. Its **Lock** keeps the active window following your hand until you open the claw, and Windows snaps it at the top, the corners and the sides of the screen as it does for the mouse ([Grab a window with the claw](#grab-a-window-with-the-claw)). Prev Page and Next Page use the same confidence and lock, 100 ms holds on the participating hand except 200 ms on Open hand, and a 0.5-second time limit. Resize Window uses the same confidence and lock, 100 ms holds on each hand and a 2-second time limit; HandGI reads it as the action **Resize window** ([Move and resize a window with both hands](#move-and-resize-a-window-with-both-hands)). With the shipped settings, hand control starts paused and the gesture/FPS banner is off. Turn the banner on under **Camera** to see recognition during live use.

On first use, HandGI fills missing settings, profiles and optional models. An existing gesture library, including one you deliberately emptied, or a saved legacy diagram takes precedence over the packaged gestures. Existing files keep their values. Once initialization completes, HandGI records it for that user, so later starts preserve edits and deletions. The selected profile is stored in the master by filename and resolved in each user's local `profiles` folder. See the [versioned settings](../config/HandGI.ReleaseSettings.json) and [capture and packaging instructions](release-building.md#handgi-release-settings).

## Set up a Close gesture

From XT, open **Show panel → Services… → Runtime → HandGI → Signs…**. In **Gestures → Dynamics**, select **Close** if it is already listed and choose **Practice**. To try the separate **Close with right hand** preset, choose **⋯ → Add preset · Close with right hand**. The new preset starts Off. Select it and choose **Practice** to test it. Show your open right hand, then make a fist. You can hold the
open palm as long as you like while you get ready: a confirmed sign stays parked and
the timer waits until you move to the next sign. The preset gives you 1.5 seconds on the
timer for that move. Each sign must stay steady for the 150 ms lock time plus its 200 ms
hold, so at least 350 ms, at 51% confidence. Your left hand can rest anywhere. A Close
gesture you made earlier keeps working: it gets the 150 ms lock time, and holding a sign
no longer uses up its timer.
Leave just one version of this sequence switched on. Two enabled copies can finish
together, in which case HandGI reports an ambiguous gesture and leaves the window open.
A new 1.8.0 user already has **Minimize Window** switched on, with the same right-hand
Open hand → Closed fist sequence. Switch it **Off** before you switch the preset **On**.
While both are on, a fist that can finish both gestures does neither: HandGI reports
that more than one gesture matched and performs no action. Only when one of them has
already dropped out, for example because its time limit ran out, does the other act alone.
The [recorded Close verification](verification/2026-12-06-handgi-recorded-close.md)
lists the five measured performances, the frame-rate tests and the real Explorer checks.

To use the preset on a real window, close Practice with **Done**, switch the preset **On**, turn on hand control and focus the window. If the gesture/FPS banner is enabled, watch the small display at the bottom-left of the active screen. If the opening stage never locks, check the right-hand sign and confidence there. If the fist times out, check the expected sign, hold and remaining time in Practice. If the display reports that Alt+F4 was sent, check the application for a save or confirmation prompt.

## Create and edit gestures

Open **Gestures → Dynamics → New gesture**. Give the gesture a name and action,
then add stages with a sign or condition for **Left hand** and **Right hand**.
The names mean your anatomical hands; mirroring the camera picture does not swap them.
Both the new-stage selectors and the selected-stage selectors offer:

| Choice | Requirement in that stage |
|---|---|
| A named sign | That hand must be visible, tracked and confidently showing that sign. |
| **Present** | Keep that hand in the camera view, tracked, showing any sign or none. Use it to begin a gesture: it tells HandGI the hand is ready before the first sign. |
| **Not present** | Keep that hand out of the camera view. A visible hand with an unrecognized sign does not count as absent. Uncertain left/right tracking cannot prove absence. |
| **Indifferent** | Ignore that hand. It may be absent, visible, still, moving or showing any/unrecognized sign. |

For example, choose **Left: Not present / Right: Open hand**, followed by
**Left: Not present / Right: Closed fist**, for a right-hand-only sequence. Choose
**Indifferent** for the left hand instead if it may remain visible without participating.
The diagram keeps both lanes: dotted nodes mean **Not present**, dashed nodes mean
**Indifferent**, and the node text always names the chosen condition. An unselected
dropdown remains an incomplete stage; it does not silently mean absent or ignored.

Connect stages, choose Start and Finish, and set the time on the timer in **0.1-second
steps**, from **0.1** to **300 seconds**. Each stage has independent **Left hold (ms)** and
**Right hold (ms)** values (1–10,000 ms, default 200 ms) beside its hand selectors.
The same sign can have a different hold time in another stage. Each gesture also
saves its **Sign confidence** (25%–99%, default 55%) and its **Lock time**
(0–5,000 ms, default 150 ms). Each hand's hold is timed independently; both current
conditions must qualify together before the stage locks. Every hold is a minimum:
a stage needs at least the lock time plus its hold of steady sign, and holding longer
is fine. For example, with a 10 ms lock time, a 300 ms open-hand hold needs at least
310 ms and a 190 ms fist hold at least 200 ms. **Indifferent** has no hold
requirement; **Not present** uses its own absence hold with the same lock time, and
**Present** holds like a sign, on any sign or none.
Holding a sign never uses up the timer: it counts only the time you spend moving
from one sign to the next.
Branches and
cycles are supported. Consecutive stages and outgoing alternatives must require
distinguishable hand conditions; an Indifferent branch cannot overlap another branch
and silently win. A start stage may require **Not present** for both hands, or **Present**
for the hand about to sign, followed
by signs such as **Indifferent / Open hand → Indifferent / Closed fist**. This
preparation stage waits without using up the time limit. Timing begins when the first
actual sign first meets the configured confidence and both hand conditions match.
While a sign stays locked (the stage you just confirmed, parked while you hold it, or
the next stage while it confirms) the timer pauses. It runs while you move between
signs and does not restart when the sign changes or tracking briefly drops.
Every path to a finish must contain an actual sign,
so absence, presence or Indifferent alone cannot trigger an action. Use Fit,
zoom, scrolling, Undo/Redo, and the maximizable editor for larger designs.

**Present** is the natural first stage of a gesture. For example, a Close window gesture
**Indifferent / Present → Indifferent / Open hand → Indifferent / Closed fist** first waits
for the right hand to settle in the camera view for that stage's hold, with any sign or
none, and only then looks for the open hand. A hand that arrives already open satisfies
Present too; it then stays open for the open-hand stage's own hold, so it never has to
change pose. Like **Not present**, this preparation waits without using up the time limit.
Present can lead into a sign, but it cannot follow one, because the sign already shows
that the hand is in view. Two alternative branches cannot differ only by Present in one
and a sign in the other, because the same hand would satisfy both. If the hand leaves the
camera for half a second before the first sign, Present must settle again.

The library holds up to **1,000 gestures**, each with up to **100 paired stages**.
Search and page through the list. Each row has its own **On** checkbox and action.
Edit, duplicate, delete, import and export are available for the selected gesture.
New, duplicated and imported gestures start Off. Cancel discards editor changes.
Imported or migrated incomplete drafts remain Off. Complete the sequence before
Accept; choose an action before switching On.
Accepted library edits use two checksummed snapshots, preserving the newest complete
copy if the next write fails. An earlier saved Move window diagram migrates Off.

Choose **Practice** before enabling a gesture. Practice pauses all desktop and volume actions. It can use a camera that is already running. If the camera is off, click **Start camera** when ready.
The display shows the sign and confidence detected for each hand, the next expected
pair, accepted-stage progress, an amber correction message, and a large green
**READY — YOUR GESTURE IS CORRECT!** banner for a complete match. The sample window
shows the selected action for every correct gesture: Practice reads each camera picture,
also the ones that arrive between two updates of its window. Practice never moves or
closes an actual application.
Closing practice leaves hand control paused; resume explicitly when ready.

After practice, click **Done**, switch the gesture **On**, and click **Turn on hand control**.
Focus the application you want to control and perform the complete gesture. Window
actions always use the **active window when the gesture completes**; there is no target
selector or saved window. Switching applications before completion means the newly
active application receives the action. **Close window** requires only that the exact
foreground window still exists and is visible immediately before the close request.
Owned dialogs, tool windows and untitled windows are eligible; HandGI does not redirect
the request to their owner or parent. Process metadata is only diagnostic for Close.
Close sends actual **Alt+F4** key presses and releases using Windows `SendInput`.
Windows may reject keyboard input, and the application may ask to save or cancel
closing. HandGI reports whether the input was sent; that does not assert that an
application accepted closing. Move, Minimize, Maximize and Restore retain
their process-identity, session and window eligibility checks.

| Action | Completed gesture behavior |
|---|---|
| Move window | Hold the final conditions and move the hand(s) assigned an actual sign. One required hand moves the window directly; two use their midpoint. An Indifferent hand never pulls the window. Change a required condition or lose a required track to release it. Every finish stage needs at least one actual sign. With **Lock** ticked on a finish sign, the window is grabbed at its top-left corner instead; see [Grab a window with the claw](#grab-a-window-with-the-claw). |
| Resize window | Both hands hold the window by two opposite corners, then move and resize it. Every finish stage needs two locked Hand Frames on opposite corners; see [Move and resize a window with both hands](#move-and-resize-a-window-with-both-hands). |
| Close window | Sends Alt+F4 to the active visible window; the application may ask to save. |
| Minimize / Maximize / Restore window | Requests the corresponding native window operation. |
| Open Start | Sends a Windows-key press and release. |
| Page Up (Re Pág) / Page Down (Av Pág) | Sends one press of that key to the active window. Never sent while Shift, Ctrl, Alt or the Windows key is held. No gesture has it until you choose it. |
| Does nothing | Available while designing or practicing. |

HandGI checks both hands in the same fresh camera frame. Each required sign must
reach the gesture's configured confidence (**25%–99%, default 55%**) to start
its hold; a held sign can then be kept on weaker evidence, as described below. Two
required hands need distinct tracks.
Each hand keeps its own hold time. Each hand also keeps its left or right identity
through a few unclear or mislabelled frames, for example a hand very close to the
camera, and a hand lost for up to about 0.4 seconds is picked up again with the same
identity. A hand that keeps contradicting its side is set aside first; it is never
moved to the other hand's lane with its old identity.

When the model is uncertain between an open palm and an unclassified hand, HandGI
can use the visible finger joints to confirm that all five fingers are extended.
This also works when only your wrist is just outside the picture, as happens with a
hand close to the camera; every finger joint must still be visible.
Practice and the on-screen indicator mark those readings **shape + model**.

A confirmed stage stays locked while HandGI waits for its outgoing stages. Other
signs, unclear poses and temporary tracking loss between stages do not erase it.
A hand that the next stage needs and that has left the camera for half a second
ends the attempt instead, so a later, unrelated movement cannot finish it. A hand
HandGI sees but cannot yet assign to a side does not count as gone.
Only an expected next pair can advance the sequence. A hand's sign locks on two
consecutive qualifying readings, and the lock counts from the first of them: one stray
reading can never start or shorten a stage, while a real sign loses no time. While it
is locked, any interruption shorter than the gesture's **Lock time** is ignored and the
hold keeps counting: a missed or unclear reading, a confidence dip, a different sign or
a briefly lost hand. The gap is measured from the first missing reading to the moment
the sign is seen again. A gap as long as the lock time unlocks the sign, and its hold
starts again on the next qualifying readings. A different tracked hand unlocks it at
once. **Present** follows the same rule as a sign, for any sign or none. **Not present**
follows the same rule for absence, and locks on its first reading.
An **Indifferent** hand remains ignored throughout. Practice shows the locked stage, the
next expected hand conditions, whether the timer is paused and the remaining time.

On a slow computer, the time between two pictures can be as long as a quick hold. When the
processor or a small graphics chip reads the hands, HandGI therefore counts the part of each
gap beyond 1/30 of a second as time the sign was held. Two readings in a row must still agree.
At 30 pictures a second, and with an NVIDIA card, the timing is unchanged.

**The picture is cleaned first.** A hand model sees a much smaller picture than the camera
delivers. HandGI used to take one point of the camera picture for each point of the small one,
so the grain of a dim or noisy camera went straight into the recognition. It now averages the
points each one stands for: 9 to find a hand and 4 to read it on an NVIDIA card, and 16 and 4
single pixels, which cost less, on another chip or the processor. We replayed six recordings of
quick gestures as recorded and with grain, blotches and poor light added, 42 actions in all.
HandGI recognized 41 with an NVIDIA card, 40 with an Intel chip and 39 with the processor;
without the averaging, 21. It never acted on a gesture nobody made.
[Measurements](verification/2026-12-15-handgi-response-noise-devices.md).

Two more rules keep camera noise from deciding a gesture. Neither changes the sign the
model reports; they only decide whether a stage is held.

- **Weaker evidence keeps a lock, but never starts one.** A locked sign still counts as
  seen while the hand's own finger joints show it (all fingers straight for
  **Open hand**, all fingers straight with the back of the hand toward the camera for
  **Back of the hand**, the four fingers folded for **Closed fist**), or while the model still
  ranks it first among the named signs with at least half the gesture's confidence.
  This never applies while the hand clearly shows a different sign.
- **The finger joints can overrule the model.** A reading of **Open hand** while the four
  fingers are folded or the joints show a closed claw (the thumb tip on the index
  fingertip while the other fingers stay up), or of **Closed fist**, **Thumb up** or
  **Thumb down** while every finger is straight, is ignored. **Back of the hand** is ignored in the
  same cases as **Open hand**, and also while the palm faces the camera; **Open hand** is
  ignored while the back of the hand faces the camera. The claw signs come from the
  joints alone: **Claw open** does not count while the four fingers are folded or the claw
  is closed, and **Claw closed** does not count while the four fingers are folded or every
  finger is straight. An open claw never overrules a model sign, so one open hand can show
  **Open hand** and **Claw open** together, or **Back of the hand** and **Claw open**.

Choose the lock time from how noisy your camera is. In the recorded tests of
8 December 2026 the model lost a held open hand for 32–128 ms, while every sign was
held for 560 ms or more; 150 ms bridges those gaps. With the rules above, all seven
actions in those six recordings were recognized at 150 ms, with no false action
(each about 0.1 s later than before, one more camera frame). A longer lock time forgives more
noise, but every stage then needs that much longer. A shorter one allows quicker
gestures: a quick attempt logged on 6 December showed its open hand for only 280 ms,
so with a 200 ms hold it confirms only with a lock time of about 50 to 80 ms.

If a timed live attempt expires, the HandGI log gives the last stage reached,
the expected left and right signs, and up to 24 recent observations with track
identifiers and confidence. These summaries are rate-limited to one every two
seconds. They contain no images or landmark coordinates.

Live control reads recent classified observations in capture order, including frames
that arrive between two updates of the on-screen display. Each picture is judged as soon
as it has been read; it does not wait for the next screen update. Gesture deadlines use
the camera timestamps. A delayed screen update can still use a timely fist. The last check
before an action accepts the same evidence that completed the gesture, so a correct gesture
is not refused because its last picture was noisy; another sign or another hand still is.
If the active window changes before a buffered Close can be sent, the on-screen
indicator reports that the gesture was recognized and the action was skipped.

Enabled gestures sharing the same opening remain possible together. Confirming a
different next stage selects the matching paths and discards incompatible gestures
for that attempt. For example, after **Open hand**, a confirmed **Peace and love**
can select that branch while discarding an **Open hand → Closed fist** gesture.
Unrelated intermediate signs do not select a branch. No action is sent unless a
surviving path finishes before its original time limit; reaching the limit discards
the attempt. A stale camera frame, a stopped frame stream, pausing or editing still
cancels progress. Holding a completed pose does not repeat its action. To begin
another gesture, hold a different first stage for its configured time, or release
the completed pose for 250 ms. The new first-stage hold counts immediately; there
is no extra 250 ms delay before it starts. Appearance, disappearance or identity changes of an Indifferent
hand do not cancel the other hand's sequence or count as release. An explicit
transition to Not present can recognize withdrawing a hand. Simultaneous or prefix-conflicting completions are reported as
ambiguous and do not execute an arbitrary action. Reuse of the same completion cannot
send an action twice. Once Move begins, it keeps that window until release; changing
focus cancels movement, and a stalled camera also stops movement.

Recognition compares monotonic Windows performance-counter timestamps rather than
counting timer callbacks. Frame timestamps remain in 100-nanosecond units through
the matcher; that storage unit is not a claim of 100-nanosecond camera or scheduling
accuracy. A stage can be confirmed only by a new observed frame. At 30 fps those
observations are about 33.3 ms apart, regardless of a shorter configured hold.

Stages recognize hand signs and visibility. A crossing or occluded hand can interrupt tracking. The editor has no condition for hand-to-hand contact or a drawn trajectory.

Five recorded right-hand performances produced exactly one Close on each of 500 full-video replays. The preset also passed 735 timing variations. In separate runs with Settings and Practice closed, replayed observations from each clip closed a dedicated File Explorer window through Alt+F4. These checks used recorded input with the camera off. Recognition with other users, cameras and lighting needs live testing. [Recorded Close verification](verification/2026-12-06-handgi-recorded-close.md)

## Grab a window with the claw

The claw lets your hand hold the active window and carry it, as if you took it by its corner.

**The signs.** **Claw open**: your thumb tip apart from your index fingertip, with the middle,
ring and little fingers up. **Claw closed**: your thumb tip touching your index fingertip, the
other three fingers up; this is the grip. Every sign list shows a picture of each sign, and
Practice shows the gap HandGI measures between the two tips, for example **Claw closed · gap 0.14**.
HandGI measures the claws from the hand's joints rather than the sign model. A closed claw
starts at a gap of 0.22 hand lengths or less and stays closed up to 0.32; an open claw starts at
0.33 or more and stays open down to 0.27. At least two of the middle, ring and little fingers
must be up, so a fist is never a claw.

New users already have this gesture, enabled, as **Move Window** ([Gestures on first use](#gestures-on-first-use)). To make your own:

**Set it up.**

1. In **Gestures → Dynamics → New gesture**, choose the action **Move window**.
2. Add the stage **Left: Indifferent / Right: Claw open**, then **Left: Indifferent / Right: Claw closed**.
3. Select the second stage, the finish, and tick **Right lock**. The node shows a padlock.
4. Practice the gesture, then switch it **On**.

**Lock** belongs to a sign. It is offered only in a finish stage and only for an actual sign,
never for Present, Not present or Indifferent. A gesture with a Lock must use **Move window**, or **Resize window** for two locked hand frames.

**Use it.** Open your claw, then close it. HandGI grips the active window at its top-left
corner and draws a teal bracket with a padlock there. Move your hand: the window follows in the
same direction. Open your claw to let go. The window stops the moment your fingers start to
open and stays where it was last held; the bracket turns amber while your fingers open, then
fades.

**Snap it, as with the mouse.** HandGI holds the window the way the mouse does: it puts the pointer
on the window's title bar, presses the left mouse button there and moves the pointer with your hand,
so Windows itself moves the window. Bring your hand to the top of the camera's view and the pointer
reaches the top of the screen: Windows shows its snap layouts, and when you open the claw the window
fills the screen, or takes the layout under the pointer. At a corner of the screen the window snaps
into that quarter, at the left or right side into that half, and Windows may then offer your other
windows for the rest of the screen, as it does for the mouse. After you let go, the pointer goes back
where it was. If you move the mouse while you hold a window, the mouse takes over: the window stays
where the mouse leaves it and the pointer stays with the mouse. Do not press a mouse button while you
hold a window.

HandGI presses only a point that Windows itself calls the window's title bar, never a button, a tab
or a link. When it finds none, when a mouse button is already held, when ClickLock or Snap windows is
off in the Windows settings, and for HandGI's own windows, HandGI moves the window itself, as before,
and nothing snaps; its log says why.

**The camera's edges are the screen's edges.** Wherever you close the claw, moving your hand
to the place where the camera is about to lose your fingers brings the window to that edge of
the screen; when Windows moves the window, the pointer reaches that edge, so Windows can snap there.
Closing the claw never makes the window jump: from where your hand and the window
are, the window moves faster toward a camera edge that is near (up to three times) and slower
toward one that is far (at least half). HandGI measures this room from your hand's joints on
every camera frame.

**The camera map.** While you hold a window, a small box inside its corner shows where your
hand is in the camera's view. Its outline is where the camera stops seeing your claw; the
dashed frame inside it spans the screen. The dot is teal inside the dashed frame and amber
near an edge. Only these shapes are drawn: the camera's picture never appears on the screen,
so nothing your camera sees can show up on a shared screen.

**At an edge, the window glides.** Keep your hand between the dashed frame and the outline
and the window keeps moving that way, faster the closer you are to the edge; that side of the
map turns amber and the message says which way. It goes on past the screen's edge onto another
screen, and stops at the last one. Bring your hand back toward the middle to stop. A claw you
close near an edge does not start gliding by itself: move a little deeper first.

**If your hand leaves the camera,** the window waits where it is and the bracket turns grey.
Show the closed claw again within 0.4 seconds to keep moving it, or it is let go. If it left
through an edge of the camera, the map marks that edge red, the message names it (*Your hand
left the camera on the left*), and HandGI waits 1.2 seconds instead. When your hand comes back,
the window moves on from where it is, without a jump.

When Windows moves the window, a maximized window comes off the top under the pointer, as with the
mouse. When HandGI moves it itself, a maximized or minimized window is restored and peeled off at the
screen's corner first. Part of the window always stays on a screen. Switching to another application
lets go, and one grab lasts at most two minutes. While you hold a window, other gestures do not act.
**Practice** shows the same bracket, camera map and glide on its sample window; nothing snaps there.

**Two screens with different scales.** When HandGI moves an older program's window itself, Windows
enlarges or shrinks it, and changes its size while you carry it from one screen to the other. Windows cannot draw
such a window at every place along that border, so it waits there for a moment and then follows
your hand again. The bracket always shows where the window is.
[How it was measured](verification/2026-12-15-handgi-response-noise-devices.md#the-claw-and-older-programs-on-a-second-screen).

Like every window action, the grab uses the **active window when the gesture completes**.
[Research and checks](verification/2026-12-11-handgi-claw-grab.md) ·
[Windows snapping](verification/2026-12-16-handgi-windows-snap.md).

## Move and resize a window with both hands

Frame the window with your two hands, as a photographer frames a picture. Each hand holds one corner,
and the two corners are opposite.

**The signs.** Straighten your index finger, keep your thumb apart from it and fold the other three
fingers. Your left hand always points right and your right hand always points left.

| Sign | Your hand | Corner it holds |
|---|---|---|
| **Front Left Hand Frame** | Left palm to the camera, thumb down | Upper left |
| **Back Left Hand Frame** | Back of the left hand to the camera, thumb up | Lower left |
| **Front Right Hand Frame** | Right palm to the camera, thumb down | Upper right |
| **Back Right Hand Frame** | Back of the right hand to the camera, thumb up | Lower right |

Each hand has only its own two frames, in the lists and in front of the camera. HandGI measures them
from your hand's joints. An index finger that points up is not a frame.

**Set it up.** In **Gestures → Dynamics**, choose **⋯ → Add preset · Move and resize with both hands**.
It starts Off: **Practice** it, then switch it **On**. It works with both pairs of opposite corners:

- **Front Left** with **Back Right**: upper left and lower right.
- **Back Left** with **Front Right**: lower left and upper right.

To make your own, choose the action **Resize window**, put the two frames in a finish stage and tick
**Left lock** and **Right lock**. The editor says so when the two corners are not opposite. A single
locked frame uses **Move window**: it holds its own corner and moves the window as the claw does.
A two-hand gesture saved earlier with Move window changes to Resize window by itself.

**Use it.** Show both frames. A bracket with a padlock appears on each corner you hold.

- Move both hands the same way and the window moves without changing size.
- Spread your hands to enlarge the window, bring them closer to shrink it.
- Keep one hand still and only the other hand's corner moves.
- Open either hand to let go. The window stays where it was when that hand began to open.

Taking hold never makes the window jump. A window stops at its own smallest size and, while you stretch
it, at the edges of the screen. A dialog or another window with a fixed size moves and keeps its size.
A maximized window comes off the top filling the screen, with its corners in your hands, and shrinks
from there. This hold does not snap; the [claw](#grab-a-window-with-the-claw) does.

If a hand leaves the camera or your hands cross, the window waits up to 1.2 seconds and then goes on
without a jump. Switching to another application lets go, and one hold lasts at most two minutes.
**Practice** moves and resizes its sample window in the same way.

[How it was measured and checked](verification/2026-12-16-handgi-frame-signs.md)

## Camera and teaching reliability

Starting, stopping and changing cameras share one lifecycle. A later Stop cancels a camera
choice or enumeration that is still pending, including requests from Camera settings and Expert
view. Startup preserves the saved hand-control choice only after the current start succeeds.
A camera fault immediately disables actions. If a driver keeps the processing thread blocked
past shutdown's five-second wait (30 seconds while a graphics chip is still being prepared),
HandGI reports the problem and retains that worker's resources; it does not start another worker
over them. Retry once the worker exits, or close HandGI if its driver remains blocked.

Invalid or incomplete frames, nonfinite recognition scores and invalid decision settings cannot
keep an earlier repeating action alive. A no-hand report clears the previous hand's coordinates
and scores. Changes to trained weights and their gesture/action mapping reach the processing
thread together.

**Teach a new gesture...** accepts one startup request at a time. Cancel closes the teaching operation
without adding a provisional sign or publishing a late training result. Training uses a separate
copy; editing or switching the active profile rejects an outdated result. Successful results are
saved before activation, and a failed save leaves the current profile in use. Replacing a ready-made
sign at the custom-sign limit leaves the original sign enabled if replacement cannot be added.
Profile loading checks sample/label alignment, finite weights and supported format versions.
Training rejects invalid settings before allocating GPU resources, preserves training examples
when choosing validation data, and honours a zero validation fraction.

Model recovery downloads are bounded by each pinned model's size and verified against its SHA-256
before writing. They use memory instead of shared `.partial` files. A power interruption during
the final write can still require downloading that model again; an incomplete model is rejected
when loaded. The engine's command-line `run` tool reports failure even after cleanup completes.

## What it needs

- A camera.
- No special graphics card. HandGI chooses by itself what reads your hands:
  1. An NVIDIA card, GTX 1060 or newer, when there is one. It is the fastest.
  2. Otherwise another DirectX 12 graphics chip, such as the Intel or AMD one built into most
     processors. The processor reads the first pictures at once, while the chip gets ready beside
     it. The chip takes over when it has read a test picture as the processor does, no hand is in
     view and the processor is not clearly faster. Preparing a chip for the first time can take
     many seconds (14 on the laptop we measured), so nobody waits for it.
  3. Otherwise the processor, with at most four threads and always one left for the window.
- On the processor or a small chip, HandGI saves work: while it follows one hand it looks for a
  second one in every third picture, and after three seconds without a hand and with no camera
  picture on screen it looks about ten times a second.
- No CUDA installation is needed: the models run through DirectML. The expert view's setup shows
  the device in use and can choose another one; HandGI then uses exactly that one. Your own signs
  are learned on the NVIDIA card, on the device you chose, or on the processor in about four seconds.
- Its three models ship with it under the Apache License 2.0; see
  [assets/handgi](../assets/handgi/README.md) for their sources and hashes.

## How XT and HandGI work together

- **Folder:** `%LOCALAPPDATA%\XAIHT\Tlachihuani\HandGI\` holds `service.json` (the running
  process: PID, start time and executable), `settings.json`, taught signs (`profiles\`) and the two gesture-library snapshots (`gestures.library.json.slot-a` and `.slot-b`).
  A standalone HandGI's settings and signs are copied there once, never moved or deleted.
- **Pipe:** one per user and session, which only that user can open. XT sends `status`, `arm`,
  `disarm`, `show signs|camera|try|expert` or `stop`; any other request is refused before it is
  sent. A reply counts only when the pipe's server is the process `service.json` names.
  A command canceled while waiting for the window thread is discarded. Once its handler
  has begun, cancellation cannot undo it; dispatch retains the handler's actual result.
- **Stop Services** ends the recorded process after checking its start time and executable, so a
  recycled PID or another program is never touched.
- **Command line:** `Tlachihuani.HandGI.exe [--service] [--camera-off] [--show signs|camera|try|expert]`.
  A second launch hands over to the running HandGI and leaves. The engine's own tools stay
  available: `selftest`, `gpus`, `cameras`, `formats`, `inspect`, `run`.
- **Log:** lifecycle changes, gesture outcomes and rate-limited attempt diagnostics are written to `Tlachihuani.log` as component `handgi`
  (its tools as `handgi-tool`). XT's **See log** shows it.
- **Installed** in `…\XAIHT\Tlachihuani\HandGI\` with its models. A development build of XT uses the
  HandGI build of the same configuration; `TLACHIHUANI_HANDGI_EXE` names another for tests.

## Checks

The earlier [5 December sequence preview](releases/v1.3.0-preview.1.md) provides six optional importable examples and an isolated camera-off launcher. The 1.8.0 application includes the right-hand Close preset directly in the Dynamics menu.

`tests\desktop\HandGIGestureSequences.ps1` runs the camera-off sequence suite from a
verified visible PowerShell console. It performs a locked restore/build, library,
graph, temporal matcher, host/coordinator, native owned-window, Windows snapping,
UI and preview lifecycle checks. The snapping check moves the mouse pointer and presses
its left button on the check's own window: do not touch the mouse while it runs. UI checks cover 96 DPI and the desktop DPI. Model self-tests run
sequentially with owned process handles and recorded exit codes. All output and
scratch files remain under repository artifacts by default.

```powershell
.\tests\desktop\HandGIGestureSequences.ps1
```

An optional `-Fixtures <folder>` enables the public-photograph replay. The expected
fixture names, provenance, transformations and final results are recorded in the
[5 December evidence](verification/2026-12-05-handgi-sequences.md). The runner does
not download fixtures, open a camera or inject the Windows Start key. Use
`--gesture-examples <examples-folder> <output>` on the checks executable
for the six optional examples, and `--preview-lifecycle <output> <packaged-exe>`
to verify the actual packaged application independently of the source build.

`tests\desktop\GestureControlAudit.ps1` is the complete source-audit runner. Run it from a
visible PowerShell window in the repository root:

```powershell
.\tests\desktop\GestureControlAudit.ps1
```

It compiles without restoring packages, runs decision, engine, startup, teaching and command-pipe
regressions, verifies the real camera-off HandGI process lifecycle, exercises the real CPU/GPU
models and training, and opens the HandGI and tray exit windows at desktop and 96 DPI. Evidence
uses the repository's `artifacts\verification` directory or an explicit `-Output` location. Individual
checks also use isolated directories beneath repository artifacts or their build directory;
all new verification and scratch storage stays outside Windows user profiles. No camera capture or
speaker-volume mutation is performed. `-SkipBuild` reuses compiled source; optional `-BaselineCore`
compares decision regressions against an original Core DLL in a separate copied test bundle and
expects that known-defective baseline to fail. That option is for reproducing this audit, not a
requirement for ordinary regression runs. See the [29 November audit](verification/2026-11-29-gesture-control-audit.md)
for exact evidence and coverage limits.

`tests\desktop\ServicesAndHandGI.ps1` runs, in a visible window, the unit checks for Stop Services,
a real HandGI and a real Flow Pills in test folders of their own (HandGI with its camera off), and
the layout audits of the Services panel and of HandGI's windows, at the desktop DPI and at 96 DPI.
Tlamatini's Shoter agent takes whole-desktop photos at each step. It refuses to run on a locked screen.

`Tlachihuani.HandGI.Checks.exe --layout desktop|96dpi` opens, on the main screen, Gestures, Camera and
Try it at their usual and smallest sizes and again after being made smaller and bigger, Teach a sign
(also its camera-off note), the Remove question and the volume display, which must not take the
keyboard. They meet the rules XT's windows meet (`DesktopChecks.cs`): no cut
or covered text, check boxes and every drop-down choice shown in full, nothing scrolling sideways,
and at the usual size every sign showing without scrolling. The camera stays off: the check never
creates HandGI's engine and does not open the expert view, which turns the camera on.

The claw checks are separate modes of `Tlachihuani.HandGI.Checks.exe`, all with the camera off:
`--claw-grab-regressions <output> [frames]` checks the claw signs, Lock, grab tracking, the
camera map and the edge glide; `--claw-grab-demo <output>` grabs one owned window with a
scripted claw so the lock shape can be watched; `--claw-editor-preview <output>` keeps the
gesture editor open on a claw Move window gesture. No runner in `tests\desktop` calls these
three. `--hand-frame-regressions <output> [frames.jsonl …]` checks the four hand
frames, their Lock rules, the two-hand preset and the hold of two opposite corners on owned windows on
every screen; `--hand-frame-windows <output>` repeats the windows for a program that follows each
screen's scale and shows the editor. `--windows-snap-drag <output>` holds an owned window through Windows' own drag, with the
real pointer and left button, and checks the top of the screen (maximize), a corner (quarter), a
side (half), the pointer's return, the mouse taking over and the windows HandGI still moves itself;
`HandGIGestureSequences.ps1` runs it ([16 December checks](verification/2026-12-16-handgi-windows-snap.md)).
The **Try it → Last signs** checks are part of `--ui-regressions`, which
`HandGIGestureSequences.ps1` and `GestureControlAudit.ps1` run. See the
[11–12 December 2026 checks](verification/2026-12-11-handgi-claw-grab.md).

Dated results: [27 November 2026](verification/2026-11-27-handgi.md) (the three window fixes, the
whole visible suite and the 1.0.1 package with HandGI).
