// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (per-frame landmark geometry)
namespace HandGI.Core.Vision;

/// <summary>
/// How far a hand can move left, up, right and down before the camera stops seeing what a held sign needs,
/// in frame widths (left, right) and frame heights (up, down). Camera coordinates: never preview-mirrored.
/// A window held by a sign follows the hand only while the camera sees that sign, so this is the room the
/// hand has to move the window. It is read from the hand model's joints, never from the camera picture.
/// </summary>
public readonly record struct FrameRoom(float Left, float Up, float Right, float Down)
{
    /// <summary>The same room as the user sees it in a selfie-mirrored preview: left and right swap.</summary>
    public FrameRoom Mirrored => new(Right, Up, Left, Down);

    /// <summary>The room two hands share when both hold the same grab: neither may leave the picture.</summary>
    public static FrameRoom Shared(FrameRoom a, FrameRoom b) =>
        new(MathF.Min(a.Left, b.Left), MathF.Min(a.Up, b.Up), MathF.Min(a.Right, b.Right), MathF.Min(a.Down, b.Down));

    /// <summary>
    /// A closed claw is measured only while the thumb tip, the index fingertip and the index, middle and
    /// little knuckles are inside the picture and the wrist lies within one knuckle width of it (see
    /// <see cref="ClawEvidence"/>). Null when a joint is unknown.
    /// </summary>
    internal static FrameRoom? ForClaw(ReadOnlySpan<float> landmarks, int width, int height)
    {
        if (landmarks.Length < 63 || width <= 0 || height <= 0) return null;
        float knuckles = Distance(landmarks, 5, 17);
        if (!float.IsFinite(knuckles)) return null;
        var room = new Bounds();
        if (!room.Include(landmarks, 0, knuckles, width, height)) return null;
        foreach (int index in ClawEvidence.Required)
            if (!room.Include(landmarks, index, 0, width, height)) return null;
        return room.Room;
    }

    /// <summary>
    /// A hand frame is measured while the thumb tip, the index knuckle and the index tip are inside the picture; the
    /// folded side of the hand may lie up to one knuckle width past the edge, the wrist two (see <see cref="CornerEvidence"/>).
    /// </summary>
    internal static FrameRoom? ForCorner(ReadOnlySpan<float> landmarks, int width, int height)
    {
        if (landmarks.Length < 63 || width <= 0 || height <= 0) return null;
        float knuckles = Distance(landmarks, 5, 17);
        if (!float.IsFinite(knuckles)) return null;
        var room = new Bounds();
        if (!room.Include(landmarks, 0, 2 * knuckles, width, height) || !room.Include(landmarks, 9, knuckles, width, height) ||
            !room.Include(landmarks, 17, knuckles, width, height)) return null;
        foreach (int index in CornerEvidence.Required)
            if (!room.Include(landmarks, index, 0, width, height)) return null;
        return room.Room;
    }

    /// <summary>Any other held sign is read from the whole hand: every joint must stay inside the picture.</summary>
    internal static FrameRoom? ForHand(ReadOnlySpan<float> landmarks, int width, int height)
    {
        if (landmarks.Length < 63 || width <= 0 || height <= 0) return null;
        var room = new Bounds();
        for (int index = 0; index < 21; index++)
            if (!room.Include(landmarks, index, 0, width, height)) return null;
        return room.Room;
    }

    private static float Distance(ReadOnlySpan<float> landmarks, int a, int b)
    {
        float dx = landmarks[a * 3] - landmarks[b * 3], dy = landmarks[a * 3 + 1] - landmarks[b * 3 + 1],
            dz = landmarks[a * 3 + 2] - landmarks[b * 3 + 2];
        return MathF.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    // The smallest room any included joint leaves on each side. A joint may lie up to `allowance` pixels
    // outside the picture; a joint already past that has no room left on that side.
    private struct Bounds
    {
        private float left, up, right, down;
        private bool any;

        internal bool Include(ReadOnlySpan<float> landmarks, int index, float allowance, int width, int height)
        {
            float x = landmarks[index * 3], y = landmarks[index * 3 + 1];
            if (!float.IsFinite(x) || !float.IsFinite(y)) return false;
            float l = MathF.Max(0, (x + allowance) / width), u = MathF.Max(0, (y + allowance) / height);
            float r = MathF.Max(0, (width + allowance - x) / width), d = MathF.Max(0, (height + allowance - y) / height);
            if (!any) { left = l; up = u; right = r; down = d; any = true; }
            else { left = MathF.Min(left, l); up = MathF.Min(up, u); right = MathF.Min(right, r); down = MathF.Min(down, d); }
            return true;
        }

        internal readonly FrameRoom Room => new(left, up, right, down);
    }
}
