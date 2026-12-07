# HandGI configurable gesture sequences · 5 December 2026

The requested `1.3.0-preview.1` implementation and isolated HandGI preview package
were built and checked in the verified visible development console. The camera
remained off. The installed Tlachihuani services and their settings were not
replaced. No commit, tag, push or publication was performed.

This is prerelease evidence, not live-camera acceptance with Ángela. The latest
stable Tlachihuani release remains 1.2.0. Artifact directory names sometimes use
6 December UTC; this record uses the user's 5 December date in Mexico City.

## Implemented behavior

- A saved library of up to 1,000 independently named, enabled and assigned gestures.
  New, duplicate and imported gestures start Off. Checksummed snapshots recover
  from an incomplete write. Search, paging, edit, duplicate, delete, import and
  export support larger libraries.
- Each diagram contains up to 100 synchronized anatomical Left/Right sign pairs,
  transitions, Start/Finish states, branches, cycles, a total deadline and a
  configurable confidence threshold. The editor supports fit, zoom, pan, undo,
  redo, maximize, minimize and restore. Cancel leaves the saved definition intact.
- Both hands are inferred from the same camera frame and assigned independent
  identities. The five sequence signs are Thumb up, Thumb down, Closed fist,
  Open hand and Peace and love. Static volume controls remain the two thumbs;
  existing independent custom-sign teaching remains available.
- The temporal matcher requires simultaneous pairs held for 200 ms, fresh frames,
  stable hand identities and completion inside the gesture's time limit. Tracking
  loss, pause, edits and stale frames cancel progress. Conflicting completions do
  not arbitrarily select an action. A release interval prevents immediate repeats.
- Typed actions move, close, minimize, maximize or restore a verified external
  window, or open Start. Move follows the two-hand midpoint while the final sign
  pair remains held. Target validation excludes HandGI, system and elevated
  windows. Normal close allows the application to ask to save its document.
- Practice pauses all actions, shows each detected sign and confidence, stage
  progress, correction feedback and a large green completion banner. A sample
  window demonstrates the action; target selection applies after practice.
  Camera start is explicit. Closing practice leaves hand control paused.

See [HandGI](../handgi.md) for operation and [release notes](../releases/v1.3.0-preview.1.md)
for the package. Physical hand contact and arbitrary movement paths are not
sequence conditions in this preview.

## Observed source checks

Primary suite: `artifacts/handgi-sequence-prerelease/full-suite-20261205-201840`.
Its `suite.log`, per-check results and native rendered images retain the evidence.

| Check | Observed result |
|---|---|
| Release build of HandGI and checks | Passed, zero warnings and errors |
| Gesture library | 10/10 |
| Graph model and persistence | 23/23 |
| Static decision regressions | 31/31 |
| Temporal sequence matcher | 17/17 |
| Production coordinator using supplied frames | Six cases passed; camera engine never created |
| Existing engine, host, teaching, UI and pipe checks | Passed; four dispatch checks |
| CPU model self-test | 14 passes, two compatibility/performance warnings, zero failures |
| GPU model self-test | 16 passes, zero warnings or failures |
| Native actions on disposable owned windows | 11 groups passed |
| Library and practice windows | 30 native checks at 96 DPI and 30 at 144 DPI |
| Two-hand editor | 113 UI/document checks at each of 96 and 144 DPI |
| Source preview lifecycle | 11 checks passed |
| Actual packaged preview lifecycle | 12 checks passed |
| Optional example files | Six imported Off, enabled in isolation and uniquely matched together |

Native action checks include own-window refusal, stale target identity, practice
without effects, completion validation, maximize/restore/minimize, moving and
screen bounds, loss/stall/confidence release, and a normal close/save callback.
The actual Windows Start key was **not injected**. Its sequence and action routing
are implemented; real shell activation remains a manual check.

The editor checks include 100 stages, selection/connection, serialization,
Accept/Cancel, scrolling, fit and maximize/minimize/restore. The library/practice
checks cover normal, minimum and maximized sizes, target selection and production
feedback rendering. Images named `fixture-*-camera-off.png` use supplied matcher
results and are labelled test fixtures. They are not live-camera demonstrations.

## Real-photograph model replay

Final evidence:
`artifacts/handgi-sequence-prerelease/final-real-hands/real-hand-replay.json`.
The run passed **960 frames**, with zero failures: 16 scenarios, 30 frames each,
on CPU and NVIDIA GPU. It exercises the actual image-to-landmark-to-sign pipeline,
separately from synthetic numerical model equivalence and temporal matcher tests.

Fixtures come from Google's public
[MediaPipe assets](https://storage.googleapis.com/mediapipe-assets/thumb_up.jpg):
`thumb_up.jpg`, `fist.jpg`, `victory.jpg`, `left_hands.jpg`, `right_hands.jpg` and
`pointing_up.jpg`. The replay names every rotation, mirror, crop, context margin
and two-photo composition. It covers all five signs in both hand lanes, two hands
in one frame, rejection of duplicate anatomical hands, an unsupported pointing
sign, and a blank frame after hands. These are photographs and deterministic
transformations, not natural two-hand video or Ángela's hands.

The official [thumb-up annotation](https://raw.githubusercontent.com/google-ai-edge/mediapipe/v0.10.14/mediapipe/tasks/testdata/vision/thumb_up_landmarks.pbtxt),
with the equivalent fist and victory annotations in the same directory, identifies
those original photographs as Right. Ground truth follows those annotations;
mirroring the preview alone does not change anatomical lane names.

Acquisition is bounded to the first ten frames, followed by 20 required correct,
stable-identity frames. The tight left open-hand crop stabilized at frame six on
both devices; other final scenarios stabilized at frame zero. The JSON's
`StableAcquisitionAt30FpsMs` is a nominal frame-to-time conversion, **not measured
live-camera latency**. Every frame is retained, including acquisition frames.

The model probabilities are not inflated to manufacture a match. The preview's
default required confidence is 55%, configurable up to 99%. Low-confidence crop
refinement uses actual classifier results only when they agree on the winning
class and physical/anatomical hand, and leaves base tracking geometry intact.
The model bundle and its pinned hashes are unchanged.

## Failures retained and corrections

Earlier results remain in `real-hands`, `real-hands-2`, `real-hands-3` and
`real-hands-4` beneath `artifacts/handgi-sequence-prerelease`. They are not replaced
by the successful run. They exposed incorrect fixture handedness assumptions,
edge-crop acquisition failures, an overly strict fixed confidence gate, and an
experimental crop refinement that incorrectly changed tracking geometry.

The fixes used official handedness labels, bounded detector context retry,
configurable confidence and probability-only crop refinement. The final test
also replaced an arbitrary three-frame settling assumption with explicit bounded
acquisition plus 20 stable frames. That change and the frame-six acquisition
result are disclosed above rather than counted as immediate detection.

PowerShell initially did not wait for a GUI model self-test invoked with `&`.
Another harness attempt failed to retain its process handle and received a null
exit code. The final runner uses `Start-Process -NoNewWindow -PassThru`, retains
the owned handle, waits and reads the real exit code. Job
`020-model-exit-and-package.ps1.log` records both sequential self-tests exiting
zero. Job `021-packaged-preview-and-git.ps1.log` records the final package
lifecycle and source diff checks. These harness faults are separate from model
recognition failures.

Final packaging review also found that the optional examples' original suffix
did not match the Import dialog's default filter. The six files now use
`.handgi.json`, matching exports and the dialog. Job
`022-final-example-import-package.ps1.log` rechecked all six imports and rebuilt
the ZIP with corrected instructions. No recognition or action code changed in
that packaging correction. Job `023-final-package-and-handoff.ps1.log` then
passed all six imports from the final package, all 12 lifecycle checks against
its actual executable, and the final Git diff whitespace check.

## Package evidence

Artifact: `dist/Tlachihuani-1.3.0-preview.1-HandGI-windows-x64.zip`.

- Size: **83,619,663 bytes**.
- SHA-256: **55C27E490D6990B0E869B1CF7A0E38F12372D8625CD18BD2ED1460D54F67B66B**.
- All **313** ZIP entries verified by hash and length.
- Seven product binaries verified for numeric and informational version metadata.
- Private Windows x64 runtime, three pinned models, licenses and six disabled
  examples verified.
- Build evidence:
  `artifacts/handgi-preview-builds/20261206-023641-1cf66ce8/verification.json`.
- Packaged lifecycle:
  `artifacts/handgi-sequence-prerelease/final-packaged-lifecycle/preview-lifecycle-result.txt`.

The actual packaged executable visibly opened with the prerelease in its title,
reported `camera_off`, paused hand control, version `1.3.0-preview.1`, two static
signs and zero enabled dynamic gestures. Its PID, creation time, executable and
service record matched the owned launch. Closing the main preview window ended
that process successfully and removed its record. The preview uses isolated
persistent data and does not import or overwrite installed HandGI's settings.

This is a self-contained **HandGI preview ZIP**, not a full Tlachihuani installer.
No installed SCM service or clean-machine installation was qualified here.

## Remaining manual acceptance

With Ángela explicitly starting the camera, confirm anatomical lane assignment,
each real sign, natural transitions, crossing/occlusion recovery, comfortable
timing, false activations and sustained Move behavior on her camera and lighting.
Then confirm real Start activation and application-specific close/save behavior.
The preview provides visible feedback for this trial; automated checks do not
establish these outcomes. No camera footage was captured during this verification.

Reproduce camera-off source checks with
`tests/desktop/HandGIGestureSequences.ps1` in a verified foreground console.
Supply `-Fixtures` for a folder containing the six public photographs listed
above. Package with `scripts/Build-HandGI-Preview.ps1`; both scripts keep scratch
and evidence outside Windows user profiles. External dependency pins were not
changed; internal project version references match the prerelease.
