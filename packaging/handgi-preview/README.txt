TLACHIHUANI @VERSION@ - HANDGI PREVIEW
Angela Lopez Mendoza / XAIHT

GET STARTED

1. Extract the complete ZIP into a writable folder.
2. Open Start-HandGI-Preview.cmd. No installation or .NET download is needed.
   The preview starts with its camera off. Your installed Tlachihuani stays separate.
3. In Gestures > Dynamics, choose New gesture. Give it a name and an action.
4. For each stage, choose a condition for each hand. Choose a sign, Present
   (that hand must be in view, with any sign), Not present (that hand must be
   out of view), or Indifferent (ignore that hand). Present makes a good first
   stage: the hand settles in view before the first sign is read.
   Connect the stages and mark the start and at least one finish. Required
   conditions must overlap. Set the hold for each side in milliseconds.
5. Set the time limit, the lock time and the confidence. Holding a sign
   never uses up the timer; only moving between signs does. Select Accept to save.
   New gestures start off. The library supports up to 1,000 gestures and
   100 stages per gesture, with branches and loops that lead to a finish.
6. Select the saved gesture and choose Practice. Start the camera when ready.
   Practice shows detected signs, locked stages and the action on a sample window.
7. Leave Practice, switch the gesture On, then turn on hand control. Focus the
   intended app or dialog. The window active at completion receives the action.
8. For Move window, hold the final conditions and move the hand or hands
   assigned a sign. Change a required condition to place the window.
   Release the finish pose before repeating the gesture.
9. Pause hand control with Ctrl+Alt+H or the on-screen control. Close the
   main preview window to exit this preview and stop its camera.

Thumb up and Thumb down remain in Statics for volume control. The sequence
editor offers Peace and love, Thumb up, Thumb down, Closed fist and Open hand.
Each dynamic gesture has its own action and On/Off setting. Edit, Duplicate,
Delete, Import and Export are available in the gesture library. Imported and
duplicated gestures start off.

OPTIONAL EXAMPLES

In Gestures > Dynamics, open the ... menu and choose Add preset · Close with
right hand. In Practice, open your right hand, then make a fist. Your left
hand can be visible or out of view. If another enabled gesture uses the same
sequence, switch that gesture off before trying the preset on the desktop.

For the other examples, choose Import gesture... from the same menu and select
an examples/*.handgi.json file. Each import starts off. You can edit its signs,
timing or action before enabling it.

WINDOW ACTIONS

Move, Close, Minimize, Maximize, Restore and Open Start are supported.
Close sends Alt+F4 to the active visible window or dialog. The application can
ask you to save, and Windows can restrict input to higher-privilege windows.
Move stops when a required hand condition is lost or the active app changes.

PREVIEW DATA AND CAMERA

Saved gestures, settings and logs live in the data folder beside this file.
That is persistent application data, not temporary storage. Copy the entire
extracted folder when moving the preview. Close the preview before moving it.

Opening the launcher again while this same preview is running reopens its
window and keeps its current camera state. Use Stop camera if you previously
started it. No camera is opened by the package build or verification.

This is a prerelease for trying the sequence editor and runtime. Automated
checks and public-photo recognition do not certify recognition of your hands,
camera, lighting or a natural two-hand movement. Use Practice to inspect the
actual detected signs before enabling window actions. If two enabled sequences
match at once, HandGI reports the conflict and performs no action.

PACKAGE CONTENTS

HandGI/                  Application, private Windows x64 runtime and models
licenses/                Tlachihuani and bundled dependency/model notices
examples/                Optional disabled gesture exports to import yourself
package.manifest.json    Version, per-file sizes and SHA-256 hashes

The ZIP's adjacent .sha256 file checks download integrity. The package is not
an installer and does not register a Windows service, startup item or shortcut.
It is unsigned; checksums identify the distributed bytes, not a publisher.
