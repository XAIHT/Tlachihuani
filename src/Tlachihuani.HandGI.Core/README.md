# HandGI engine

The capture and inference engine behind [HandGI in 1.9.0](../../docs/handgi.md). The [signed-in-user application](../Tlachihuani.HandGI/README.md) consumes the engine’s per-frame hand observations, evaluates the user’s gesture sequences and sends desktop actions.

- **Capture**: the camera ([CameraCapture.cs](Capture/CameraCapture.cs)).
- **Vision**: palm detection and 21 hand landmarks, with [two-hand track identity](Vision/TwoHandIdentityTracker.cs). [OpenPalmEvidence](Vision/OpenPalmEvidence.cs) tests finger extension when the open-palm and unclassified model scores compete. [ClawEvidence](Vision/ClawEvidence.cs) measures **Claw open** and **Claw closed** from the joints alone, [CornerEvidence](Vision/CornerEvidence.cs) does the same for the four hand frames, and [FrameRoom](Vision/FrameRoom.cs) measures how far a hand can move before the camera stops seeing what a held sign needs; all three read the hand model’s joints, never the camera picture.
- **Gestures**: classification of the five model signs, taught static signs and static audio decisions. Sequence stages use those five, the back of the hand, the two claw signs from ClawEvidence and each hand’s own two frames from CornerEvidence. The engine reports each tracked hand’s identity, sign and confidence. A stage can also require a hand to be present or absent, or ignore it. The app’s sequence matcher evaluates those conditions.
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
