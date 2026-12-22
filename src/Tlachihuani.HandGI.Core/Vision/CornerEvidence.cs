// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (per-frame landmark geometry)
using System.Numerics;

namespace HandGI.Core.Vision;

/// <summary>The corner of a window that a hand frame holds, as the user sees the screen (and the mirrored preview).</summary>
public enum WindowCorner { None, UpperLeft, LowerLeft, UpperRight, LowerRight }

/// <summary>
/// The hand frame, read from the finger joints and the hand's side: index finger straight, thumb apart from it,
/// the other three fingers folded, like half of the frame a photographer makes with both hands. The left hand
/// points right and the right hand points left, as the user sees them, so each hand's frame opens toward the
/// other one. The face of the hand the camera sees decides the corner: with the palm the thumb hangs down and the
/// hand frames an upper corner; with the back it stands up and the hand frames a lower one.
/// <code>
///     left hand, palm   upper left       right hand, palm   upper right
///     left hand, back   lower left       right hand, back   lower right
/// </code>
/// Measured on Angela's 26 photographs and three videos of 16 December (3,500 hand readings, hands over 8–20 % of
/// the picture's width): index tip 1.28–1.41 times as far from the wrist as its middle joint, within 10° of level
/// nearly always; folded fingertips at 0.6–1.05; thumb tip 0.95–1.6 hand lengths from the index tip and at least
/// 0.24 outside the index knuckle. Her palm with the index pointing up reads 48–90° from level: not a hand frame.
/// The sign classifier has no such sign. It calls the back of a framing hand "Thumb up" (43 % of the readings) and
/// the palm of a right one "Thumb down" (38 %), so a straight index finger also rules those signs out (<see
/// cref="Reading.Framing"/>).
/// Like the claws, a frame starts beyond the stricter thresholds and is kept until the looser ones are crossed.
/// </summary>
internal static class CornerEvidence
{
    /// <summary>The index finger is straight when its tip is this many times farther from the wrist than its middle joint.</summary>
    internal const float IndexEnter = 1.18f, IndexKeep = 1.05f;
    /// <summary>Index knuckle to tip as the camera sees it, over the hand's length: a finger pointing at the camera has no direction.</summary>
    internal const float IndexLength = .45f;
    /// <summary>A finger is folded when its tip is at most this many times as far from the wrist as its middle joint.</summary>
    internal const float FoldedRatio = 1.05f;
    /// <summary>A held frame is letting go when two of the other fingers reach this far.</summary>
    internal const float RaisedRatio = 1.2f;
    /// <summary>A frame needs at least this many of the middle, ring and little fingers folded.</summary>
    internal const int FoldedFingersNeeded = 2;
    /// <summary>Thumb tip to index tip, over the hand's length.</summary>
    internal const float GapEnter = .85f, GapKeep = .6f;
    /// <summary>How far the thumb tip lies outside the index knuckle, away from the other fingers, over the hand's length.</summary>
    internal const float ThumbEnter = .2f, ThumbKeep = .05f;
    /// <summary>Minimum visible distance from thumb tip to the index axis, in hand lengths, for a tilted palm.</summary>
    private const float ProjectedThumbKeep = .25f;
    /// <summary>How far the index finger may tilt from level, in degrees.</summary>
    internal const float TiltEnter = 35, TiltKeep = 55;

    private const int ThumbTip = 4, IndexKnuckle = 5, IndexMiddle = 6, IndexTip = 8, MiddleKnuckle = 9, LittleKnuckle = 17;

    /// <summary>The frame itself: these joints must be inside the picture (<see cref="FrameRoom.ForCorner"/>).</summary>
    internal static readonly int[] Required = [ThumbTip, IndexKnuckle, IndexTip];

    /// <summary>One hand's reading.</summary>
    /// <param name="Shown">The corner this hand clearly frames; None otherwise.</param>
    /// <param name="Held">The corner it still frames on the weaker evidence that keeps a held one; never starts one.</param>
    /// <param name="Framing">Index straight, thumb apart, the others folded, whatever the direction: never a fist nor a thumb sign.</param>
    /// <param name="Unsure">The joints are clipped or the index still points inward but the thumb is ambiguous. Freeze until the tracking deadline.</param>
    internal readonly record struct Reading(WindowCorner Shown, WindowCorner Held, bool Framing, bool Unsure);

    /// <param name="side">0 = the subject's left hand, 1 = the right; with any other value no corner is decided.</param>
    internal static Reading Measure(HandObservation observation, int width, int height, int side)
    {
        var unsure = new Reading(WindowCorner.None, WindowCorner.None, false, true);
        var landmarks = observation.Landmarks;
        if (landmarks is null || landmarks.Length < 63 || width <= 0 || height <= 0) return unsure;
        Span<Vector3> points = stackalloc Vector3[21];
        for (int i = 0; i < points.Length; i++)
        {
            int offset = i * 3;
            var point = new Vector3(landmarks[offset], landmarks[offset + 1], landmarks[offset + 2]);
            if (!float.IsFinite(point.X) || !float.IsFinite(point.Y) || !float.IsFinite(point.Z)) return unsure;
            points[i] = point;
        }
        foreach (int index in Required)
            if (!Near(points[index], width, height, 0)) return unsure;
        float knuckles = Vector3.Distance(points[IndexKnuckle], points[LittleKnuckle]);
        float length = MathF.Max(Vector3.Distance(points[0], points[MiddleKnuckle]), 1.5f * knuckles);
        if (!float.IsFinite(length) || knuckles < 4 || length < 8) return unsure;
        // The folded part of the hand may lie past the edge (a hand low in the picture): the hand model continues it.
        if (!Near(points[MiddleKnuckle], width, height, knuckles) || !Near(points[LittleKnuckle], width, height, knuckles) ||
            !Near(points[0], width, height, 2 * knuckles)) return unsure;

        var wrist = points[0];
        float joint = Vector3.Distance(wrist, points[IndexMiddle]);
        float straight = joint > 0 ? Vector3.Distance(wrist, points[IndexTip]) / joint : 0;
        float pointX = points[IndexTip].X - points[IndexKnuckle].X, pointY = points[IndexTip].Y - points[IndexKnuckle].Y;
        float projectedIndex = MathF.Sqrt(pointX * pointX + pointY * pointY);
        float seen = projectedIndex / length;
        float gap = Vector3.Distance(points[ThumbTip], points[IndexTip]) / length;
        float outside = Vector3.Dot(points[ThumbTip] - points[IndexKnuckle], points[IndexKnuckle] - points[LittleKnuckle]) / (knuckles * length);
        int folded = 0, raised = 0;
        for (int tip = 12; tip <= 20; tip += 4)
        {
            float middle = Vector3.Distance(wrist, points[tip - 2]);
            if (!(middle > 0)) continue;
            float reach = Vector3.Distance(wrist, points[tip]) / middle;
            if (reach <= FoldedRatio && Near(points[tip], width, height, knuckles)) folded++;
            // Only a finger seen from its knuckle to its tip proves that the hand is opening.
            else if (reach >= RaisedRatio && Near(points[tip], width, height, 0) && Near(points[tip - 3], width, height, 0)) raised++;
        }
        if (!float.IsFinite(straight + seen + gap + outside)) return unsure;
        // A hand that slides out of the picture loses its wrist first, and the hand model then guesses its folded
        // fingers stretched (1.2–1.35 in Angela's third video). They prove nothing until the wrist is back.
        if (raised >= FoldedFingersNeeded && !Near(points[0], width, height, -knuckles / 2)) return unsure;
        bool pointing = straight >= IndexKeep && seen >= IndexLength && gap >= GapKeep;
        bool framing = pointing && folded >= FoldedFingersNeeded;
        if (side is not (0 or 1)) return new(WindowCorner.None, WindowCorner.None, framing, false);

        // Camera coordinates: the user's left hand points to the picture's left, the right hand to its right.
        float tilt = MathF.Abs(MathF.Atan2(pointY, side == 1 ? pointX : -pointX)) * (180 / MathF.PI);
        bool palm = Palm(points, side);
        bool clearIndex = pointing && straight >= IndexEnter && gap >= GapEnter && tilt <= TiltEnter &&
            BackOfHandEvidence.Facing(observation, side) != 0;
        bool shown = framing && clearIndex && outside >= ThumbEnter;
        bool thumbOut = outside >= ThumbKeep;
        if (!thumbOut && clearIndex && raised == 0)
        {
            // When reaching outward the thumb can rotate toward the wrist. Its projection onto the
            // 3D knuckle line then changes sign even though the thumb and index still form a clear L.
            // The signed perpendicular distance in the picture preserves that evidence for a hold.
            // It must point down for a palm and up for a back, with no other raised finger.
            var thumb = points[ThumbTip] - points[IndexKnuckle];
            float cross = pointX * thumb.Y - pointY * thumb.X;
            float spread = palm == (side == 0) ? -cross : cross;
            thumbOut = spread >= ProjectedThumbKeep * length * projectedIndex;
        }
        var held = pointing && raised < FoldedFingersNeeded && thumbOut && tilt <= TiltKeep
            ? Corner(side, palm) : WindowCorner.None;
        // In low light the thumb can disappear against the palm for several
        // frames while the index still points straight into the rectangle.
        // Freeze the grip without accepting a new sign or moving the window.
        // A folded index, an opening hand or a clear turn still releases.
        bool uncertain = held == WindowCorner.None && pointing && straight >= IndexEnter &&
            tilt <= TiltEnter && raised < FoldedFingersNeeded;
        return new(shown ? held : WindowCorner.None, held, framing, uncertain);
    }

    /// <summary>The corner that this hand's frame holds with its palm, or its back, to the camera.</summary>
    internal static WindowCorner Corner(int side, bool palm) => (side, palm) switch
    {
        (0, true) => WindowCorner.UpperLeft,
        (0, false) => WindowCorner.LowerLeft,
        (1, true) => WindowCorner.UpperRight,
        _ => WindowCorner.LowerRight,
    };

    // Which face the camera sees, as BackOfHandEvidence decides it but without its margin: a held frame turned
    // almost edge-on keeps its corner until it really shows its other face.
    private static bool Palm(ReadOnlySpan<Vector3> points, int side)
    {
        var index = points[IndexKnuckle] - points[0];
        var little = points[LittleKnuckle] - points[0];
        float turn = index.X * little.Y - index.Y * little.X;
        return side == 1 ? turn < 0 : turn > 0;
    }

    private static bool Near(Vector3 point, int width, int height, float margin) =>
        point.X >= -margin && point.X < width + margin && point.Y >= -margin && point.Y < height + margin;
}
