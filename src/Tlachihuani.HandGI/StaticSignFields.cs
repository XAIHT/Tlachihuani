// Tlachihuani — Angela López Mendoza · XAIHT
using HandGI.Core.Gestures;

namespace HandGI.App;

// The settings of one sign in Statics. Its settings window and Tlamatini's requests use this one
// list, so a new setting appears in both.
internal sealed record StaticSignField(string Title, string Hint, string Unit, decimal Minimum, decimal Maximum, int Precision,
    Func<DecisionSettings, decimal> Read, Action<DecisionSettings, decimal> Write, bool ForAction = false);

internal static class StaticSignFields
{
    internal static bool IsPageKey(GestureAction action) => action is GestureAction.PageUp or GestureAction.PageDown;
    internal static bool IsVolumeStep(GestureAction action) => action is GestureAction.VolumeUp or GestureAction.VolumeDown;

    internal static IEnumerable<StaticSignField> For(GestureAction action)
    {
        yield return new("New sample weight", "Higher values react faster and smooth less.", "%", 5, 100, 1,
            d => (decimal)d.Smoothing * 100, (d, v) => d.Smoothing = (float)(v / 100));
        yield return new("Start confidence", "The score must reach this level to start.", "%", 0.1m, 100, 1,
            d => (decimal)d.EnterThreshold * 100, (d, v) => d.EnterThreshold = (float)(v / 100));
        yield return new("Release confidence", "A lower score ends the active sign.", "%", 0, 99.9m, 1,
            d => (decimal)d.ExitThreshold * 100, (d, v) => d.ExitThreshold = (float)(v / 100));
        yield return new("Confirmation", "Consecutive frames at or above the start level.", "frames", 1, 300, 0,
            d => d.EnterFrames, (d, v) => d.EnterFrames = (int)v);
        yield return new("Cooldown", "Wait after a sign ends before this one can start.", "ms", 0, 60000, 0,
            d => d.CooldownMs, (d, v) => d.CooldownMs = (int)v);

        bool pageKey = IsPageKey(action), steps = IsVolumeStep(action);
        if (steps)
        {
            yield return new("Volume step", "Volume change when the sign starts.", "pts", 0, 100, 1,
                d => (decimal)d.Step * 100, (d, v) => d.Step = (float)(v / 100), true);
            yield return new("Held step", "Volume change per repeat after the delay.", "pts", 0, 100, 1,
                d => (decimal)d.AcceleratedStep * 100, (d, v) => d.AcceleratedStep = (float)(v / 100), true);
        }
        if (pageKey || steps)
        {
            yield return new("Repeat interval", "Time between repeats while you hold the sign.", "ms", 1, 60000, 0,
                d => d.RepeatMs, (d, v) => d.RepeatMs = (int)v, true);
            yield return new(pageKey ? "First repeat delay" : "Held step delay",
                pageKey ? "Wait at least one repeat interval before repeating." : "When repeats switch to the held step.",
                "ms", 0, 60000, 0, d => d.AccelerateAfterMs, (d, v) => d.AccelerateAfterMs = (int)v, true);
        }
        if (action == GestureAction.VolumeLever)
            yield return new("Lever gain", "1× covers the volume range over one frame height.", "×", 0, 100, 2,
                d => (decimal)Math.Min(100f, d.LeverGain), (d, v) => d.LeverGain = (float)v, true);
        if (steps || action == GestureAction.VolumeLever)
            yield return new("Volume ceiling", "Highest volume this sign can set.", "%", 0, 100, 1,
                d => (decimal)d.MaxVolume * 100, (d, v) => d.MaxVolume = (float)(v / 100), true);
    }

    internal const string Invalid = "Release confidence must be lower than start confidence.";
}
