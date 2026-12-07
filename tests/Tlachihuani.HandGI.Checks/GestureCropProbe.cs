// Tlachihuani — Angela López Mendoza · XAIHT
using System.Reflection;
using System.Text.Json;
using HandGI.Core.Gestures;
using HandGI.Core.Vision;
using Microsoft.ML.OnnxRuntime;

/// <summary>Rechecks the resident tracker's three crop sizes on identical decoded pixels.
/// Each observation owns its arrays. The probe never feeds its results back into tracking.</summary>
internal sealed class GestureCropProbe : IDisposable
{
    private static readonly float[] Scales = [1f, .85f, 1.15f];
    private readonly Func<OrtValue, RotatedRect, HandObservation, bool> _runCrop;
    private readonly StreamWriter _output;

    internal GestureCropProbe(HandTracker tracker, string output)
    {
        var method = typeof(HandTracker).GetMethod("RunHandCrop", BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new MissingMethodException(typeof(HandTracker).FullName, "RunHandCrop");
        _runCrop = method.CreateDelegate<Func<OrtValue, RotatedRect, HandObservation, bool>>(tracker);
        _output = File.CreateText(Path.Combine(output, "crop-scores.jsonl"));
    }

    internal void Write(long frameIndex, decimal seconds, OrtValue pixels, HandObservation left, HandObservation right)
    {
        WriteLane("Left", left);
        WriteLane("Right", right);

        void WriteLane(string lane, HandObservation tracked)
        {
            if (!tracked.HasHand) return;
            var original = new HandObservation();
            foreach (float scale in Scales)
            {
                var roi = tracked.Roi with { Width = tracked.Roi.Width * scale, Height = tracked.Roi.Height * scale };
                var sample = scale == 1f ? original : new HandObservation();
                bool valid = _runCrop(pixels, roi, sample);
                int side = TwoHandIdentityTracker.AnatomicalSide(sample.Handedness);
                int originalSide = TwoHandIdentityTracker.AnatomicalSide(original.Handedness);
                bool sameHand = valid && original.HasHand && TwoHandIdentityTracker.SamePhysicalHand(original, sample);
                bool compatibleSide = side >= 0 && (originalSide < 0 || originalSide == side);
                int winner = Array.IndexOf(sample.Ready, sample.Ready.Max());
                _output.WriteLine(JsonSerializer.Serialize(new {
                    Frame = frameIndex, SourceSeconds = seconds, Lane = lane, tracked.TrackId, Scale = scale,
                    Valid = valid, SamePhysicalHand = sameHand, CompatibleSide = compatibleSide,
                    sample.Presence, sample.Handedness, Top = valid ? MediaPipeGestureModel.Labels[winner] : null,
                    Scores = sample.Ready, None = sample.Ready[0], Open = sample.Ready[4], Fist = sample.Ready[3],
                    OriginalTopAfterProductionRefinement = MediaPipeGestureModel.Labels[Array.IndexOf(tracked.Ready, tracked.Ready.Max())]
                }));
            }
        }
    }

    public void Dispose() => _output.Dispose();
}
