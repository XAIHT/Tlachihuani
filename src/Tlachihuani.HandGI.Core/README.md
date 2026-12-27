# HandGI engine

The capture and inference engine behind [HandGI in 1.12.0](../../docs/handgi.md). The [signed-in-user application](../Tlachihuani.HandGI/README.md) consumes the engine’s per-frame hand observations, evaluates the user’s gesture sequences and sends desktop actions.

- **Capture**: the camera ([CameraCapture.cs](Capture/CameraCapture.cs)).
- **Vision**: palm detection and 21 hand landmarks, with [two-hand track identity](Vision/TwoHandIdentityTracker.cs). [OpenPalmEvidence](Vision/OpenPalmEvidence.cs) checks finger extension. [SideHandEvidence](Vision/SideHandEvidence.cs) checks for an upright hand with the little-finger edge toward the camera. [TiltEvidence](Vision/TiltEvidence.cs) measures finger direction in camera pixels. It reserves up to 12° from vertical for upright poses and 18° through 100° for tilted poses. When handedness is uncertain, two depth measurements can help distinguish the palm from the back. [ClawEvidence](Vision/ClawEvidence.cs) measures **Claw open** and **Claw closed** from the joints alone, [CornerEvidence](Vision/CornerEvidence.cs) does the same for the four hand frames, and [FrameRoom](Vision/FrameRoom.cs) measures how far a hand can move before the camera stops seeing what a held sign needs; all three read the hand model’s joints, never the camera picture.
- **Noise and side-hand acquisition**. [SamplerGraph](Vision/SamplerGraph.cs) reduces isolated bright and dark pixels. On a weak acquisition the tracker can vary the crop, recover contrast and check a reflected view with fresh pixels. A side sign requires at least 90% presence, four straight fingers together within 25° of vertical, sufficient depth and an unambiguous thumb direction that agrees with the assigned hand. See [the fit and replay limits](../../docs/verification/2026-12-27-handgi-side-hands.md#calibration).
- **Tracking through a miss**: [HandTracker](Vision/HandTracker.cs) retries a failed close-up from the last good position of the hand for up to six pictures, so a hand lost for a moment returns with the same identity. A close-up that now shows the other hand is rejected. A hand below the 0.90 presence level is passed on as unclear.
- **Gestures** offers 18 signs. These include five model signs, the upright back of the hand, two claws, four frames, four tilted signs and the two [side hands](../../docs/handgi.md#side-hands). Each hand has 13 named choices plus Present, Not present and Indifferent. [GestureFusion](Gestures/GestureFusion.cs) checks orientation before scoring the built-in sign or its taught replacement. The per-hand observations carry the tracked identity and measured pose to Dynamics.
- **Keyboard actions** include page keys and one-shot Alt+Tab and Ctrl+Tab. [PageKeys](Input/PageKeys.cs) shares a keyboard gate with [GestureTabKeys](../Tlachihuani.HandGI/GestureTabKeys.cs). The signed-in app manages [modifier ownership](../Tlachihuani.HandGI/WindowGestureTab.cs) and interruption. Only a finish stage in Dynamics can keep a key down. See [camera-off checks](../../docs/verification/2026-12-22-handgi-tilt-tab.md).
- **Audio**: the sound volume and mute ([VolumeController.cs](Audio/VolumeController.cs)).
- **Gpu**: ONNX Runtime on a graphics chip through DirectML, or on the processor
  ([OrtFactory.cs](Gpu/OrtFactory.cs)). On a chip the runtime refuses to run any part of a
  model on the processor, so "GPU only" is enforced, not just promised.
  [GpuCatalog.cs](Gpu/GpuCatalog.cs) chooses: an NVIDIA GTX 1060 or newer first, then any
  other DirectX 12 chip; no CUDA installation is needed. A chip of another maker first proves
  itself while the processor already reads the camera ([ChipTrial.cs](Engine/ChipTrial.cs)).
  The processor uses at most four threads and always leaves one for the window.
- **Engine**: the frame loop, the [ordered observation buffer](Engine/GestureObservationBuffer.cs), the settings and the pinned models
  ([ModelCatalog.cs](Engine/ModelCatalog.cs)). The files, their licenses and their
  hashes are listed in [assets/handgi](../../assets/handgi/README.md).
- **Onnx** and **Training**: reading ONNX and TensorFlow Lite models, and training the
  signs a user teaches.
- **SelfTest**: `Tlachihuani.HandGI.exe selftest`.
- **Util**: HandGI's per-user folder, its log and the [performance-counter clock](Util/QpcClock.cs) used for capture timestamps.

Code that runs on every camera frame and in tight GPU or training loops is marked
`tlachihuani:trace-off`; its own messages still reach Tlachihuani.log through
HandGI's log bridge.
