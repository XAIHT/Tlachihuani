TLACHIHUANI @VERSION@ - HANDGI PREVIEW
Angela Lopez Mendoza / XAIHT

These instructions apply to the standalone HandGI preview. Installed editions
of Tlachihuani use their own settings and have additional signs and actions.

GET STARTED

1. Extract the complete ZIP into a writable folder.
2. Open Start-HandGI-Preview.cmd. No installation or .NET download is needed.
   The preview starts with its camera off. Your installed Tlachihuani stays separate.
3. In Gestures > Dynamics, choose New gesture. Give it a name and an action.
4. In the original 1.3.0-preview.1 editor, choose a left and a right sign for
   each stage. Connect the stages and mark the start and at least one finish.
   Hold the two signs together for 200 milliseconds. In builds that offer
   Present, Not present and Indifferent, these mean any visible sign, a hand
   out of view and a hand you can ignore. Use the hold times shown in that editor.
5. Set the time limit and confidence. Complete the sequence within the time
   shown by your build. Select Accept to save.
   New gestures start off. The library supports up to 1,000 gestures and
   100 stages per gesture, with branches and loops that lead to a finish.
6. Select the saved gesture and choose Practice. Start the camera when ready.
   Practice shows detected signs, locked stages and the action on a sample window.
7. Leave Practice, switch the gesture On, then turn on hand control. Check the
   selected target before using a window action.
8. In the original preview, Move window follows the midpoint of both hands
   while you hold the final pair of signs. Release the pose to stop moving
   the window and before repeating the gesture.
9. Pause hand control with Ctrl+Alt+H or the on-screen control. Close the
   main preview window to exit this preview and stop its camera.

Thumb up and Thumb down remain in Statics for volume control. The sequence
editor offers Peace and love, Thumb up, Thumb down, Closed fist and Open hand.
Each dynamic gesture has its own action and On/Off setting. Edit, Duplicate,
Delete, Import and Export are available in the gesture library. Imported and
duplicated gestures start off.

OPTIONAL EXAMPLES

If the Gestures > Dynamics menu offers Add preset - Close with right hand,
try it in Practice. Open your right hand, then make a fist. Your left hand
can be visible or out of view. If another enabled gesture uses the same
sequence, switch that gesture off before trying the preset on the desktop.

For bundled examples, choose Import gesture... in the Dynamics menu and
select a .handgi.json file from the examples folder. Each import starts off.
You can edit its signs, timing or action before enabling it.

WINDOW ACTIONS

Move, Close, Minimize, Maximize, Restore and Open Start are supported.
Close requests a normal close of the target window. The application can ask
you to save. Use a regular application window at the same permission level.
Move stops when a required hand condition is lost.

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
