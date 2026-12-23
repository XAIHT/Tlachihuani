// HandGI engine (Angela López Mendoza · XAIHT), part of Tlachihuani. tlachihuani:trace-off (runs on every camera frame and in tight GPU and training loops; its own messages reach Tlachihuani.log through the HandGI log bridge)
using HandGI.Core.Audio;
using HandGI.Core.Input;
using HandGI.Core.Vision;

namespace HandGI.Core.Gestures;

public enum GestureEventKind { Started, Ended, Action }

/// <summary>Something the decision layer did, for the tester log, the OSD and the service host.</summary>
public sealed record GestureEvent(
    GestureEventKind Kind,
    int ClassIndex,
    string ClassName,
    GestureAction Action,
    string Description,
    float Volume,
    bool DryRun,
    double FrameToDecisionMs,
    DateTime When);

/// <summary>The decision state after one frame (copied for the UI).</summary>
public sealed record DecisionSnapshot(int ActiveClass, int CandidateClass, float[] Smoothed);

/// <summary>
/// Turns noisy per-frame probabilities into deliberate actions: exponential smoothing, an enter
/// threshold held for N frames, a lower exit threshold (hysteresis), repeat with acceleration,
/// cool-down after every gesture, and a dry-run mode when HandGI is not armed.
/// Pure CPU bookkeeping on one number per gesture per frame.
/// </summary>
public sealed class GestureDecider
{
    private readonly GestureProfile _profile;
    private readonly IVolumeSink _volume;
    private readonly IKeySink? _keys;
    private readonly Func<bool> _armed;
    private readonly float[] _smoothed = new float[HandGraphs.MaxGestures];
    private int _active = -1;
    private int _candidate = -1;
    private int _candidateFrames;
    private double _lastEndedMs = double.NegativeInfinity;
    private double _enteredAtMs;
    private double _nextRepeatMs;
    private float _leverStartVolume;
    private float _leverStartY;
    private float _leverLastSet = -1f;

    /// <param name="keys">Where Page Up and Page Down go; without one those actions are only reported.</param>
    public GestureDecider(GestureProfile profile, IVolumeSink volume, Func<bool> armed, IKeySink? keys = null)
    {
        _profile = profile;
        _volume = volume;
        _armed = armed;
        _keys = keys;
    }

    public int ActiveClass => _active;

    private DecisionSettings Rules(int index) => _profile.Classes[index].Decision ?? _profile.Decision;

    /// <param name="hasHand">Whether a hand is tracked in this frame.</param>
    /// <param name="probs">One probability per gesture of the profile (see <see cref="GestureFusion"/>).</param>
    /// <param name="wristY">Wrist y normalised to 0 (top) .. 1 (bottom).</param>
    /// <param name="nowMs">Monotonic time in ms.</param>
    /// <param name="frameToNowMs">Latency from the camera timestamp to now (reported with actions).</param>
    /// <param name="shape">Current geometry. A turn must immediately end the previous pose, even at very low smoothing or zero exit threshold.</param>
    public DecisionSnapshot Update(bool hasHand, ReadOnlySpan<float> probs, float wristY, double nowMs, double frameToNowMs, List<GestureEvent> events,
        HandShapeSignals shape = default)
    {
        int k = _profile.Classes.Count;
        var d = _profile.Decision;

        bool valid = d is not null && d.IsValid() && k > 0 && k <= _smoothed.Length && probs.Length >= k &&
            float.IsFinite(wristY) && double.IsFinite(nowMs) && double.IsFinite(frameToNowMs);
        if (valid)
        {
            for (int i = 0; i < k; i++)
                if (!float.IsFinite(probs[i]) || probs[i] < 0 || probs[i] > 1)
                {
                    valid = false;
                    break;
                }
        }

        // Missing/truncated inference and NaN are loss of tracking, never evidence to keep holding
        // a previous action. Clear the entry dwell as well so recovery needs fresh valid frames.
        if (!hasHand || !valid || !_profile.IsUsable)
        {
            if (_active >= 0) End(double.IsFinite(nowMs) ? nowMs : 0, double.IsFinite(frameToNowMs) ? frameToNowMs : 0, events);
            Array.Clear(_smoothed);
            _candidate = -1;
            _candidateFrames = 0;
            if (!double.IsFinite(nowMs)) _lastEndedMs = double.NegativeInfinity;
            return Snapshot();
        }

        int best = -1;
        bool keepActive = false;
        for (int i = 0; i < k; i++)
        {
            var gesture = _profile.Classes[i];
            if (!shape.Eligible(gesture) || (gesture.Decision is { } local && !local.IsValid()))
            {
                _smoothed[i] = 0;
                continue;
            }
            var rules = Rules(i);
            float alpha = Math.Clamp(rules.Smoothing, 0.05f, 1f);
            float score = _smoothed[i] = alpha * probs[i] + (1 - alpha) * _smoothed[i];
            if (i == _active) keepActive = score >= rules.ExitThreshold;
            // Only eligible signs compete. One sign's higher threshold or longer
            // pause must not prevent another sign from entering on its own terms.
            if (score < rules.EnterThreshold || (_active < 0 && nowMs - _lastEndedMs < rules.CooldownMs)) continue;
            if (best < 0 || score > _smoothed[best]) best = i;
        }

        if (_active < 0)
        {
            if (best >= 0)
            {
                if (_candidate == best) _candidateFrames++;
                else
                {
                    _candidate = best;
                    _candidateFrames = 1;
                }
                if (_candidateFrames >= Rules(best).EnterFrames) Start(best, wristY, nowMs, frameToNowMs, events);
            }
            else
            {
                _candidate = -1;
                _candidateFrames = 0;
            }
        }
        else
        {
            bool overtaken = best >= 0 && best != _active && _smoothed[best] > _smoothed[_active] + 0.1f;
            if (!keepActive || overtaken) End(nowMs, frameToNowMs, events);
            else Hold(wristY, nowMs, frameToNowMs, events);
        }

        return Snapshot();
    }

    private DecisionSnapshot Snapshot() => new(_active, _candidate, (float[])_smoothed.Clone());

    private void Start(int cls, float wristY, double nowMs, double latencyMs, List<GestureEvent> events)
    {
        _active = cls;
        _candidate = -1;
        _candidateFrames = 0;
        _enteredAtMs = nowMs;
        var d = Rules(cls);
        _nextRepeatMs = nowMs + d.RepeatMs;
        var c = _profile.Classes[cls];
        events.Add(new GestureEvent(GestureEventKind.Started, cls, c.Name, c.Action, $"{c.Name} started", _volume.Level, !_armed(), latencyMs, DateTime.Now));

        switch (c.Action)
        {
            case GestureAction.VolumeUp:
                Step(cls, +d.Step, latencyMs, events);
                break;
            case GestureAction.VolumeDown:
                Step(cls, -d.Step, latencyMs, events);
                break;
            case GestureAction.MuteToggle:
            {
                bool dry = !_armed();
                bool willMute = !_volume.Muted;
                if (!dry) _volume.ToggleMute();
                events.Add(new GestureEvent(GestureEventKind.Action, cls, c.Name, c.Action, willMute ? "Mute" : "Unmute", _volume.Level, dry, latencyMs, DateTime.Now));
                break;
            }
            case GestureAction.VolumeLever:
                _leverStartVolume = _volume.Level;
                _leverStartY = wristY;
                _leverLastSet = _leverStartVolume;
                break;
            case GestureAction.AltTab:
            case GestureAction.CtrlTab:
                PressKey(cls, latencyMs, events);
                break;
            case GestureAction.PageUp:
            case GestureAction.PageDown:
                // Like a held key: one page now, then a pause before it repeats.
                PressKey(cls, latencyMs, events);
                _nextRepeatMs = nowMs + Math.Max(d.AccelerateAfterMs, d.RepeatMs);
                break;
        }
    }

    private void Hold(float wristY, double nowMs, double latencyMs, List<GestureEvent> events)
    {
        var c = _profile.Classes[_active];
        var d = Rules(_active);
        switch (c.Action)
        {
            case GestureAction.VolumeUp:
            case GestureAction.VolumeDown:
                if (nowMs >= _nextRepeatMs)
                {
                    float step = nowMs - _enteredAtMs >= d.AccelerateAfterMs ? d.AcceleratedStep : d.Step;
                    Step(_active, c.Action == GestureAction.VolumeUp ? step : -step, latencyMs, events);
                    _nextRepeatMs += d.RepeatMs;
                    if (_nextRepeatMs < nowMs) _nextRepeatMs = nowMs + d.RepeatMs;
                }
                break;
            case GestureAction.VolumeLever:
            {
                float target = Math.Clamp(_leverStartVolume + d.LeverGain * (_leverStartY - wristY), 0f, d.MaxVolume);
                if (MathF.Abs(target - _leverLastSet) >= 0.01f)
                {
                    bool dry = !_armed();
                    if (!dry) _volume.SetLevel(target);
                    _leverLastSet = target;
                    events.Add(new GestureEvent(GestureEventKind.Action, _active, c.Name, c.Action, $"Lever → {target:P0}", target, dry, latencyMs, DateTime.Now));
                }
                break;
            }
            case GestureAction.PageUp:
            case GestureAction.PageDown:
                if (nowMs >= _nextRepeatMs)
                {
                    PressKey(_active, latencyMs, events);
                    _nextRepeatMs += d.RepeatMs;
                    if (_nextRepeatMs < nowMs) _nextRepeatMs = nowMs + d.RepeatMs;
                }
                break;
        }
    }

    private void PressKey(int cls, double latencyMs, List<GestureEvent> events)
    {
        var c = _profile.Classes[cls];
        bool dry = !_armed();
        string key = c.Action switch
        {
            GestureAction.PageUp => "Page Up",
            GestureAction.PageDown => "Page Down",
            _ => GestureProfile.ActionText(c.Action)
        };
        string? problem = dry ? null : _keys is null ? "no keyboard is attached" : _keys.Press(c.Action);
        string description = problem is null ? $"Pressed {key}" : $"{key} not pressed: {problem}";
        events.Add(new GestureEvent(GestureEventKind.Action, cls, c.Name, c.Action, description, _volume.Level, dry, latencyMs, DateTime.Now));
    }

    private void Step(int cls, float delta, double latencyMs, List<GestureEvent> events)
    {
        var c = _profile.Classes[cls];
        float current = _volume.Level;
        float ceiling = Rules(cls).MaxVolume;
        float target = Math.Clamp(current + delta, 0f, ceiling);
        if (delta > 0 && current > ceiling) target = current; // never lower a manual level
        bool dry = !_armed();
        if (!dry) _volume.SetLevel(target);
        events.Add(new GestureEvent(GestureEventKind.Action, cls, c.Name, c.Action, $"{(delta > 0 ? "+" : "−")}{MathF.Abs(delta):P0} → {target:P0}", target, dry, latencyMs, DateTime.Now));
    }

    private void End(double nowMs, double latencyMs, List<GestureEvent> events)
    {
        if (_active < 0) return;
        var c = _profile.Classes[_active];
        events.Add(new GestureEvent(GestureEventKind.Ended, _active, c.Name, c.Action, $"{c.Name} ended", _volume.Level, !_armed(), latencyMs, DateTime.Now));
        _active = -1;
        _lastEndedMs = nowMs;
    }
}
