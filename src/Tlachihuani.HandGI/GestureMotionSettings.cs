// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (Confidence and LockTime are read for every stage on every camera frame)
namespace HandGI.App;

// The editor and the loader share bounds and units. Changes produce a new value so
// snapshots, undo and in-flight grabs can safely share the previous value.
internal sealed record GestureMotionField(string Group, string Label, string Hint, string Unit,
    double Minimum, double Maximum, double Step, Func<GestureMotionSettings, double> Read,
    Func<GestureMotionSettings, double, GestureMotionSettings> Write);

internal sealed record GestureMotionSettings
{
    internal static GestureMotionSettings Default { get; } = new();

    // Recognition
    public double LockMilliseconds { get; init; } = -1;
    public double ConfirmationFrames { get; init; } = 2;
    public double ConfidencePercent { get; init; } = 0;
    public double KeepConfidencePercent { get; init; } = 50;
    public double MissingToleranceMilliseconds { get; init; } = -1;
    public double PrelockGapMilliseconds { get; init; }
    public double RequiredEvidencePercent { get; init; }
    public double SpikeThreshold { get; init; } = .12;
    public double JitterBand { get; init; } = .002;
    public double JitterMultiplier { get; init; } = 1.5;
    public double NoiseMemoryMilliseconds { get; init; } = 200;

    // Tracking
    public double ReleaseFrames { get; init; } = 2;
    public double ReleaseMilliseconds { get; init; } = 60;
    public double PairedReleaseFrames { get; init; } = 3;
    public double PairedReleaseMilliseconds { get; init; } = 130;
    public double LostMilliseconds { get; init; } = 400;
    public double OutOfViewMilliseconds { get; init; } = 1200;
    public double PairedLossMilliseconds { get; init; } = 1800;
    public double OverlapMilliseconds { get; init; } = 2000;
    public double EdgeZone { get; init; } = 0.06;

    // Response
    public double MinimumCutoffHz { get; init; } = 1.25;
    public double SpeedCoefficient { get; init; } = 20;
    public double DerivativeCutoffHz { get; init; } = 4;
    public double AccelerationWeight { get; init; } = 1;
    public double AccelerationIntervalMilliseconds { get; init; } = 20;
    public double NoiseFloor { get; init; } = 0.04;
    public double MaximumSpeed { get; init; } = 2;
    public double RecoverySpeed { get; init; } = 4;
    public double RecoveryIntervalMilliseconds { get; init; } = 40;

    // Scaling
    public double CameraMargin { get; init; } = 0.02;
    public double MinimumCameraRoom { get; init; } = 0.2;
    public double HorizontalGain { get; init; } = 1;
    public double VerticalGain { get; init; } = 1;
    public double HorizontalOffset { get; init; } = 0;
    public double VerticalOffset { get; init; } = 0;

    // Output geometry
    public double Stride { get; init; } = 1;
    public double ReferenceDpi { get; init; }
    public double AspectRatio { get; init; }
    public double InertiaMilliseconds { get; init; }
    public double Gravity { get; init; }
    public double GravityRadius { get; init; } = 60;
    public double ScreenWidthMm { get; init; }
    public double ScreenHeightMm { get; init; }
    public double PhysicalPpi { get; init; }
    public double StrideMm { get; init; }
    public double SpeedMmPerSecond { get; init; }
    public double AccelerationMmPerSecond2 { get; init; }
    public double GravityMmPerSecond2 { get; init; }
    public double GravityRadiusMm { get; init; } = 10;
    public double GravityResponseMilliseconds { get; init; } = 70;

    // Resize
    public double NearWidth { get; init; } = 0.66;
    public double NearHeight { get; init; } = 0.68;
    public double FarWidth { get; init; } = 0.85;
    public double FarHeight { get; init; } = 1.24;
    public double SpanResponseMilliseconds { get; init; } = 100;
    public double EndBand { get; init; } = 0.11;
    public double MinimumWidth { get; init; } = 10;
    public double MinimumHeight { get; init; } = 10;

    // Window
    public double DisplayResponseMilliseconds { get; init; } = 24;
    public double FastResponseMilliseconds { get; init; } = 6;
    public double ResizeWaitMilliseconds { get; init; } = 120;
    public double MaximumGrabSeconds { get; init; } = 120;

    internal float Confidence(float inherited) => ConfidencePercent == 0 ? inherited : (float)(ConfidencePercent / 100);
    internal long LockTime(long inherited) => LockMilliseconds < 0 ? inherited : (long)LockMilliseconds * 10_000L;

    internal string? Validate()
    {
        if (ConfidencePercent is > 0 and < 25) return "Choose 0 to inherit confidence or a value from 25 to 99%.";
        if (ReferenceDpi is > 0 and < 48) return "Use 0 for physical pixels or a reference of 48 to 768 dpi.";
        if (AspectRatio is > 0 and < .1) return "Use 0 for free scaling or an aspect ratio of at least 0.1.";
        if ((ScreenWidthMm > 0) != (ScreenHeightMm > 0)) return "Enter both screen dimensions or leave both at zero.";
        if ((SpeedMmPerSecond > 0 || AccelerationMmPerSecond2 > 0 || StrideMm > 0 || GravityMmPerSecond2 > 0) &&
            ScreenWidthMm == 0 && PhysicalPpi == 0) return "In Metric, enter the active screen width and height or physical pixels per inch.";
        foreach (var field in Fields)
        {
            double value = field.Read(this);
            if (!double.IsFinite(value) || value < field.Minimum || value > field.Maximum ||
                field.Step >= 1 && Math.Truncate(value) != value)
                return $"Check {field.Label} in {field.Group}. Use {field.Minimum} to {field.Maximum} {field.Unit}.";
        }
        return null;
    }

    internal static IReadOnlyList<GestureMotionField> Fields { get; } =
    [
        new("Recognition", "Lock time",
            "Use −1 for the gesture’s lock time. Otherwise this sign uses its own steady time and tolerance for missing samples.",
            "ms", -1, 5000, 1, m => m.LockMilliseconds, (m, n) => m with { LockMilliseconds = n }),
        new("Recognition", "Confirm sign",
            "Consecutive matching observations needed to start this sign. Higher values reject short false detections.",
            "frames", 1, 12, 1, m => m.ConfirmationFrames, (m, n) => m with { ConfirmationFrames = n }),
        new("Recognition", "Classifier confidence",
            "0 inherits the gesture setting. Use 25–99 for classifier signs. Claws and frames use measured joints.",
            "%", 0, 99, 1, m => m.ConfidencePercent, (m, n) => m with { ConfidencePercent = n }),
        new("Signal", "Confirmation gap",
            "Bridge brief unclear readings of this same tracked sign before confirmation. Zero requires consecutive matches.",
            "ms", 0, 200, 1, m => m.PrelockGapMilliseconds, (m, n) => m with { PrelockGapMilliseconds = n }),
        new("Signal", "Missing samples",
            "Use −1 for lock time plus recovery from one unclear picture on a short lock. Set 0 for no gaps or a positive value for an exact limit.",
            "ms", -1, 5000, 1, m => m.MissingToleranceMilliseconds, (m, n) => m with { MissingToleranceMilliseconds = n }),
        new("Signal", "Keep confidence",
            "Percentage of entry confidence needed to retain a classified sign. Hand frames and claws use joint geometry.",
            "%", 1, 100, 1, m => m.KeepConfidencePercent, (m, n) => m with { KeepConfidencePercent = n }),
        new("Signal", "Evidence threshold",
            "Required fraction of supporting observations since this sign started. Zero uses timing alone. A missing hand cannot finish.",
            "%", 0, 100, 1, m => m.RequiredEvidencePercent, (m, n) => m with { RequiredEvidencePercent = n }),
        new("Tracking", "Release samples",
            "A single grip releases once both the sample count and release time are met.",
            "frames", 1, 30, 1, m => m.ReleaseFrames, (m, n) => m with { ReleaseFrames = n }),
        new("Tracking", "Release time",
            "How long a single grip must show that it has let go.",
            "ms", 0, 2500, 1, m => m.ReleaseMilliseconds, (m, n) => m with { ReleaseMilliseconds = n }),
        new("Tracking", "Two-hand release samples",
            "Consecutive samples needed before this hand lets go of a paired resize.",
            "frames", 1, 30, 1, m => m.PairedReleaseFrames, (m, n) => m with { PairedReleaseFrames = n }),
        new("Tracking", "Two-hand release time",
            "Minimum time this hand must show release during a resize.",
            "ms", 0, 2500, 1, m => m.PairedReleaseMilliseconds, (m, n) => m with { PairedReleaseMilliseconds = n }),
        new("Tracking", "Lost in view",
            "Wait for a single hand whose joints are unclear in the middle of the picture.",
            "ms", 0, 5000, 10, m => m.LostMilliseconds, (m, n) => m with { LostMilliseconds = n }),
        new("Tracking", "Out of view",
            "Wait for a hand that disappeared at the edge during Move.",
            "ms", 0, 10000, 10, m => m.OutOfViewMilliseconds, (m, n) => m with { OutOfViewMilliseconds = n }),
        new("Tracking", "Resize tracking gap",
            "Freeze the window for up to this long if this hand disappears or its frame becomes unclear.",
            "ms", 0, 10000, 10, m => m.PairedLossMilliseconds, (m, n) => m with { PairedLossMilliseconds = n }),
        new("Tracking", "Overlapping hands",
            "How long to wait if the two visible hands obscure one another.",
            "ms", 0, 10000, 10, m => m.OverlapMilliseconds, (m, n) => m with { OverlapMilliseconds = n }),
        new("Tracking", "Edge band",
            "Fraction of each axis that counts as near a camera edge.",
            "ratio", 0, 0.5, 0.01, m => m.EdgeZone, (m, n) => m with { EdgeZone = n }),
        new("Response", "Spike threshold",
            "Check isolated jumps larger than this fraction of the screen against the next observation. Zero bypasses the check.",
            "ratio", 0, 1, .005, m => m.SpikeThreshold, (m, n) => m with { SpikeThreshold = n }),
        new("Response", "Steady band",
            "Ignore motion smaller than this fraction of one screen axis while at rest. Set to zero to disable the adaptive band.",
            "ratio", 0, .05, .0005, m => m.JitterBand, (m, n) => m with { JitterBand = n }),
        new("Response", "Noise multiplier",
            "Widen the steady band by the measured back-and-forth motion. Increase for shaky hands.",
            "×", 0, 5, .1, m => m.JitterMultiplier, (m, n) => m with { JitterMultiplier = n }),
        new("Response", "Noise memory",
            "Time over which the filter estimates small reversals near a stationary contact.",
            "ms", 10, 1500, 5, m => m.NoiseMemoryMilliseconds, (m, n) => m with { NoiseMemoryMilliseconds = n }),
        new("Response", "Steady filter",
            "Lower values smooth small shakes more strongly.",
            "Hz", 0.05, 60, 0.05, m => m.MinimumCutoffHz, (m, n) => m with { MinimumCutoffHz = n }),
        new("Response", "Speed response",
            "Increase to follow faster movement more closely.",
            "gain", 0, 200, 0.5, m => m.SpeedCoefficient, (m, n) => m with { SpeedCoefficient = n }),
        new("Response", "Velocity filter",
            "Lower values smooth the velocity estimate over a longer interval.",
            "Hz", 0.1, 60, 0.1, m => m.DerivativeCutoffHz, (m, n) => m with { DerivativeCutoffHz = n }),
        new("Response", "Acceleration",
            "Increase to respond sooner to starts and reversals. Zero disables the acceleration boost.",
            "×", 0, 10, 0.05, m => m.AccelerationWeight, (m, n) => m with { AccelerationWeight = n }),
        new("Response", "Acceleration interval",
            "Maximum time used to convert acceleration to a speed adjustment.",
            "ms", 0, 200, 1, m => m.AccelerationIntervalMilliseconds, (m, n) => m with { AccelerationIntervalMilliseconds = n }),
        new("Response", "Noise threshold",
            "Slower changes use the steady filter without a speed boost.",
            "span/s", 0, 1, 0.01, m => m.NoiseFloor, (m, n) => m with { NoiseFloor = n }),
        new("Response", "Response ceiling",
            "Speed where the filter stops increasing its responsiveness.",
            "span/s", 0.1, 20, 0.1, m => m.MaximumSpeed, (m, n) => m with { MaximumSpeed = n }),
        new("Response", "Catch-up speed",
            "Maximum travel per second after a tracking gap. First lock is always immediate.",
            "span/s", 0.1, 40, 0.1, m => m.RecoverySpeed, (m, n) => m with { RecoverySpeed = n }),
        new("Response", "Catch-up step",
            "Largest elapsed time used for one recovery step.",
            "ms", 1, 250, 1, m => m.RecoveryIntervalMilliseconds, (m, n) => m with { RecoveryIntervalMilliseconds = n }),
        new("Scaling", "Camera margin",
            "Extra space reserved at the edges after allowing for the current hand size.",
            "ratio", 0, 0.4, 0.005, m => m.CameraMargin, (m, n) => m with { CameraMargin = n }),
        new("Scaling", "Minimum usable span",
            "Use the full camera axis if the visible range is smaller than this fraction.",
            "ratio", 0.05, 1, 0.01, m => m.MinimumCameraRoom, (m, n) => m with { MinimumCameraRoom = n }),
        new("Scaling", "Horizontal travel",
            "Scale horizontal movement about the camera center.",
            "×", 0.1, 5, 0.01, m => m.HorizontalGain, (m, n) => m with { HorizontalGain = n }),
        new("Scaling", "Vertical travel",
            "Scale vertical movement about the camera center.",
            "×", 0.1, 5, 0.01, m => m.VerticalGain, (m, n) => m with { VerticalGain = n }),
        new("Scaling", "Horizontal offset",
            "Shift the tracked point right for positive values or left for negative values.",
            "ratio", -1, 1, 0.005, m => m.HorizontalOffset, (m, n) => m with { HorizontalOffset = n }),
        new("Scaling", "Vertical offset",
            "Shift the tracked point down for positive values or up for negative values.",
            "ratio", -1, 1, 0.005, m => m.VerticalOffset, (m, n) => m with { VerticalOffset = n }),
        new("Metric", "Active screen width",
            "Visible panel width excluding the bezel. Measure the monitor where this gesture starts.",
            "mm", 0, 10000, .1, m => m.ScreenWidthMm, (m, n) => m with { ScreenWidthMm = n }),
        new("Metric", "Active screen height",
            "Visible panel height in its current orientation. Both dimensions together override physical PPI.",
            "mm", 0, 10000, .1, m => m.ScreenHeightMm, (m, n) => m with { ScreenHeightMm = n }),
        new("Metric", "Physical pixel density",
            "Alternative to measured dimensions, for the current resolution. Windows display scaling is separate.",
            "ppi", 0, 2000, .1, m => m.PhysicalPpi, (m, n) => m with { PhysicalPpi = n }),
        new("Metric", "Stride",
            "Spacing between steps on the display. Zero uses the pixel stride.",
            "mm", 0, 250, .01, m => m.StrideMm, (m, n) => m with { StrideMm = n }),
        new("Metric", "Speed limit",
            "Maximum target travel along the screen after first lock. Zero follows movement without a speed cap.",
            "mm/s", 0, 20000, .1, m => m.SpeedMmPerSecond, (m, n) => m with { SpeedMmPerSecond = n }),
        new("Metric", "Acceleration limit",
            "Maximum change in tracking velocity per second. Zero disables this limit. The first lock and release stay immediate.",
            "mm/s²", 0, 100000, .1, m => m.AccelerationMmPerSecond2, (m, n) => m with { AccelerationMmPerSecond2 = n }),
        new("Metric", "Edge gravity",
            "Pull toward nearby screen edges during a hold. Zero disables physical attraction.",
            "mm/s²", 0, 100000, .1, m => m.GravityMmPerSecond2, (m, n) => m with { GravityMmPerSecond2 = n }),
        new("Metric", "Gravity radius",
            "Physical distance from the screen boundary where edge gravity starts.",
            "mm", 0, 500, .1, m => m.GravityRadiusMm, (m, n) => m with { GravityRadiusMm = n }),
        new("Metric", "Gravity response",
            "Time constant for edge attraction. Longer values let the pull build farther before it settles.",
            "ms", 1, 500, 1, m => m.GravityResponseMilliseconds, (m, n) => m with { GravityResponseMilliseconds = n }),
        new("Output", "Stride",
            "Spacing of output steps. One pixel gives continuous pixel positioning. Screen edges remain reachable.",
            "px", 1, 256, 1, m => m.Stride, (m, n) => m with { Stride = n }),
        new("Output", "Reference DPI",
            "0 uses physical pixels. Set 48–768 to scale stride and gravity radius with the display DPI. At 96 dpi, a 150% display scales them by 1.5.",
            "dpi", 0, 768, 1, m => m.ReferenceDpi, (m, n) => m with { ReferenceDpi = n }),
        new("Output", "Aspect ratio",
            "0 maps both axes independently. Otherwise enter the width divided by height of the desired movement space. For 16:9 use 1.778.",
            "W/H", 0, 10, .001, m => m.AspectRatio, (m, n) => m with { AspectRatio = n }),
        new("Output", "Inertia",
            "Smoothing time for movement after the first lock. Increase to damp abrupt direction changes.",
            "ms", 0, 500, 1, m => m.InertiaMilliseconds, (m, n) => m with { InertiaMilliseconds = n }),
        new("Output", "Edge gravity",
            "Pull toward the nearest screen edge. 0 disables attraction and 100 snaps inside the entire radius.",
            "%", 0, 100, 1, m => m.Gravity, (m, n) => m with { Gravity = n }),
        new("Output", "Gravity radius",
            "Distance from a screen edge where attraction starts, in pixels at the reference DPI.",
            "px", 0, 1024, 1, m => m.GravityRadius, (m, n) => m with { GravityRadius = n }),
        new("Resize", "Near horizontal span",
            "Allowance for the inward reach of this index finger when the frame closes.",
            "×", 0, 1.5, 0.01, m => m.NearWidth, (m, n) => m with { NearWidth = n }),
        new("Resize", "Near vertical span",
            "Allowance for the inward reach of this thumb when the frame closes.",
            "×", 0, 1.5, 0.01, m => m.NearHeight, (m, n) => m with { NearHeight = n }),
        new("Resize", "Outer horizontal reserve",
            "Increase to reach full width with less separation. Scales with the visible finger span.",
            "×", 0, 1.5, 0.01, m => m.FarWidth, (m, n) => m with { FarWidth = n }),
        new("Resize", "Outer vertical reserve",
            "Increase to reach full height earlier as the thumb span changes.",
            "×", 0, 1.5, 0.01, m => m.FarHeight, (m, n) => m with { FarHeight = n }),
        new("Resize", "Hand size smoothing",
            "Smooth the measured finger lengths as the hand moves in depth. Zero follows every measurement directly.",
            "ms", 0, 1000, 5, m => m.SpanResponseMilliseconds, (m, n) => m with { SpanResponseMilliseconds = n }),
        new("Resize", "End stability",
            "Hold the size at either limit until the hands move clearly away from that limit.",
            "ratio", 0, 0.25, 0.005, m => m.EndBand, (m, n) => m with { EndBand = n }),
        new("Resize", "Minimum width",
            "Smallest requested visible width. The larger of the two settings and the app’s minimum applies.",
            "px", 10, 8192, 1, m => m.MinimumWidth, (m, n) => m with { MinimumWidth = n }),
        new("Resize", "Minimum height",
            "Smallest requested visible height. The larger of the two settings and the app’s minimum applies.",
            "px", 10, 8192, 1, m => m.MinimumHeight, (m, n) => m with { MinimumHeight = n }),
        new("Window", "Slow movement",
            "Display smoothing during slow movement. Zero follows the target immediately.",
            "ms", 0, 500, 1, m => m.DisplayResponseMilliseconds, (m, n) => m with { DisplayResponseMilliseconds = n }),
        new("Window", "Fast movement",
            "Display smoothing at high speed. Zero follows the target immediately.",
            "ms", 0, 500, 1, m => m.FastResponseMilliseconds, (m, n) => m with { FastResponseMilliseconds = n }),
        new("Window", "Redraw wait",
            "Maximum time to wait for a resize before sending another. The shorter hand setting wins.",
            "ms", 1, 2000, 1, m => m.ResizeWaitMilliseconds, (m, n) => m with { ResizeWaitMilliseconds = n }),
        new("Window", "Hold limit",
            "Longest continuous hold before a fresh lock is required. Either hand can end the hold.",
            "s", 1, 3600, 1, m => m.MaximumGrabSeconds, (m, n) => m with { MaximumGrabSeconds = n }),
    ];
}
