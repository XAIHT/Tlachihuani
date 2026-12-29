if (args is ["--palm-replay", var palmOutput, var palmDevice, var palmSource, .. var palmPhotos])
    return PalmMediaChecks.Run(palmOutput, palmDevice, palmSource, palmPhotos);
if (args is ["--side-replay", var sideOutput, var sideDevice, var sideClip, .. var sidePhotos])
    return SideMediaChecks.Run(sideOutput, sideDevice, sideClip, sidePhotos);
if (args is ["--tab-sessions", var sessionOutput]) return GestureTabSessionChecks.Run(sessionOutput);
if (args is ["--tilt-checks"])
{
    PalmDirectionChecks.Run();
    ImpulseDenoiserChecks.Run();
    SideHandChecks.Run();
    TiltEvidenceChecks.Run();
    GestureTabKeysChecks.Run();
    return 0;
}
if (args is ["--tilt-ui", var tiltOutput, var tiltMode]) return TiltTabUiChecks.Run(tiltOutput, tiltMode);
if (args is ["--tilt-photos-cpu", var cpuOutput, .. var cpuPhotos]) return TiltPhotoChecks.Run(cpuOutput, cpuPhotos, cpu: true);
if (args is ["--tilt-photos", var photoOutput, .. var photos]) return TiltPhotoChecks.Run(photoOutput, photos);
if (args is ["--release-settings", var defaultsOutput]) return HandGIReleaseDefaultsChecks.Run(defaultsOutput);
if (args is ["--release-settings-package", var releaseFile, var packageSettingsOutput]) return HandGIReleaseDefaultsChecks.Run(packageSettingsOutput, releaseFile);
if (args is ["--gesture-optional-hands", var optionalOutput]) return OptionalHandChecks.Run(optionalOutput);
if (args is ["--gesture-examples", var exampleSource, var exampleOutput]) return GestureExampleChecks.Run(exampleSource, exampleOutput);
if (args is ["--preview-lifecycle", var packagePreviewOutput, var packageExecutable]) return await PreviewLifecycleChecks.Run(packagePreviewOutput, packageExecutable);
if (args is ["--preview-lifecycle", var previewOutput]) return await PreviewLifecycleChecks.Run(previewOutput);
if (args is ["--gesture-coordinator-regressions"]) return GestureCoordinatorChecks.Run();
if (args is ["--gesture-delivery-checks"]) return GestureDeliveryChecks.Run();
if (args is ["--gesture-chrome-close", var chromeOutput, var chromeExecutable]) return ChromeGestureCloseChecks.Run(chromeOutput, chromeExecutable);
if (args is ["--gesture-explorer-close", var explorerOutput]) return ExplorerGestureCloseChecks.Run(explorerOutput);
if (args is ["--gesture-explorer-video", var videoExplorerOutput, var frameTrace]) return ExplorerGestureCloseChecks.Run(videoExplorerOutput, frameTrace);
if (args is ["--gesture-background-service", var backgroundOutput]) return BackgroundGestureServiceChecks.Run(backgroundOutput);
if (args is ["--gesture-notification-regressions", var notificationOutput]) return GestureNotificationChecks.Run(notificationOutput);
if (args is ["--gesture-practice-layout", var practiceMode, var practiceOutput]) return GesturePracticeUiChecks.Run(practiceOutput, practiceMode);
if (args is ["--real-hand-replay", var replayOutput, var fixtures]) return RealHandReplayChecks.Run(replayOutput, fixtures);
if (args.Length >= 1 && args[0] is "--gesture-video-replay" or "--gesture-video-repeat") return GestureVideoReplayChecks.Run(args);
if (args.Length >= 1 && args[0] == "--gesture-video-cadence") return GestureVideoCadenceChecks.Run(args);
if (args is ["--gesture-runtime-regressions"]) return GestureRuntimeChecks.Run();
if (args is ["--gesture-stability", var stabilitySettings]) return GestureStabilityChecks.Run(stabilitySettings);
if (args is ["--gesture-start-index"]) return GestureStartIndexChecks.Run();
if (args.Length > 0 && args[0] == "--gesture-recording-session") return GestureRecordingSessionChecks.Run(args);
if (args is ["--logged-close-replay"]) return GestureRuntimeChecks.RunLoggedClose();
if (args is ["--gesture-timing-sweep"]) return GestureTimingSweep.Run();
if (args is ["--gesture-window-regressions"]) return WindowGestureActionChecks.Run();
if (args is ["--hand-frame-replay", var replayFolder, .. var replays] && replays.Length > 0) return HandFrameSignChecks.ReplayOnly(replayFolder, replays);
if (args is ["--resize-video-noise", var noisyPixels, var noisyPts, var noisySettings, var noisyOutput, var firstTrial, var trials]
    && int.TryParse(firstTrial, out int firstIndex) && int.TryParse(trials, out int trialCount))
    return ResizeNoiseChecks.Run(noisyPixels, noisyPts, noisySettings, noisyOutput, firstIndex, trialCount);
if (args is ["--reach-stress", var stressFrames, var stressSettings, var stressOutput])
    return ReachStressChecks.Run(stressFrames, stressSettings, stressOutput);
if (args is ["--resize-video-live", var livePixels, var livePts, var liveSettings, var liveOutput])
{
    try { return NativeClipReplayChecks.Live(livePixels, livePts, liveSettings, liveOutput); }
    catch (Exception error) { Console.Error.WriteLine(error); return 1; }
}
if (args is ["--resize-window-replay", var clipFrames, var clipSettings, var clipOutput, .. var clipInput] && clipInput.Length <= 1)
{
    try { NativeClipReplayChecks.Run(clipFrames, clipSettings, clipOutput, clipInput.FirstOrDefault()); return 0; }
    catch (Exception error) { Console.Error.WriteLine(error); return 1; }
}
if (args is ["--resize-range-replay", var resizeFrames, var resizeSettings, var rangeOutput])
    return ResizeRangeReplayChecks.Run(resizeFrames, resizeSettings, rangeOutput);
if (args is ["--shipped-gestures", var gestureMaster])
{
    try { SignTuningChecks.Shipped(gestureMaster); return 0; }
    catch (Exception error) { Console.Error.WriteLine(error); return 1; }
}
if (args is ["--sign-tuning-checks"])
{
    try { SignTuningChecks.Run(); return 0; }
    catch (Exception error) { Console.Error.WriteLine(error); return 1; }
}
if (args is ["--static-settings-ui", var staticOutput]) {
    try { StaticSignSettingsChecks.Run(staticOutput); return 0; }
    catch (Exception error) { Console.Error.WriteLine(error); return 1; }
}
if (args is ["--motion-settings-ui", var motionOutput, var motionMode])
    return MotionSettingsUiChecks.Run(motionOutput, motionMode);
if (args is ["--hand-frame-windows", var frameWindowOutput]) return HandFrameSignChecks.RunWindows(frameWindowOutput);
if (args is ["--hand-frame-regressions", var frameOutput, .. var frameRecordings]) return HandFrameSignChecks.Run(frameOutput, frameRecordings);
if (args is ["--grip-point-regressions"]) return GripPointChecks.Run();
if (args is ["--absolute-window-lock" or "--windows-snap-drag", var lockOutput]) return AbsoluteWindowLockChecks.Run(lockOutput);
if (args is ["--claw-grab-regressions", var clawOutput]) return ClawGrabChecks.Run(clawOutput);
if (args is ["--claw-grab-regressions", var clawPhotoOutput, var clawFrames]) return ClawGrabChecks.Run(clawPhotoOutput, clawFrames);
// Opens one owned window and grabs it with a scripted claw at camera pace, so the lock shape can be watched
// and photographed. Writes holding.txt mid-grab and waits up to 60 s for continue.txt before letting go.
if (args is ["--claw-grab-demo", var demoOutput]) return ClawGrabChecks.RunDemo(demoOutput);
// Opens the gesture editor with a Claw open → Claw closed Move window gesture, Lock ticked and the sign list open,
// and keeps it on screen until "close-preview" appears in the output folder (or two minutes pass).
if (args is ["--claw-editor-preview", var clawEditorOutput]) return GestureStateMachineUiChecks.RunClawPreview(clawEditorOutput);
if (args is ["--gesture-library-regressions", var libraryOutput]) return GestureLibraryChecks.Run(libraryOutput);
// Tlachihuani — Angela López Mendoza · XAIHT
// Tlachihuani.HandGI.Checks.exe --layout desktop|96dpi
//   Opens HandGI's windows on the main screen and checks their layout (docs/handgi.md). The visible
//   run tests\desktop\ServicesAndHandGI.ps1 starts it and has Shoter photograph every window.
if (args is ["--layout", var mode]) return HandGILayoutChecks.Run(mode);
if (args is ["--control-pipe"]) return await ControlPipeChecks.Run();
if (args is ["--host-regressions"]) { await GestureHostChecks.Run(); return 0; }
if (args is ["--decision-regressions", var output]) return GestureDecisionChecks.Run(output);
if (args is ["--gesture-graph-layout", var diagramMode, var diagramOutput]) return GestureStateMachineUiChecks.Run(diagramOutput, diagramMode);
if (args is ["--gesture-graph-regressions", var graphOutput]) return GestureStateMachineChecks.Run(graphOutput);
if (args is ["--ui-regressions"]) return GestureUiChecks.Run();
if (args is ["--engine-regressions"]) { await GestureEngineChecks.Run(); return 0; }
Console.WriteLine("       --side-replay OUTPUT cpu|gpu BGRA|--noise LEFT_PHOTOS... RIGHT_PHOTOS... TILTED_CONTROLS...");
Console.WriteLine("       --tilt-checks | --tab-sessions OUTPUT | --tilt-ui OUTPUT desktop|96dpi | --tilt-photos OUTPUT BACKS... PALMS...");
Console.WriteLine("Usage: Tlachihuani.HandGI.Checks.exe --layout desktop|96dpi | --control-pipe | --host-regressions | --engine-regressions | --decision-regressions OUTPUT | --ui-regressions | --gesture-graph-regressions OUTPUT | --gesture-graph-layout desktop|96dpi OUTPUT | --hand-frame-regressions OUTPUT [FRAMES.jsonl ...] | --hand-frame-windows OUTPUT | --hand-frame-replay OUTPUT FRAMES.jsonl ... | --absolute-window-lock OUTPUT | --grip-point-regressions");
Console.WriteLine("       --resize-video-live BGRA TIMESTAMPS SETTINGS OUTPUT | --resize-video-noise BGRA TIMESTAMPS SETTINGS OUTPUT FIRST COUNT | --reach-stress FRAMES SETTINGS OUTPUT");
Console.WriteLine("       --sign-tuning-checks | --static-settings-ui OUTPUT | --motion-settings-ui OUTPUT desktop|96dpi | --shipped-gestures SETTINGS");
Console.WriteLine("       --gesture-stability SETTINGS");
return 2;
