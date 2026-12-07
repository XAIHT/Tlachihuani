// Tlachihuani — Angela López Mendoza · XAIHT
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using HandGI.Core.Gestures;
using HandGI.Core.Vision;
using Microsoft.ML.OnnxRuntime;

/// <summary>Offline-only observation of real candidates, with independent same-frame recovery trials.</summary>
internal sealed class GestureCandidateProbe : IDisposable
{
    private static readonly JsonSerializerOptions Json = new() { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };
    private readonly HandTracker _production, _detector;
    private readonly Func<OrtValue, RotatedRect, HandObservation, bool> _crop;
    private readonly StreamWriter _log;
    private readonly HandObservation[] _prior = [new(), new()];
    private readonly long[] _last = [-10, -10];
    private readonly HandObservation _primary = new(), _left = new(), _right = new(), _trial = new();
    private string _source = "production";
    private long _frame;
    private decimal _pts;

    internal GestureCandidateProbe(HandTracker production, HandTracker detector, string output)
    {
        _production = production;
        _detector = detector;
        _log = File.CreateText(Path.Combine(output, "tracking-candidates.jsonl"));
        var method = typeof(HandTracker).GetMethod("RunHandCrop", BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new MissingMethodException(nameof(HandTracker), "RunHandCrop");
        _crop = method.CreateDelegate<Func<OrtValue, RotatedRect, HandObservation, bool>>(detector);
        _production.CandidateProbe = Record;
        _detector.CandidateProbe = Record;
    }

    internal void Before(long frame, decimal seconds)
    {
        _frame = frame;
        _pts = seconds;
        _source = "production";
    }

    internal void After(OrtValue pixels, HandObservation left, HandObservation right)
    {
        ObserveLane(0, left);
        ObserveLane(1, right);
        // A completely independent palm-detection run on the same pixels reveals whether
        // the actual detector could have recovered a lost lane. Its tracks never leave here.
        if (left.HasHand && right.HasHand || !_production.HasUnassignedHand
            && _frame - _last[0] > 3 && _frame - _last[1] > 3) return;
        _source = "fresh-full-frame";
        _detector.ResetTracking();
        _detector.Process(pixels, _primary, _left, _right);
        Record("output-left", _left.TrackId, _left.Roi, _left, _left.PalmScore);
        Record("output-right", _right.TrackId, _right.Roi, _right, _right.PalmScore);

        void ObserveLane(int side, HandObservation hand)
        {
            _source = "production";
            Record(side == 0 ? "output-left" : "output-right", hand.TrackId, hand.Roi, hand, hand.PalmScore);
            if (hand.HasHand)
            {
                hand.CopyTo(_prior[side]);
                _last[side] = _frame;
                return;
            }
            if (_frame - _last[side] > 3) return;
            var prior = _prior[side];
            var predicted = HandGeometry.FromLandmarks(prior.Landmarks);
            _source = side == 0 ? "left-prior-crop-trial" : "right-prior-crop-trial";
            foreach (float scale in new float[] { 1f, .85f, 1.15f, .7f, 1.3f })
            {
                var roi = predicted with { Width = predicted.Width * scale, Height = predicted.Height * scale };
                bool valid = _crop(pixels, roi, _trial);
                bool compatible = valid && TwoHandIdentityTracker.AnatomicalSide(_trial.Handedness) == side
                    && TwoHandIdentityTracker.SamePhysicalHand(prior, _trial);
                Record(compatible ? "same-lane-current-evidence" : "incompatible-trial", prior.TrackId, roi, _trial, 0);
            }
        }
    }

    private void Record(string decision, long trackId, RotatedRect crop, HandObservation? hand, float palmScore)
    {
        int winner = hand is null ? 0 : Array.IndexOf(hand.Ready, hand.Ready.Max());
        _log.WriteLine(JsonSerializer.Serialize(new
        {
            Frame = _frame, SourceSeconds = _pts, Source = _source, Decision = decision, TrackId = trackId,
            Crop = crop, PalmKeypoints = hand is { HasHand: true }
                ? new[] { 0, 5, 9, 13, 17 }.Select(i => new[] { hand.Landmarks[3 * i], hand.Landmarks[3 * i + 1] }).ToArray() : null,
            PalmScore = palmScore, HasHand = hand?.HasHand, Presence = hand?.Presence, Handedness = hand?.Handedness,
            Top = hand is { HasHand: true } && winner >= 0 ? MediaPipeGestureModel.Labels[winner] : null,
            Best = hand is { HasHand: true } && winner >= 0 ? (float?)hand.Ready[winner] : null
        }, Json));
    }

    public void Dispose()
    {
        _production.CandidateProbe = null;
        _detector.CandidateProbe = null;
        _detector.Dispose();
        _log.Dispose();
    }
}
