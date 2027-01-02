# HandGI · hand gestures

HandGI controls sound, presses keys and moves windows using hand signs. You can [cycle through applications or tabs](#cycle-through-applications-or-tabs) by keeping one hand steady and repeating a sign with the other. A gesture is a timed sequence of left- and right-hand conditions. You can use either hand alone or coordinate both. HandGI runs in the signed-in Windows session where it can see the camera and the active window.

[Tlachihuani 1.15.0](releases/v1.15.0.md) · Released 29 December 2026

HandGI recognizes four [palm up and palm down signs](#palm-up-and-palm-down). You can turn either hand over to change signs without moving it across the picture. HandGI also [filters picture noise](#picture-noise) automatically during recognition. The preview stays unchanged.

[Upright and tilted hands](#upright-and-tilted-hands) · [Side hands](#side-hands) · [Side-hand replay](verification/2026-12-27-handgi-side-hands.md) · [Per-sign settings](#tune-one-sign) · [Photos and shortcut checks](verification/2026-12-22-handgi-tilt-tab.md) · [Hold and noise checks](verification/2026-12-23-handgi-hold-noise.md) · [Camera change checks](verification/2026-12-24-handgi-camera-change.md) · [Recorded window measurements](verification/2026-12-22-handgi-absolute-lock.md) · [Diseño técnico en español](../output/pdf/HandGITlachihuaniTechnicalDesign_Spanish.pdf)

## Using it

XT → **Show panel** → **Services…** → **Runtime** → **HandGI**:

| Button | What it does |
|---|---|
| **Start** / **Stop** | Starts or stops installed HandGI. Closing its settings window keeps it running; the separate preview launcher exits when its main window closes. |
| **Pause** / **Turn on** | Pauses hand control (HandGI still watches and shows what it sees, but changes nothing) or turns it back on. **Ctrl+Alt+H** does the same. |
| **Signs…** | Opens **Gestures**. Use **Statics** to assign sound, page keys, Alt+Tab or Ctrl+Tab to individual signs. Use **Dynamics** to create, edit and practice sequences, including two-hand key holds. |
| **Camera…** | Which camera, mirror the picture, the volume display and gesture banner, start paused, or turn the camera off. |
| **Try it…** | Lists what each hand shows as you make it: every sign, and when a hand comes into view or leaves. |

**Try it → Last signs** keeps the last 14 entries, newest first. It shows the hand and a picture of each sign. Compatible signs can share a line, such as **Open hand + Claw open**. A sign appears after 0.3 seconds, **Present** after 0.8 seconds in view without a sign, and **Not present** after 0.5 seconds out of view. **Indifferent** never appears.

Static actions appear separately as `<sign> · <action>` or, while paused, `<sign> · would do: <action> (hand control paused)`. A taught sign appears as `<sign> · seen`. The list shows the same action at most once every 2 seconds, even for repeating volume steps and page keys. **Alt+Tab** and **Ctrl+Tab** fire once per sign entry.

**Statics** starts with 22 ready-made signs. In a new installation of 1.15.0 three are on.
**Right-Palm-Up Hand** turns the volume up, **Right-Palm-Down Hand** turns it down and
**Peace and love** (the V sign) mutes or unmutes. The other 19 start switched off. To use one,
switch it on and choose its action. **Thumb up** and **Thumb down** already have their volume
actions. If you used HandGI before, your saved signs stay as they were.
HandGI works only on this computer; it never saves or sends pictures of you. The expert view
(from HandGI settings) opens the full engine tools and turns the camera on.

| Sign in Statics | Starts | Action |
|---|---|---|
| **Thumb up** | Off | Turns the volume up |
| **Thumb down** | Off | Turns the volume down |
| **Peace and love** | On | Mutes or unmutes |
| **Open hand** | Off | None |
| **Back of the hand** | Off | Sends Ctrl+Tab |
| **Left tilted palm** | Off | None |
| **Right tilted palm** | Off | None |
| **Left tilted back of hand** | Off | None |
| **Right tilted back of hand** | Off | None |
| **Left-side Hand** | Off | None |
| **Right-side Hand** | Off | None |
| **Left-Palm-Up Hand** | Off | None |
| **Left-Palm-Down Hand** | Off | None |
| **Right-Palm-Up Hand** | On | Turns the volume up |
| **Right-Palm-Down Hand** | On | Turns the volume down |
| **Closed fist** | Off | None |
| **Claw open** | Off | None |
| **Claw closed** | Off | None |
| **Front Left Hand Frame** | Off | None |
| **Back Left Hand Frame** | Off | None |
| **Front Right Hand Frame** | Off | None |
| **Back Right Hand Frame** | Off | None |

Each sign can do nothing, adjust volume, mute or unmute, work as a **Volume lever**, or send **Page Up**, **Page Down**, **Alt+Tab** or **Ctrl+Tab**. In Statics, each Tab shortcut fires once when you make the sign. Relax and repeat the sign to send it again. To hold Alt or Ctrl across several steps, use [Dynamics](#cycle-through-applications-or-tabs).

A page key is pressed once when the sign is recognized and, after a short pause, repeats while you
hold the sign, using its repeat interval. HandGI never presses it while Shift, Ctrl, Alt
or the Windows key is held down, so it cannot turn into a shortcut. Page keys go to the program you
are using and do not show the volume display; the gesture banner shows the key that was pressed.
Earlier profiles keep their saved choices and taught signs. HandGI fills in missing built-in signs
using the [catalog defaults](../src/Tlachihuani.HandGI.Core/Gestures/MediaPipeGestures.cs). The table shows the [installation profile](../config/HandGI.ReleaseSettings.json) for a new user.
See [Tune one sign](#tune-one-sign) to change recognition or repeat timing for a single sign.

**Locked signs (🔒).** An enabled Dynamics gesture reserves its signs in Statics, including any taught replacements. A reserved row lists the gestures using it. Its switch is unavailable and its static action stays silent. Several gestures can share one sign. Your saved on/off choice takes effect again when the last gesture using the sign is disabled or edited to remove it. Two tracked hands also suppress static actions. A padlock in Statics only reserves a sign. To keep a key pressed, configure a [key lock in Dynamics](#cycle-through-applications-or-tabs).

### Upright and tilted hands

**Dynamics** offers 15 signs for each hand. Both hands can show **Thumb up**, **Thumb down**, **Closed fist**, **Open hand**, **Back of the hand**, **Peace and love**, **Claw open** and **Claw closed**. Each hand also has two tilted signs, two [hand frames](#move-and-resize-a-window-with-both-hands), one [side hand](#side-hands) and two [palm directions](#palm-up-and-palm-down). **Present**, **Not present** and **Indifferent** are additional conditions.

| What faces the camera | Fingers straight up | Straight fingers leaning to either side |
|---|---|---|
| Palm | **Open hand** | **Left tilted palm** or **Right tilted palm** |
| Back of hand | **Back of the hand** | **Left tilted back of hand** or **Right tilted back of hand** |

For a tilt, keep your thumb apart and the other four fingers straight. Left and right identify your hands regardless of where they appear in the picture. For **Open hand**, all four fingers must point up. HandGI measures their average direction in camera pixels. It accepts up to 12° from vertical as upright and 18° through 100° as tilted. In the gap, neither sign activates. Tilting also ends an existing Open hand hold, including a taught replacement. Keep the entire hand in view. For these poses, the camera needs to see the palm or the back of your hand.

**Check your pose before assigning an action.** Pause hand control and open **Try it → Last signs**. Hold each pose for about a second. Show an upright right palm, tilt the straight fingers diagonally, then turn the back of the same hand toward the camera while keeping the tilt. Look for **Open hand**, **Right tilted palm**, then **Right tilted back of hand**. Repeat with the left hand. If the sign disappears between upright and tilted, lean a little farther and keep the thumb away from the index finger.

The original classifier still supplies its six scores. HandGI checks the joints before accepting a score and uses two depth measurements to help distinguish the palm from the back when the hand model is uncertain. [Claw signs](#grab-a-window-with-the-claw) use the finger joints too. An identified tilt cannot start an open claw.

### Side hands

Hold your four fingers straight, together and pointing up. Turn your wrist so the edge of your hand along the little finger faces the camera. Use **Left-side Hand** for your left hand and **Right-side Hand** for your right. The name follows the hand even if you move it across the picture or mirror the preview.

Pause hand control and open **Try it → Last signs**. Hold your right palm facing the camera for a second, then turn it edge-on with your fingers still pointing up. Look for **Open hand**, then **Right-side Hand**. Repeat with your left hand. If the image is blurred or HandGI cannot tell which hand it sees, you may get no sign. Keep your fingertips and wrist in view and hold still for a moment.

HandGI measures the side pose from the finger joints. Both signs work without a teaching session. A clear side hand counts only as that sign, even if the model also detects an open palm. Each side hand has its own **Settings…** in **Statics** and its own controls in each **Dynamics** stage.

- To move a window, choose **Move window** in **Dynamics**. In the **Finish stage**, choose **Right-side Hand** on the right, **Indifferent** on the left and tick the right **Lock**. The window follows the center of your right hand. Relax it to let go.
- To [cycle through applications](#cycle-through-applications-or-tabs), choose **Alt+Tab**. Select **Left-side Hand** and **Right-side Hand** in one finish stage and tick **Alt** only on the left. Keep your left hand steady. Relax the right hand for at least 250 ms and show the right sign again for each additional step. Relax the left hand to select. For tabs, use **Ctrl+Tab** and tick **Ctrl** instead. Leave both boxes clear for one shortcut per gesture.

### Palm up and palm down

Open your hand and hold it flat, with your fingers straight. Point them toward the camera or out to the side. Turn your palm toward the ceiling or the floor. The arrow on the sign shows which way your palm faces. You can hold your hand at any height or move it across the picture while keeping that direction.

| Your hand | Palm facing the ceiling | Palm facing the floor |
|---|---|---|
| Left | **Left-Palm-Up Hand** | **Left-Palm-Down Hand** |
| Right | **Right-Palm-Up Hand** | **Right-Palm-Down Hand** |

**Try the four signs.** Pause hand control and open **Try it → Last signs**. Hold your left palm up for a second. Turn it over in place and hold for another second. Check for **Left-Palm-Up Hand** followed by **Left-Palm-Down Hand**. Repeat with your right hand. Mirroring the preview keeps the names on the same physical hands.

**If a sign is missing**, keep your wrist, thumb and fingertips in view. Separate your hands if they overlap. If the fingers hide one another when you point toward the camera, turn them a little to the side while keeping the palm level. Motion blur, poor lighting and an unclear view of the joints can prevent HandGI from identifying the hand or the direction. A clear horizontal palm counts as one sign on that hand.

**If you see Claw open instead of palm down**, point your fingers to the side. Keep all four fingers straight and the fingertips level. Leave a natural gap between your thumb and index finger. If both hands are in view, keep their fingertips apart.

**If Last signs shows the palm but Dynamics keeps waiting**, check the other hand in **Practice**. **Not present** needs a clear view with that hand absent. An uncertain second hand can keep the gesture waiting even when your palm is clear. Choose **Indifferent** only if you want the shortcut to work with the other hand in any position, including in view.

**To repeat a palm-down shortcut in Dynamics**, try it in **Practice** first. After the first completion, relax the hand clearly for at least a quarter of a second, then show the sign again. A brief flicker during a hold may leave the first gesture active. A longer gap can still cause an extra completion.

All four signs work without training. In a new installation of 1.15.0, the two right-hand signs change the volume in **Statics** and the two left-hand signs start switched off. To use one on its own, choose an action, switch the sign on and use **Settings…** to adjust its response. In **Dynamics**, select the sign under its own hand. Each stage has separate [sign settings](#sign-controls-in-dynamics). An enabled sequence reserves its signs in Statics.

- **Turn a page.** Choose **Page Down** in Dynamics. Set **Right-Palm-Up Hand** as the start and **Right-Palm-Down Hand** as the finish. Choose **Indifferent** on the left in both stages. Connect the stages, choose **Accept** and try the wrist turn in **Practice**.
- **Move a window.** Choose **Move window**. Make one stage both start and finish, with **Left-Palm-Up Hand** on the left and **Indifferent** on the right. Tick the left **Lock**. The window follows the center of your left hand. Turn your palm down to release it. **Resize window** still requires two [opposite hand frames](#move-and-resize-a-window-with-both-hands).
- **Switch applications or tabs.** Choose **Alt+Tab** with **Left-Palm-Down Hand** and **Right-Palm-Up Hand** in a single start and finish stage. Tick **Alt** only on the left. Keep the left palm down and relax the right hand for at least 250 ms before showing it palm up again to advance. Release the left sign to select. For tabs, choose **Ctrl+Tab** and tick **Ctrl**. See [how key holds work](#cycle-through-applications-or-tabs).

### Optional training for side hands and palm directions

To teach a personal version for **Statics**, open **Expert view… → Trainer**. Select the built-in sign and choose **Replace with my own**. This switches off the original. Use **Record my gesture** to capture several examples with that hand, varying the distance while keeping the pose, then choose **Learn my gestures**. The replacement still requires the same hand and the same edge or palm direction. **Dynamics** continues to use the built-in pose.

### Live feedback and camera controls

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

Tlachihuani 1.15.0 installs the HandGI master at `Setup/HandGI.ReleaseSettings.json`. The configuration captured on 29 December 2026 enables the following seven gestures for a new Windows user. The Tab shortcuts and key holds are optional. In a one-hand gesture the other hand is **Indifferent** throughout.

| Gesture in Dynamics | Hand | Sequence |
|---|---|---|
| **Minimize Window** | Right | Present → Open hand → Closed fist |
| **Maximize-Window** | Right | Present → Closed fist → Open hand |
| **Open Start** | Left | Present → Closed fist → Open hand |
| **Move Window** | Right | Claw open → Claw closed, with **Lock** |
| **Prev Page**, presses Page Up | Left | Back of the hand → Open hand |
| **Next Page**, presses Page Down | Right | Back of the hand → Open hand |
| **Resize Window** | Both | Present → Front Left Hand Frame and Back Right Hand Frame, both with **Lock** |

Minimize Window, Maximize-Window and Open Start use 55% sign confidence, a 25 ms lock, 100 ms holds on the participating hand and a 0.4-second time limit. Move Window uses the same confidence and lock, a 50 ms hold on Claw open, a 75 ms hold on Claw closed and a 0.3-second time limit. Its **Lock** positions the active window at the mapped claw contact and follows it until release ([Grab a window with the claw](#grab-a-window-with-the-claw)). Prev Page and Next Page use the same confidence and lock, 50 ms holds on the participating hand and a 0.2-second time limit. Resize Window uses the same confidence and lock, 100 ms holds on each hand and a 2-second time limit; its action is **Resize window** ([Move and resize a window with both hands](#move-and-resize-a-window-with-both-hands)). **Move Window 2** is included switched off. It uses the right hand, 55% confidence, a 25 ms lock, a 50 ms hold on Open hand, a 75 ms hold on Claw closed with **Lock**, and a 0.2-second time limit. With the shipped settings, hand control starts paused and the gesture/FPS banner is off. Turn the banner on under **Camera** to see recognition during live use.

On first use, HandGI fills missing settings, profiles and optional models. An existing gesture library, including one you deliberately emptied, or a saved legacy diagram takes precedence over the packaged gestures. Existing files keep their values. Once initialization completes, HandGI records it for that user, so later starts preserve edits and deletions. The selected profile is stored in the master by filename and resolved in each user's local `profiles` folder. See the [versioned settings](../config/HandGI.ReleaseSettings.json) and [capture and packaging instructions](release-building.md#handgi-release-settings).

## Set up a Close gesture

From XT, open **Show panel → Services… → Runtime → HandGI → Signs…**. In **Gestures → Dynamics**, select **Close** if it is already listed and choose **Practice**. To try the separate **Close with right hand** preset, choose **⋯ → Add preset · Close with right hand**. The new preset starts Off. Select it and choose **Practice** to test it. Show your open right hand, then make a fist. You can hold the
open palm as long as you like while you get ready: a confirmed sign stays parked and
the timer waits until you move to the next sign. The preset gives you 1.5 seconds on the
timer for that move. Each sign must stay steady for the 150 ms lock time plus its 200 ms
hold, so at least 350 ms, at 51% confidence. Your left hand can rest anywhere. A Close
gesture you made earlier keeps its saved settings. If the gesture lacks a lock
time, it inherits 150 ms. Holding a confirmed sign pauses the timer.
Leave just one version of this sequence switched on. Two enabled copies can finish
together, in which case HandGI reports an ambiguous gesture and leaves the window open.
A new 1.15.0 user already has **Minimize Window** switched on. It starts with **Present**, then shares the right-hand
Open hand → Closed fist ending with the preset. Switch **Minimize Window** **Off** before you switch the preset **On**.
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

**Add stage** sets the first stage as the start. Leave each new stage selected to connect the next one automatically. For a simple sequence the most recent stage becomes the finish. Use **Connect** to link existing stages and **Set as start** to change the start. Each path to a **Finish stage** must contain a named sign. Set the timer in **0.1-second
steps**, from **0.1** to **300 seconds**. Each stage has independent **Left hold (ms)** and
**Right hold (ms)** values (1–10,000 ms, default 200 ms) beside its hand selectors.
The same sign can have a different hold time in another stage. Each gesture also
saves its **Sign confidence** (25%–99%, default 55%) and its **Lock time**
(0–5,000 ms, default 150 ms). Each hand's hold is timed independently; both current
conditions must qualify together before the stage locks. For each participating hand,
add its lock time to its hold time to find how long it must stay steady. The slower
hand determines when both are ready. For example, with a 10 ms lock time, a 300 ms open-hand hold needs at least
310 ms and a 190 ms fist hold at least 200 ms. **Indifferent** has no hold
requirement; **Not present** uses its own absence hold with the same lock time, and
**Present** holds like a sign, on any sign or none.
The gesture's confidence and lock time apply unless you [override them for a sign](#sign-controls-in-dynamics)
on one hand in one stage.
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
Keeping a hand in view after the first sign fades does not pause the clock.
Another gesture waiting for **Present** cannot extend that time either.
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
application accepted closing. Move, Resize, Minimize, Maximize and Restore retain
their process-identity, session and window eligibility checks.

| Action | Completed gesture behavior |
|---|---|
| Move window | Every finish stage needs at least one sign. With **Lock**, the window's upper-left corner jumps to the [mapped position](#grab-a-window-with-the-claw) of the locked hand or the midpoint of two locked hands. Without **Lock**, movement starts from the window's current position. Hold the final conditions and move the hand or hands assigned a sign. An Indifferent hand never moves the window. |
| Resize window | Every finish stage needs two locked [hand frames on opposite corners](#move-and-resize-a-window-with-both-hands). The two positions at lock set the window's location and size. Keep holding both frames to move or resize it. |
| Close window | Sends Alt+F4 to the active visible window; the application may ask to save. |
| Minimize / Maximize / Restore window | Requests the corresponding native window operation. |
| Open Start | Sends a Windows-key press and release. |
| Page Up (Re Pág) / Page Down (Av Pág) | Sends one press of that key to the active window. Never sent while Shift, Ctrl, Alt or the Windows key is held. |
| Alt+Tab / Ctrl+Tab | Sends one shortcut or [holds Alt or Ctrl with one hand](#cycle-through-applications-or-tabs) while the other advances the selection. |
| Does nothing | Available while designing or practicing. |

HandGI checks both hands in the same fresh camera frame. Each classified sign must
reach its entry confidence to start its hold. HandGI measures claws, tilted signs, side hands, palm directions and hand frames
from the joints. A held sign can continue on weaker evidence, as described below.
Two required hands need distinct tracks.
Each hand keeps its own hold time. Each hand also keeps its left or right identity
through a few unclear or mislabelled frames, for example a hand very close to the
camera, and a hand lost for up to about 0.4 seconds is picked up again with the same
identity. A hand that keeps contradicting its side is set aside first; it is never
moved to the other hand's lane with its old identity.

When the model is uncertain between an open palm and an unclassified hand, HandGI
can use the visible finger joints to confirm that all five fingers are extended.
The four long fingers must still point up for **Open hand**.
This also works when only your wrist is just outside the picture, as happens with a
hand close to the camera; every finger joint must still be visible.
Practice and the on-screen indicator mark those readings **shape + model**.

A confirmed stage stays locked while HandGI waits for its outgoing stages. Other
signs, unclear poses and temporary tracking loss between stages do not erase it.
A hand that the next stage needs and that has left the camera for half a second
ends the attempt instead, so a later, unrelated movement cannot finish it. A hand
HandGI sees but cannot yet assign to a side does not count as gone.
Only an expected next pair can advance the sequence. By default the same hand must
show its sign in two consecutive qualifying readings. Timing starts at the first of
those readings. A single stray reading therefore cannot start or shorten a stage.
Once confirmed, the hold continues across a short interruption such as a confidence
dip, a different sign or a briefly lost hand. **Missing samples** determines how long
to wait. By default it follows the sign's **Lock time**. The gap runs from the
first missed reading to the next matching one. At the limit the hold normally
starts again. A different tracked hand unlocks it immediately.

With **Missing samples** at −1 and a lock time between 1 and 79 ms, HandGI can
recover one unclear picture during a confirmed sign. At 30 fps one missed
picture lasts about 33 ms, already longer than a 25 ms lock. The same tracked
hand must show the sign clearly on both sides of that picture, each less than
80 ms away. Neither interval counts toward the required hold. A conflicting
sign, a lost hand or a second miss cannot use this recovery. For a strict
cutoff, set **Missing samples** to an explicit number of milliseconds. A zero
lock with the inherited setting and a 100% evidence threshold each disable recovery.

**Present** uses the default rule for any visible hand
in that lane. **Not present** locks on its first reading of absence.
An **Indifferent** hand remains ignored throughout. Practice shows the locked stage, the
next expected hand conditions, whether the timer is paused and the remaining time.

On a slow computer, the time between two pictures can be as long as a quick hold. When the
processor or a small graphics chip reads the hands, HandGI therefore counts the part of each
gap beyond 1/30 of a second as time the sign was held. The required number of readings still applies.
At 30 pictures a second, and with an NVIDIA card, the timing is unchanged.

Two more rules help decide whether a stage is held.

- **Weaker evidence keeps a lock, but never starts one.** A locked sign still counts as
  seen while the hand's own finger joints show it (fingers straight up for
  **Open hand**, fingers straight up with the back of the hand toward the camera for
  **Back of the hand**, the four fingers folded for **Closed fist**), or while the model still
  ranks it first among the named signs with enough confidence to keep it. By
  default that threshold is half the sign's entry confidence.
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

Choose the lock time for how long you can hold a sign steady. You can adjust **Missing samples**
separately for gaps in a particular sign. In the recorded tests of
8 December 2026 the model lost a held open hand for 32–128 ms, while every sign was
held for 560 ms or more; 150 ms bridges those gaps. With the rules above, all seven
actions in those six recordings were recognized at 150 ms, with no false action
(each about 0.1 s later than before, one more camera frame). With **Missing samples** at
its default, a longer lock time forgives more noise and adds time to the stage.
A short lock time allows quicker gestures. A quick attempt logged on 6 December showed its open hand for only 280 ms,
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

**When a page turn starts like a window grab.** The thumb and index finger can
form **Claw open** just before the same hand becomes upright. If the fingers
are open and the correct side of the hand is visible, HandGI gives **Open hand**
or **Back of the hand** one more picture to qualify. The same hand must still
show the open claw and the full sign less than 80 ms later. The earlier
picture contributes no time to the sign's hold.

Enabled gestures sharing the same opening remain possible together. Confirming a
different next stage selects the matching paths and discards incompatible gestures
for that attempt. For example, after **Open hand**, a confirmed **Peace and love**
can select that branch while discarding an **Open hand → Closed fist** gesture.
Unrelated intermediate signs do not select a branch. No action is sent unless a
surviving path finishes before its original time limit; reaching the limit discards
the attempt. A stale camera frame, a stopped frame stream, pausing or editing still
cancels progress. Holding a completed pose does not repeat its action. To begin
another gesture, hold a different first stage for its configured time, or release
the completed pose for 250 ms. For a one-shot action, a blurry view of the
same hand that remains compatible with the finish does not establish release.
For a palm-down finish, the thumb gap can briefly look like a claw while
you move. A slight tilt can still look like the same flat palm. HandGI
can show the tilt without counting it as a release. A different configured
gesture can still start. If HandGI finds the palm again before release, it follows the
newly confirmed hand through the next blur. To repeat the action, lower
your hand fully out of view for at least a quarter of a second, then show
the sign again. A long tracking gap can still cause a repeat.
This repeat check cannot hold a keyboard key down. A different first-stage
hold counts immediately. If the sequence begins with **Present**
alone on one or both hands, that preparation can run during the 250 ms release.
The first sign still needs its full hold afterward. Returning to the previous
finish too soon clears the preparation. **Not present** still needs a fresh
hold after release. Appearance, disappearance or identity changes of an Indifferent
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

### Cycle through applications or tabs

Use **Alt+Tab** to switch applications or **Ctrl+Tab** to move through tabs in a program that supports it. The **Finish stage** determines what happens.

| Key lock | Other hand at the finish | Result |
|---|---|---|
| Both boxes clear | Any valid condition | Sends one complete shortcut. During an existing hold of the same key, a matching gesture using the free hand presses Tab once instead. |
| One box checked | Named sign or **Present** | Holds the key and presses Tab once. Repeating the other hand's sign advances again. For **Present**, move that hand out of view and back. |
| One box checked | **Indifferent** or **Not present** | Holds only the key. Use a separate gesture with the same action to press Tab. |

**Cycle applications with one gesture**

1. In **Gestures → Dynamics → New gesture**, choose **Alt+Tab** and name the gesture **Cycle applications**.
2. Add one stage. Choose **Open hand** on the left and **Right tilted palm** on the right. Make it both the start and the **Finish stage**.
3. Under **Left lock**, tick **Alt**. Leave the right box clear. Choose **Accept**. Check the signs in **Practice**, which sends no keys. Choose **Done**, switch the gesture on, then select **Turn on hand control**.
4. Focus an application. Keep your left palm facing the camera with your fingers straight up. Show your right palm at a tilt. When both signs meet their hold times, the application switcher opens.
5. Keep your left hand upright. Relax your right hand for at least 250 ms, then show the right tilt again. Each new hold advances one place. A steady right hand does not repeat. When you reach the application you want, relax the left hand to release Alt.

**Use several signs with one hold**

Switch off the paired example above to avoid overlapping gestures. Create three separate **Alt+Tab** gestures, each with one stage marked as both start and finish.

| Gesture name | Left hand | Right hand | Key lock |
|---|---|---|---|
| Hold Alt | Open hand | Indifferent | Left Alt |
| Advance with palm | Indifferent | Right tilted palm | Both clear |
| Advance with back | Indifferent | Right tilted back of hand | Both clear |

Enable all three. Establish the left hold **first**, then alternate the right-hand signs. With the gesture banner on, look for **Alt held** before showing the right-hand sign. Keep your left hand steady until you reach the application you want. Without the left hold, either right-hand gesture sends a complete Alt+Tab shortcut on its own.

**Switch tabs or reverse hands.** Choose **Ctrl+Tab** for all gestures in the set and tick **Ctrl** on the holding hand. You can reverse the hands in either example. For a right-hand hold, use the **Left tilted palm** and **Left tilted back of hand** signs to advance.

**Change the key lock.** Any named sign on the selected hand can hold a key. **Present** can also hold it if the path includes a named sign. In that case, changing the holding hand's pose keeps the key down. Move that hand out of view to release it. **Indifferent** and **Not present** cannot hold a key. Checking the other hand moves the lock to that hand. Key locks and window locks cannot share a stage. When changing actions, clear any incompatible lock before saving.

**Release and recovery.** A held modifier affects your physical keyboard too. Release the sign before typing. If the shortcut is refused, release Tab, Shift, Alt, Ctrl and the Windows key, relax both hands, then try again. HandGI ends a key hold when its condition fails, tracking becomes uncertain, hand control pauses, you start Practice, the next sequence times out, or the camera stops supplying observations for 350 ms. The **Missing samples** setting cannot keep a key down after tracking is lost. Ctrl also releases if the foreground window changes. Alt can follow the application switcher as focus changes. Windows and individual programs decide how to handle each shortcut.

## Tune one sign

Try a gesture with its saved settings first. If a particular stage is unreliable,
change **one control on the hand that misses**, then repeat the same movement in
**Practice**. The settings panels simulate a signal without operating a window,
changing sound or pressing keys.

### Static signs

Go to **Gestures → Statics** and choose **Settings…** on a ready-made or taught sign.
You can edit it while it is off or reserved by Dynamics. Saving leaves that state unchanged.

| Panel | What to adjust | Starting values in the supplied profile |
|---|---|---|
| **Recognition** | Raise **New sample weight** for quicker response or lower it for steadier scores. **Confirmation** counts consecutive qualifying frames. **Cooldown** delays the next start after a sign ends. | 55% new sample, 2 frames, 150 ms cooldown |
| **Recognition** | Keep **Release confidence** below **Start confidence**. At zero, a falling score alone cannot end the sign. | Start 65%, release 40% |
| **Volume** for up or down | **Volume step** applies initially. Repeats use **Held step** after **Held step delay**. | 4 percentage points, then 6 after 1,000 ms. Repeat every 250 ms. |
| **Volume** for the lever | Higher **Lever gain** covers the range with less vertical travel. **Volume ceiling** caps the output for the lever or volume steps. | Gain 1.6×, ceiling 100% |
| **Page keys** | The first press is immediate. Repeating starts after **First repeat delay**, with at least one **Repeat interval** before the next press. | 1,000 ms delay, 250 ms interval |

For **Alt+Tab** or **Ctrl+Tab**, use **Recognition** to tune when the shortcut fires. The page-key repeat settings do not apply.

The 30 fps preview shows one second of full confidence followed by one second at zero.
Compare the dashed input with the solid filtered line and the start and end frames.
**Accept** saves a custom copy for this sign. **Reset group** restores the displayed
group from the profile. **Use profile** lets the whole sign follow future profile changes
again. **Cancel** discards edits.

### Sign controls in Dynamics

1. Edit a gesture in **Gestures → Dynamics**. Select the stage in the diagram or list.
2. Choose **Left settings…** or **Right settings…** under the diagram. Each occurrence of
   a named sign has its own settings, even when the other hand or another stage uses
   the same sign. **Present**, **Not present** and **Indifferent** are conditions and
   have no sign panel.
3. Enter a value, use the arrows or drag its scale. Double-click the scale to reset
   one value. On a small screen, switch between **Plot** and **Controls**. Hover over
   the 30 Hz simulation to inspect a reading. The Resize plot includes the other hand's
   settings. Use **Practice** to check your actual movement.
4. Choose **Accept** in the panel, then **Accept** in the editor to save the gesture.
   The hand's button shows **custom** for an override. **Reset group** restores the
   current group. **Reset all** restores every group for just this hand and stage.

All actions have **Recognition** and **Signal**, including Close, Minimize, Maximize,
Restore, Open Start, page keys, Alt+Tab and Ctrl+Tab. Existing gestures without overrides keep their
saved hold, lock and confidence values. New controls use their defaults automatically.
Changing a sign resets that hand's overrides in the selected stage. Use **Undo** to
recover the previous sign and settings. Gesture exports include the custom values.

| Control | Default | When to change it |
|---|---|---|
| **Lock time** | −1 ms inherits the gesture | Set 0–5,000 ms for this sign. The hand's stage hold still applies in addition. |
| **Confirm sign** | 2 frames | Raise the count to reject flashes. One frame allows a single reading to start the hold. |
| **Classifier confidence** | 0 inherits the gesture | Choose 25–99% for this sign. |
| **Confirmation gap** | 0 ms | Choose 0–200 ms. Shorter gaps in clear readings of the same tracked hand preserve the run without adding matches. A clear conflicting sign breaks it. |
| **Missing samples** | −1 follows lock time with one-picture recovery for short locks | Set 0–5,000 ms for an exact tolerance after confirmation. Zero resets the hold on the first unsupported reading. |
| **Keep confidence** | 50% of entry | With 60% entry, 50% means a 30% score can help sustain the sign. Claws, hand frames, tilted signs, side hands and palm directions omit both classifier controls. |
| **Evidence threshold** | 0% uses timing alone | Require a fraction of supporting readings since this sign started. At 100% a single unsupported reading resets the run. A missing hand cannot finish a required sign. |

### Motion while a window is held

For **Move window** or **Resize window**, select a finish stage and enable the relevant
hand's **Lock** before opening its settings. Start with the defaults. If the grip
shakes while you hold still, increase **Noise multiplier** first. If it lags behind
a quick sweep, check **Speed response**, **Inertia** and any metric speed limit.

| Group | Controls and starting values |
|---|---|
| **Tracking** | Move requires 2 release samples and 60 ms. Resize uses 3 samples and 130 ms. **Lost in view** waits 400 ms during Move. **Out of view** waits 1,200 ms at a Move edge. **Resize tracking gap** waits 1,800 ms for a lost or ambiguous frame sign. **Edge band** covers 6% of each axis. **Overlapping hands** waits up to 2,000 ms during Resize. |
| **Response** at rest | **Spike threshold** checks isolated jumps over 0.12 of an axis. **Steady band** starts at 0.002. **Noise multiplier** (1.5×) and **Noise memory** (200 ms) adapt it to small reversals. |
| **Response** in motion | **Steady filter** starts at 1.25 Hz. **Speed response** (20) and **Velocity filter** (4 Hz) control how quickly smoothing changes. **Acceleration** (1×) and **Acceleration interval** (20 ms) help follow starts and turns. |
| **Response** limits | One span is the full travel of an axis. **Noise threshold** (0.04 span/s) and **Response ceiling** (2 span/s) bound the speed adjustment. After a gap, **Catch-up speed** is 4 span/s with a **Catch-up step** of at most 40 ms. |
| **Scaling** | **Camera margin** adds 2% beyond the space needed for the hand. Below **Minimum usable span** (20%), mapping falls back to the full camera axis. Horizontal and vertical travel start at 1× with zero offsets. Reducing travel or shifting the center can put an edge out of reach. |
| **Output** | **Stride** starts at 1 px. **Reference DPI** at 0 uses physical pixels. At 96 dpi, a 150% display scales larger strides and the pixel gravity radius by 1.5. **Aspect ratio** at 0 maps the axes independently. A value such as 1.778 sets a 16∶9 movement area and leaves the window's proportions free. |
| **Output** smoothing | **Inertia** starts at 0 ms. Increase it to soften direction changes after lock. **Edge gravity** starts at 0% with a 60 px **Gravity radius**. At 100%, entering the radius snaps the target to the edge. |
| **Window** | **Slow movement** and **Fast movement** smooth the displayed position over 24 ms and 6 ms respectively. **Redraw wait** allows up to 120 ms between Resize requests awaiting a reply. **Hold limit** is 120 seconds. For two hands the shorter wait and shorter hold limit apply. |

### Calibrate screen travel in millimetres

The **Metric** group measures motion of the target **on the display**. The camera
alone cannot determine how many millimetres your hand travelled in the room.

1. Measure the visible screen in its current orientation, excluding the bezel. Enter
   **Active screen width** and **Active screen height** in mm. Alternatively, leave
   both at zero and enter **Physical pixel density** in ppi at the current resolution.
   Both dimensions together take precedence. Windows display scaling is separate.
2. Set **Stride** in mm to override pixel steps. Optionally set **Speed limit** in mm/s,
   **Acceleration limit** and **Edge gravity** in mm/s², and **Gravity radius** in mm
   (default 10 mm). **Gravity response** (70 ms) sets how quickly the pull near an edge
   builds and fades. Lower it for a faster response. Leave stride, speed, acceleration and gravity at zero to disable
   those metric overrides. The limits apply after the initial placement. Diagonal
   moves share one speed budget across both axes before pixel rounding.
3. Repeat for the other locked hand if needed. Recheck the measurements when changing
   monitor or orientation. A 2,560 × 1,600 display measuring 512 × 320 mm has 5 px/mm.
   On that display, 2 mm steps correspond to 10 px and 100 mm/s corresponds to 500 px/s.
   Pixel rounding, camera timing and the application's redraw speed affect what you see.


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

**Lock** is available for a sign in a finish stage of **Move window** or **Resize window**.
**Present**, **Not present** and **Indifferent** cannot hold a window. **Present** can
[hold a key](#cycle-through-applications-or-tabs). **Lock time**
sets how long HandGI checks a sign. The **Lock** checkbox tells HandGI which hand to
follow after the gesture completes.

**Use it.** Focus the window or dialog, open your claw, then touch your thumb and index
fingertips. As soon as the gesture completes, the window's **upper-left corner** jumps to
the mapped fingertip position. The teal bracket marks that corner. If the window was
maximized, HandGI restores it and places it using the very frame that completed the
gesture, even if you hold still. Keep the claw closed to move the window. Open it to
release. Movement freezes as soon as your fingers begin to open.

**The entire screen is in reach.** Lock in the middle of the usable camera area to put
the upper-left corner at screen center. On a 1920 × 1080 monitor, that corner can travel
from (0, 0) to (1919, 1079), including the area behind the taskbar. You can start at
either extreme. Near the right or bottom edge, **most of the window can go offscreen**
or onto a neighboring display. Keep holding the sign and move back toward the upper left
to pull the window into view before you release it.

**Other signs work too.** Every locked **Move window** sign controls the same upper-left
corner. Only the locked hands steer the window.

| Locked sign or pair | Point HandGI follows |
|---|---|
| Claw open or Claw closed | Midpoint of the thumb and index fingertips |
| One hand frame, in any orientation | Knuckle at the base of the index finger |
| Any other sign, including [side hands](#side-hands) and [palm directions](#palm-up-and-palm-down) | Tracked center of the hand |
| Two signs that are not hand frames | Midpoint of the two tracked points |

For two Move locks, HandGI maps the midpoint with each sign's settings, then averages
the two resulting screen positions. It also averages the two window smoothing times
for each speed. Two locked hand frames need [Resize window](#move-and-resize-a-window-with-both-hands).
HandGI uses the same monitor throughout a hold. To use another screen, move the window
there first and lock again. The pointer stays where you left it and Windows Snap stays
out of the way.

**How movement scales.** On every tracked frame, HandGI measures how far the grip can travel before its
required joints leave the picture. A small margin lets you reach the screen edges while
those joints are still visible. HandGI maps width and height separately, so a widescreen
camera can cover a portrait monitor. As your hands move closer to the lens or farther away,
the usable range adapts to their new size. After the initial jump, HandGI uses the elapsed
time between camera frames, speed and acceleration to follow quick movements closely
and steady small movements. For a two-hand Move, HandGI filters each hand with its own
settings before combining the two positions. Older applications can
round positions and sizes when Windows scales them for a display.

**The camera map.** The dot inside the bracket shows the grip position. During Move, the map
turns inward at the screen edges so you can still see it. The dot turns amber near an
edge. The map draws only shapes and never displays your camera picture.

**If your hand leaves the camera**, the window waits where it is and the bracket turns grey.
With the default [Tracking settings](#motion-while-a-window-is-held), show the closed claw
again within 0.4 seconds to resume. If it left through an edge, the map marks that edge red
and waits 1.2 seconds. When your hand returns, the window catches up over a few frames if
you moved a long way while hidden. Switching applications releases the window. A hold
blocks other gestures and lasts up to two minutes by default.

**If the picture of your hand turns unclear**, for example while the hand crosses your face,
the window also waits where it is. An unclear picture never counts as letting go. Hold the
sign clearly again within the same wait and the window continues. A hand that the tracker
lost and found again continues the hold when it is clear, still makes the sign and returns
near the place where it was lost. The tracker looks again at the last position of a missed
hand for up to six pictures, so a short miss keeps the hand's identity.

**Practice** scales the mapping into its sample area. Try closing at different positions
without moving your hand afterward. Each lock should immediately place the sample window.

## Move and resize a window with both hands

Frame the window with your two hands, as a photographer frames a picture. Each hand holds one corner,
and the two corners are opposite.

**The signs.** Straighten your index finger, keep your thumb apart from it and fold the other three
fingers. Your left hand always points right and your right hand always points left.

| Sign | Your hand | Corner it holds in Resize window |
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
**Left lock** and **Right lock**. The editor checks that the corners are opposite. HandGI
automatically updates older **Move window** gestures that lock two opposite frames to
**Resize window**. A single locked frame still uses **Move window** and positions the
window's upper-left corner.

**Use it.** Focus the window or dialog and show both frames. HandGI uses the bend at each
index knuckle to place the two corresponding corners immediately. The left hand sets the
left edge and the right hand sets the right edge. The upper and lower edges follow the
assigned diagonal. If the window was maximized, HandGI restores it and applies the rectangle
from the lock. You do not have to move your hands first.

**Try both extremes in one hold.** Start with both frames spread apart, then bring
the fingertips close without losing either frame. Spread them again. The sample
window should expand, shrink and expand without requiring a second lock.

- Move both hands together to carry the window. Hold one steady and move the other
  to adjust one corner within the available space.
- Spread both horizontally and vertically to fill the display, including the area
  behind the taskbar. There is room to reach full size with both hands still visible.
  The window stays in its normal state so you can shrink it again immediately.
- Bring the frames together on both axes. HandGI requests **10 × 10 physical pixels**
  at minimum by default. Each dimension respects the larger of the two hands' settings
  and the minimum Windows and the application allow. A title bar or an application's
  own rules can prevent a 10 × 10 result. A fixed-size dialog keeps its size and follows
  the midpoint. HandGI shifts the rectangle inward to keep it on the display when it fits.
- Open either hand to release. Movement freezes as soon as a grip starts to slip.
  Switching to another application also releases the window.

**How the range adapts.** Your index knuckles stay apart even when the fingertips
touch. On each usable frame, HandGI estimates the space occupied by each hand,
allows for inward finger reach and maps the remaining distance to the display.
Width and height adapt separately as your hands move toward or away from the lens.
The first locked frame sets both position and size. After that, the motion filters
use the actual time between observations.

For a particular hand, open [its sign settings](#sign-controls-in-dynamics) and
select **Resize**. Adjust one axis at a time.

| If you want to… | Adjust | Starting values |
|---|---|---|
| Reach minimum before your fingers obscure one another | Increase **Near horizontal span** for the index finger or **Near vertical span** for the thumb. | 0.66× and 0.68× |
| Fill the display with less separation | Increase **Outer horizontal reserve** or **Outer vertical reserve**. | 0.85× and 1.24× |
| Reduce jumps when moving in depth | Increase **Hand size smoothing**. Zero uses each new measurement directly. | 100 ms |
| Stay at full or minimum size through small shakes | Raise **End stability**. HandGI averages the two values and waits for a clearer movement away from the limit. | 0.11 of the range |
| Keep a window large enough to read | Raise **Minimum width** and **Minimum height**. | 10 px each |

If the index finger still points inward but the thumb becomes hard to see, the window freezes. **Tracking → Resize tracking gap** gives that hand up to 1.8 seconds to show its frame again, including time spent out of view. A clear release uses the shorter release timer.
If both hands are still tracked but obscure one another, the wait can extend to
2 seconds. When both frames are readable again, placement catches up in steps.
These waits require a continuing stream of camera frames. A gap over 350 ms
between frames ends a Move or Resize hold even if you set a longer tracking gap.
The default hold limit is two minutes. **Practice** uses the configured size limits
in its sample area. Check a real application's minimum separately.

[Original hand-frame checks from 16 December 2026](verification/2026-12-16-handgi-frame-signs.md)

## Camera and teaching reliability

Starting, stopping and changing cameras share one lifecycle. A later Stop cancels a camera
choice or enumeration that is still pending, including requests from Camera settings and Expert
view. Startup preserves the saved hand-control choice only after the current start succeeds.
A camera fault immediately disables actions. If a driver keeps the processing thread blocked
past shutdown's five-second wait (30 seconds while a graphics chip is still being prepared),
HandGI reports the problem and retains that worker's resources; it does not start another worker
over them. Retry once the worker exits, or close HandGI if its driver remains blocked.

HandGI opens and closes the camera on background threads. Choosing another camera or turning the camera off no longer closes it from the window that asked, which could end HandGI in earlier versions. See the [camera change checks](verification/2026-12-24-handgi-camera-change.md).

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

### Picture noise

HandGI checks each picture for isolated bright or dark specks
scattered across the image. When they are widespread, it applies a median filter
to a copy for recognition. Clean pictures skip this step. The preview stays unchanged.
If two filtered pictures in a row show no clear hand, HandGI checks the next
picture without this filter to avoid losing the thin edge of a hand. If that
also fails and the next picture is noisy, HandGI smooths small brightness
changes along each row after removing the specks. It skips that extra smoothing
across sharp edges. If a palm sign is hard to read, keep all four fingertips
away from the left and right edges of the picture.
The filter cannot recover detail hidden by blur or an object covering your hand.

HandGI then combines several camera samples for each pixel the detector sees.
The fine setting takes 16 interpolated samples to find a
palm and 9 to read the fingers. The lighter setting for the processor and smaller
graphics chips uses 16 and 4 individual pixels.

If an upright hand is hard to see edge-on, HandGI can adjust the crop and
contrast, then try a reflected view on the next picture. Keep the hand steady
for a moment. HandGI can recheck the last clear position using fresh pixels.
Hand presence below 90% cannot start a named
sign or contribute a training sample. An unclear picture can still result in a
miss, particularly if the hand is moving quickly or partly out of view.

See the [palm direction and filter checks](verification/2026-12-27-handgi-palm-directions.md),
the [palm retraining results](verification/2026-12-27-handgi-palm-retraining.md),
the [side-hand and noise checks](verification/2026-12-27-handgi-side-hands.md)
and the [earlier six-recording comparison](verification/2026-12-15-handgi-response-noise-devices.md).

## What it needs

- A camera.
- No special graphics card. HandGI chooses by itself what reads your hands:
  1. HandGI prefers an NVIDIA card. It skips cards identified as older than Pascal (GTX 10 series). When it cannot verify the generation, it still considers the card. Among eligible cards with the same priority it prefers more dedicated video memory.
  2. Otherwise another DirectX 12 graphics chip, such as the Intel or AMD one built into most
     processors. The processor reads the first pictures at once, while the chip gets ready beside
     it. The chip takes over when it has read a test picture as the processor does, no hand is in
     view and the processor is not clearly faster. Preparing a chip for the first time can take
     many seconds (14 on the laptop we measured), so nobody waits for it.
  3. Otherwise the processor. Inference uses one to four threads, depending on the available logical processors.
- On the processor or an automatically tested graphics chip taking more than 12 ms per test picture, HandGI saves work. While it follows one hand it looks for a
  second one in every third picture. After three seconds without a hand, with no recording and no active camera
  picture on screen it looks about ten times a second.
- The graphics path uses DirectML and needs no CUDA installation. In the expert view you can
  select a specific device. If it is missing, HandGI can choose automatically. Learning uses
  your selected device, an automatically chosen NVIDIA card or the processor. Training time varies.
- Three external model files ship under the Apache License 2.0. See
  [assets/handgi](../assets/handgi/README.md) for their sources and hashes.

## How XT and HandGI work together

- **Folder:** `%LOCALAPPDATA%\XAIHT\Tlachihuani\HandGI\` holds `service.json` (the running
  process: PID, start time and executable), `settings.json`, taught signs (`profiles\`) and the two gesture-library snapshots (`gestures.library.json.slot-a` and `.slot-b`).
  When no current settings exist, HandGI can import missing settings and profiles from `%LOCALAPPDATA%\HandGI` once. It leaves the source files untouched. An interrupted import can resume.
- **Pipe:** one per user and session, which only that user can open. XT sends `status`, `arm`,
  `disarm`, `show signs|camera|try|expert` or `stop`. The [controller door](controller-door.md) also uses
  `do` and `result` for supported operations. The client checks the pipe server against `service.json` before sending a request.
  A command canceled while waiting for the window thread is discarded. Once its handler
  has begun, cancellation cannot undo it; dispatch retains the handler's actual result.
- **Stop Services** ends the recorded process after checking its start time and executable, so a
  recycled PID or another program is never touched.
- **Command line:** `Tlachihuani.HandGI.exe [--service] [--camera-off] [--show signs|camera|try|expert]`.
  With no arguments, HandGI opens Signs. A second launch forwards a page request, if any, and exits. `--camera-off` applies only at startup. Opening the expert view can start the camera.
  The separate `--preview` mode requires `TLACHIHUANI_USER_DIR` and starts with the camera off. Tools include `help`, `selftest`, `gpus`, `cameras`, `formats`, `inspect` and `run`. `abilities FILE` exports the built-in catalog and limits for controller checks.
- **Log:** lifecycle changes, gesture outcomes and rate-limited attempt diagnostics are written to `Tlachihuani.log` as component `handgi`
  (its tools as `handgi-tool`). XT's **See log** shows it.
- **Installed** in `…\XAIHT\Tlachihuani\HandGI\` with its models. A development build of XT uses the
  HandGI build of the same configuration; `TLACHIHUANI_HANDGI_EXE` names another for tests.

## Checks

Keep the camera off and use an isolated test folder. The [first palm checks](verification/2026-12-27-handgi-palm-directions.md) document the original fit. The [retraining results](verification/2026-12-27-handgi-palm-retraining.md) compare all four palm signs and the earlier signs on the same inputs. These are calibration and replay results. Live checks are listed separately in the [verification plan](verification-plan.md).

The [flat palm and open claw checks](verification/2026-12-29-handgi-flat-palms.md) cover movement, two hands, repeated actions and the cost of a second view. Run `--engine-regressions` for the synthetic checks. A weak reading of one tracked hand can request one narrower crop from the same picture. The new reading must independently reach 90% hand presence and agree on the hand and direction.

HandGI checks the positions of the finger joints locally. If a hand briefly disappears, it can search its last location in the current picture. The last pose alone cannot start a sign. When a palm looks like the opposite hand turned over, HandGI can withhold the sign. An uncertain background detection cannot satisfy **Not present**.

See the [initial network checks](verification/2026-12-29-handgi-networks.md), [six additional recordings](verification/2026-12-29-handgi-six-recordings.md) and [25-video comparison](verification/2026-12-29-handgi-palm-continuity.md) for the training results and remaining errors.

- For photos, use `--palm-replay OUTPUT DEVICE --photos` with `cpu` or `gpu` and the 43 paths in [capture order](verification/2026-12-27-handgi-palm-directions.md#pictures-and-recordings). The check reads each pose four times and repeats the test with reflected pictures. Replace `--photos` with `--noise` to add grain and bright or dark specks.
- For the two palm recordings, use `--palm-replay OUTPUT gpu --short-video` or `--palm-replay OUTPUT gpu --long-video`. Pipe 509 or 1,179 packed BGRA frames respectively at 1920 × 1080 through standard input. The [six older clips](verification/2026-12-27-handgi-palm-retraining.md#replaying-the-checks) used a separate comparison of both hand labels on every frame.
- Use `--tilt-checks` for synthetic palm orientations and filter tests, and `--grip-point-regressions` for window contacts.

`--side-replay OUTPUT DEVICE INPUT` checks both side signs, their reflections and the tilted controls. Choose `cpu` or `gpu`. For `INPUT`, supply 552 packed BGRA frames at 1280 × 720 in a file or pass `--noise` for the photo noise test. Append 9 left-hand, 8 right-hand and 12 tilted photo paths in the [documented order](verification/2026-12-27-handgi-side-hands.md#repeating-the-checks). `--real-hand-replay OUTPUT FIXTURES` checks other signs and empty pictures for false side-hand detections.

The camera-off checks include `--tilt-checks` for orientation and key delivery, `--tab-sessions OUTPUT` for the simulated keyboard, and `--tilt-ui OUTPUT desktop` or `96dpi` for the editor. To replay local right-hand examples, use `--tilt-photos OUTPUT BACKS... PALMS...` or `--tilt-photos-cpu` with equal groups of same-size images. The check tests both the original images and their horizontal reflections. It never needs the camera.

`--claw-grab-regressions OUTPUT` includes checks for unclear pictures and returning hands. `--resize-video-noise BGRA TIMESTAMPS SETTINGS OUTPUT FIRST COUNT` and `--resize-video-live BGRA TIMESTAMPS SETTINGS OUTPUT` replay decoded pixels and timestamps through the tracker with the camera off. See the [hold and noise checks](verification/2026-12-23-handgi-hold-noise.md).

The earlier [5 December sequence preview](releases/v1.3.0-preview.1.md) provides six optional importable examples and an isolated camera-off launcher. Tlachihuani 1.15.0 includes the right-hand Close preset directly in the Dynamics menu.

`tests\desktop\HandGIGestureSequences.ps1` runs the camera-off sequence suite from a
verified visible PowerShell console. It performs a locked restore/build, library,
graph, temporal matcher, host/coordinator, native owned-window, grip point, absolute placement,
UI and preview lifecycle checks. UI checks cover 96 DPI and the desktop DPI. Model self-tests run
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

`tests\desktop\GestureControlAudit.ps1` runs the [29 November audit](verification/2026-11-29-gesture-control-audit.md) checks. Run it from a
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
keyboard. The [layout checks](../tests/Tlachihuani.HandGI.Checks/HandGILayoutChecks.cs) look for cut
or covered text, clipped check boxes and drop-down choices, and sideways scrolling.
Statics can scroll vertically at every size. The checks count the rows and inspect the icons even below the visible area. The camera stays off. The check never
creates HandGI's engine and does not open the expert view, which turns the camera on.

The camera-off checks in `Tlachihuani.HandGI.Checks.exe` include these modes.

- `--sign-tuning-checks` exercises sign overrides. `--shipped-gestures <settings>` checks the gestures in the supplied release settings.
- `--gesture-stability config/HandGI.ReleaseSettings.json` checks the enabled linear sequences at five frame rates with and without slow-picture compensation. See the [gesture timing and recording results](verification/2026-12-29-handgi-stability.md) for recovery, release and page-turn tests.
- `--static-settings-ui <output>` and `--motion-settings-ui <output> desktop|96dpi` show the sign settings panels.
- Run `tests\desktop\HandGIResizeVideo.ps1 -Video <recording.mp4>` in a visible PowerShell window to exercise a four-cycle recording at its original resolution. The script uses Python with PyAV and NumPy and a restored checks project. It stores four bytes per pixel per frame temporarily outside user profiles, then deletes those pixels and keeps the log and measurements under `artifacts/verification`. A 37-second 1080p recording at 30 fps takes about 9.2 GB of scratch space.
- `--resize-video-noise <pixels.bgra> <timestamps> <settings> <output> 0 13` runs the original and twelve combinations of lighting, grain, patch noise and sample timing. `--reach-stress <frames.jsonl> <settings> <output>` checks four display layouts at three cadences. Both use simulated screen geometry and send no window input.
- `--resize-range-replay <frames.jsonl> <settings> <output>` checks the calculated range. `--resize-window-replay <frames.jsonl> <settings> <output> [pixels.bgra]` measures an owned window.
- `--resize-video-live <pixels.bgra> <timestamps> <settings> <output>` runs recognition on recorded pixels and measures the visible test window. Supply packed BGRA frames and a text file with one increasing timestamp in seconds per frame. Place a `summary.json` with `Width` and `Height` beside the timestamps for sizes other than 1280 × 720.

  The two native resize replays expect a specific sequence. The dedicated test window starts maximized and allows a 10 × 10 size. It must keep focus and reach 10 × 10 then full screen four times in one lock, followed by release. Compare `visible_*` with `wanted_*` in `resize-window.csv`. Only measured bounds count toward the four cycles.
- `--grip-point-regressions` checks synthetic joint tracking, first-lock placement for every Move sign and eligible pair, changes in apparent hand size, motion at different frame rates and both resize diagonals.
- `--claw-grab-regressions <output> [frames]` checks signs, Lock, tracking, pixel reach and Practice.
- `--absolute-window-lock <output>` checks placement and release on a separate window thread. The previous
  `--windows-snap-drag` argument is accepted as an alias.
- `--gesture-window-regressions` measures owned windows, dialogs, restore, focus changes and scaling.
- `--hand-frame-replay <output> <frames.jsonl> …` replays stored joint coordinates using the original capture times. It reports gaps between valid holds and large changes in the rectangle.
- `--hand-frame-regressions <output> [frames.jsonl …]` checks four hand frames, both diagonals, the preset
  and real owned windows on each display. `--hand-frame-windows <output>` repeats the native checks
  with per-monitor scaling and shows the editor.
- `--claw-grab-demo <output>` shows a scripted grab. `--claw-editor-preview <output>` opens the editor.

The **Try it → Last signs** checks are part of `--ui-regressions`, which
`HandGIGestureSequences.ps1` and `GestureControlAudit.ps1` run. See the
[11–12 December 2026 checks](verification/2026-12-11-handgi-claw-grab.md).

Dated results: [27 November 2026](verification/2026-11-27-handgi.md) (the three window fixes, the
whole visible suite and the 1.0.1 package with HandGI).
