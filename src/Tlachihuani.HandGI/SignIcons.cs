// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (drawn on every repaint of the sign lists and the gesture diagram)
using System.Drawing.Drawing2D;
using Tlachihuani.Tray;

namespace HandGI.App;

/// <summary>
/// The sign catalog's pictures: a small vector hand for every sign and hand condition, so nobody has to
/// guess what "Claw open" or "Claw closed" means. A right hand is drawn as HandGI's camera preview shows
/// it (palm toward the camera, mirrored like a selfie: thumb on the left); the left hand is its mirror.
/// Warm two-tone hands with a dark outline read on dark and highlighted rows alike, and the hand's lane
/// colour marks what matters (the claw's open gap, the grip's contact, the camera's view). Every picture
/// is vector, drawn at the exact size the list asks for, so it stays sharp at any display scaling.
/// </summary>
internal static class SignIcons
{
    // Artwork for a user's own sign. Its name may also be the name of a built-in sign.
    internal const string Taught = "Taught sign";
    private static readonly PointF[] Star =
        [P(50, 9), P(62, 36), P(92, 39), P(70, 59), P(76, 89), P(50, 74), P(24, 89), P(30, 59), P(8, 39), P(38, 36)];

    private static readonly Color SkinLight = Color.FromArgb(255, 229, 208), SkinDeep = Color.FromArgb(240, 178, 138),
        SkinEdge = Color.FromArgb(122, 78, 54), GhostFill = Color.FromArgb(150, 156, 166, 178), GhostEdge = Color.FromArgb(190, 71, 85, 105);

    private sealed record Limb(PointF[] Points, float Width, bool Smooth = true);
    private sealed record Hand(PointF[] Palm, Limb[] Limbs);

    private static PointF P(double x, double y) => new((float)x, (float)y);

    // Design space: 100 × 100, y down; a right hand as the mirrored preview shows it. Limbs are listed back to front.
    private static readonly PointF[] UprightPalm =
        [P(38, 96), P(32.5, 80), P(33, 64), P(37, 55), P(45, 50), P(53, 48.5), P(61.5, 50), P(68.5, 54), P(71.5, 61), P(70.5, 78), P(64, 96)];

    private static readonly Hand OpenHand = new(UprightPalm,
    [
        new([P(67.5, 58), P(72, 46), P(74, 39), P(75.5, 32)], 8.6f),
        new([P(60, 53), P(62.5, 37), P(63.5, 28), P(64.5, 20)], 10),
        new([P(51, 51), P(51, 33), P(51, 23), P(51, 13)], 10.6f),
        new([P(41, 54), P(38, 38), P(36.5, 29), P(35.5, 20)], 10),
        new([P(38, 77), P(28, 67), P(22, 59), P(17, 52)], 11),
    ]);

    // Before rotation: four straight, adjoining fingers with a clearly separate thumb.
    private static readonly Hand TiltedHand = new(UprightPalm,
    [
        new([P(67.5, 58), P(67.5, 30)], 8.6f),
        new([P(58.5, 53), P(58.5, 19)], 9.6f),
        new([P(49, 51), P(49, 14)], 10),
        new([P(39.5, 54), P(39.5, 19)], 9.6f),
        new([P(39, 76), P(25, 66), P(11, 58)], 11),
    ]);

    // An edge-on hand. The far fingertips overlap and the near little finger ends lower.
    private static readonly Hand SideHand = new(
        [P(41, 95), P(38, 81), P(36, 66), P(41, 55), P(46, 49), P(54, 46), P(61, 49), P(65, 59), P(65, 76), P(61, 95)],
    [
        new([P(45, 58), P(45, 34), P(46, 18)], 11.5f),
        new([P(51, 54), P(51, 29), P(52, 12)], 11),
        new([P(57, 53), P(57, 29), P(57, 17)], 10.5f),
        new([P(61, 61), P(61, 43), P(60, 29)], 9.5f),
        new([P(43, 77), P(33, 66), P(28, 53)], 12),
    ]);

    // A flat right hand seen slightly from above. The fingers point inward and the thumb
    // is on the near edge when the palm faces up. Turning it over reveals the nails.
    private static readonly Hand PalmUpHand = new(
        [P(94, 48), P(80, 47), P(65, 42), P(54, 42), P(48, 45), P(43, 59), P(46, 72),
         P(54, 77), P(69, 79), P(80, 76), P(94, 75)],
    [
        new([P(55, 45), P(26, 45)], 8.6f),
        new([P(50, 54), P(15, 54)], 9.6f),
        new([P(48, 63), P(10, 63)], 10),
        new([P(51, 72), P(16, 72)], 9.6f),
        new([P(76, 73), P(63, 82), P(44, 88)], 11),
    ]);
    private static readonly Hand PalmDownHand = Flip(PalmUpHand);

    private static readonly Hand PeaceHand = new(UprightPalm,
    [
        new([P(67.5, 58), P(68, 64.5)], 8.6f, false),
        new([P(60, 53), P(61.5, 61.5)], 10, false),
        new([P(41, 54), P(36, 39), P(33, 30), P(30.5, 21)], 10),
        new([P(51, 51), P(54, 34), P(55.5, 24), P(57.5, 14)], 10.6f),
        new([P(38, 77), P(48, 67.5), P(57.5, 63.5)], 11),
    ]);

    // The open claw is the closed claw with its ring broken open: the same three fingers up, the index still
    // curled toward the thumb, the two tips apart. Drawn as a pair, the two pictures read as one movement.
    private static readonly Hand ClawOpenHand = new(
        [P(38, 96), P(33.5, 80), P(35, 64), P(38.5, 55.5), P(45, 50), P(53, 48.5), P(61.5, 50), P(68.5, 54), P(71.5, 61), P(70.5, 78), P(64, 96)],
    [
        new([P(67.5, 58), P(72, 46), P(74, 39), P(75.5, 32)], 8.6f),
        new([P(60, 53), P(62.5, 37), P(63.5, 28), P(64.5, 20)], 10),
        new([P(51, 51), P(51, 33), P(51, 23), P(51, 13)], 10.6f),
        new([P(41.5, 54), P(33, 38.5), P(22.5, 32.5), P(14.5, 37)], 10),
        new([P(38, 77), P(25.5, 73.5), P(16.5, 68), P(11.5, 60.5)], 11),
    ]);

    private static readonly Hand ClawClosedHand = new(
        [P(38, 96), P(33.5, 80), P(35, 64), P(38.5, 55.5), P(45, 50), P(53, 48.5), P(61.5, 50), P(68.5, 54), P(71.5, 61), P(70.5, 78), P(64, 96)],
    [
        new([P(67.5, 58), P(72, 46), P(74, 39), P(75.5, 32)], 8.6f),
        new([P(60, 53), P(62.5, 37), P(63.5, 28), P(64.5, 20)], 10),
        new([P(51, 51), P(51, 33), P(51, 23), P(51, 13)], 10.6f),
        new([P(41.5, 54), P(30, 41.5), P(19, 44), P(15, 55)], 10),
        new([P(38, 77), P(24, 72.5), P(15.5, 64.5), P(15, 57)], 11),
    ]);

    private static readonly Hand FistHand = new(
        [P(37, 92), P(31.5, 77), P(31.5, 52), P(36.5, 42.5), P(52, 39.5), P(67.5, 42.5), P(72.5, 52), P(72.5, 77), P(66, 92)],
    [
        new([P(66.5, 46.5), P(66.5, 61)], 9, false),
        new([P(58.5, 43), P(58.5, 61)], 10.2f, false),
        new([P(49.5, 41.5), P(49.5, 61.5)], 10.6f, false),
        new([P(40.5, 43.5), P(40.5, 62)], 10.2f, false),
        new([P(32.5, 74), P(45, 68.5), P(58, 66.5)], 11.5f),
    ]);

    private static readonly Hand ThumbUpHand = new(
        [P(41, 90), P(36.5, 75), P(38, 54), P(45, 47), P(66, 46.5), P(74.5, 52.5), P(76.5, 74), P(70.5, 90)],
    [
        new([P(46, 81), P(73, 81)], 8.8f, false),
        new([P(45, 72), P(74, 72)], 9.4f, false),
        new([P(45, 63), P(74, 63)], 9.6f, false),
        new([P(45, 54), P(73, 54)], 9.6f, false),
        new([P(45.5, 57), P(44.5, 39), P(43.5, 23)], 12.4f),
    ]);

    private static readonly Hand ThumbDownHand = Flip(ThumbUpHand);

    // A right hand frame, palm to the camera: the wrist at the right, the index finger to the left over the window's
    // top edge, the thumb down its side, the other fingers folded onto the palm.
    private static readonly Hand FramePalmHand = new(
        [P(97, 29), P(97, 58), P(84, 63), P(66, 60), P(50, 55), P(43, 46), P(42, 24), P(48, 12), P(64, 8), P(82, 17)],
    [
        new([P(54, 47), P(30, 47.5), P(8, 47)], 11),
        new([P(62, 14), P(47, 13)], 8.6f, false),
        new([P(63, 23.5), P(41, 22.5)], 9.6f, false),
        new([P(62, 34), P(38, 33.5)], 10.2f, false),
        new([P(85, 53), P(76, 68), P(66, 84)], 12),
    ]);

    // The same hand turned round: thumb up, the folded fingers behind the hand, only their knuckles in front.
    private static readonly Hand FrameBackHand = new(FramePalmHand.Palm.Select(p => P(p.X, 100 - p.Y)).ToArray(),
    [
        new([P(50, 87), P(45, 87)], 8.6f, false),
        new([P(47, 77), P(40, 77.5)], 9.6f, false),
        new([P(46, 66), P(38, 66.5)], 10.2f, false),
        new([P(54, 53), P(30, 52.5), P(8, 53)], 11),
        new([P(85, 47), P(76, 32), P(66, 16)], 12),
    ]);

    private static Hand Flip(Hand hand) => new(hand.Palm.Select(p => P(p.X, 100 - p.Y)).ToArray(),
        hand.Limbs.Select(limb => limb with { Points = limb.Points.Select(p => P(p.X, 100 - p.Y)).ToArray() }).ToArray());

    /// <summary>One line that says what the picture shows, for the catalog lists.</summary>
    internal static string Describe(string? condition) => condition switch
    {
        "Peace and love" => "Index and middle fingers up in a V",
        "Thumb up" => "Fist with the thumb pointing up",
        "Thumb down" => "Fist with the thumb pointing down",
        "Closed fist" => "Every finger folded into the palm",
        "Open hand" => "Palm to the camera, fingers straight up",
        GestureHandCondition.BackOfHand => "Back to the camera, fingers straight up",
        GestureHandCondition.LeftTiltedPalm or GestureHandCondition.RightTiltedPalm =>
            "Palm to camera, fingers together at an angle, thumb out",
        GestureHandCondition.LeftTiltedBack or GestureHandCondition.RightTiltedBack =>
            "Back to camera, fingers together at an angle, thumb out",
        GestureHandCondition.LeftSideHand or GestureHandCondition.RightSideHand =>
            "Edge toward camera, fingers together and pointing up",
        GestureHandCondition.LeftPalmUp or GestureHandCondition.RightPalmUp =>
            "Hand open and flat, palm facing the ceiling",
        GestureHandCondition.LeftPalmDown or GestureHandCondition.RightPalmDown =>
            "Hand open and flat, palm facing the floor",
        GestureHandCondition.ClawOpen => "Thumb apart from the index tip, other fingers up",
        GestureHandCondition.ClawClosed => "Thumb tip on the index tip, other fingers up: the grip",
        GestureHandCondition.FrontLeftFrame => "Palm, index pointing right, thumb down: upper left corner",
        GestureHandCondition.BackLeftFrame => "Back, index pointing right, thumb up: lower left corner",
        GestureHandCondition.FrontRightFrame => "Palm, index pointing left, thumb down: upper right corner",
        GestureHandCondition.BackRightFrame => "Back, index pointing left, thumb up: lower right corner",
        GestureHandCondition.Present => "This hand in view, with any sign",
        GestureHandCondition.NotPresent => "This hand out of the camera's view",
        GestureHandCondition.Indifferent => "This hand is ignored, visible or not",
        _ => "",
    };

    // Static rows and action lines have no observed hand. Use the sign's own side when it specifies one.
    internal static void Draw(Graphics g, string picture, Rectangle bounds, bool leftHand = false)
    {
        bool left = leftHand || !GestureHandCondition.Suits(picture, rightHand: true);
        Draw(g, picture, bounds, left, left ? Studio.AccentHover : GestureGraphCanvas.RightColor);
    }

    /// <summary>Draws the picture of <paramref name="condition"/> centred in <paramref name="bounds"/>.</summary>
    internal static void Draw(Graphics g, string? condition, RectangleF bounds, bool leftHand, Color accent)
    {
        if (condition is null || bounds.Width < 4 || bounds.Height < 4) return;
        var saved = g.Save();
        try
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float size = Math.Min(bounds.Width, bounds.Height);
            var box = new RectangleF(bounds.X + (bounds.Width - size) / 2, bounds.Y + (bounds.Height - size) / 2, size, size);
            Paint(g, condition, box, leftHand, accent);
        }
        finally { g.Restore(saved); }
    }

    /// <summary>A ready bitmap of one picture (for check boxes, buttons and image galleries).</summary>
    internal static Bitmap Render(string condition, int size, bool leftHand, Color accent, Color? background = null)
    {
        var bitmap = new Bitmap(Math.Max(1, size), Math.Max(1, size), System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bitmap);
        g.Clear(background ?? Color.Transparent);
        Draw(g, condition, new RectangleF(0, 0, size, size), leftHand, accent);
        return bitmap;
    }

    private static void Paint(Graphics g, string condition, RectangleF box, bool mirror, Color accent)
    {
        switch (condition)
        {
            case Taught:
                var points = Star.Select(p => Map(p, box, false)).ToArray();
                using (var fill = new LinearGradientBrush(box, SkinLight, SkinDeep, 60f))
                using (var edge = new Pen(SkinEdge, Math.Max(1f, .02f * box.Width)) { LineJoin = LineJoin.Round })
                {
                    g.FillPolygon(fill, points);
                    g.DrawPolygon(edge, points);
                }
                break;
            case "Open hand": DrawHand(g, OpenHand, box, mirror, Skin); break;
            case "Peace and love": DrawHand(g, PeaceHand, box, mirror, Skin); break;
            case "Closed fist": DrawHand(g, FistHand, box, mirror, Skin); break;
            case "Thumb up": DrawHand(g, ThumbUpHand, box, mirror, Skin); break;
            case "Thumb down": DrawHand(g, ThumbDownHand, box, mirror, Skin); break;
            case GestureHandCondition.LeftSideHand or GestureHandCondition.RightSideHand:
                DrawHand(g, SideHand, box, condition == GestureHandCondition.LeftSideHand, Skin);
                break;
            case GestureHandCondition.LeftPalmUp or GestureHandCondition.RightPalmUp:
            case GestureHandCondition.LeftPalmDown or GestureHandCondition.RightPalmDown:
                mirror = condition is GestureHandCondition.LeftPalmUp or GestureHandCondition.LeftPalmDown;
                bool down = condition is GestureHandCondition.LeftPalmDown or GestureHandCondition.RightPalmDown;
                DrawHand(g, down ? PalmDownHand : PalmUpHand, box, mirror, Skin);
                if (down) BackMarks(g, box, mirror, accent, PalmDownHand.Limbs, [P(55, 55), P(50, 46), P(48, 37), P(51, 28)]);
                PalmArrow(g, box, down, accent);
                break;
            case GestureHandCondition.ClawOpen:
                DrawHand(g, ClawOpenHand, box, mirror, Skin);
                OpenGap(g, box, mirror, accent);
                break;
            case GestureHandCondition.ClawClosed:
                DrawHand(g, ClawClosedHand, box, mirror, Skin);
                GripSpark(g, box, mirror, accent);
                break;
            case GestureHandCondition.BackOfHand:
                // The open hand turned round: its thumb on the other side, its nails and knuckles to the camera.
                DrawHand(g, OpenHand, box, !mirror, Skin);
                BackMarks(g, box, !mirror, accent, OpenHand.Limbs, [P(41, 54), P(51, 51), P(60, 53), P(67.5, 58)]);
                break;
            case GestureHandCondition.LeftTiltedPalm or GestureHandCondition.RightTiltedPalm:
            case GestureHandCondition.LeftTiltedBack or GestureHandCondition.RightTiltedBack:
                // The sign names the anatomical hand. Turning it over swaps the thumb side,
                // while the example still leans inward. Either tilt direction works.
                bool left = condition is GestureHandCondition.LeftTiltedPalm or GestureHandCondition.LeftTiltedBack;
                bool back = condition is GestureHandCondition.LeftTiltedBack or GestureHandCondition.RightTiltedBack;
                mirror = left != back;
                float x = box.Left + box.Width / 2, y = box.Top + box.Height / 2;
                g.TranslateTransform(x, y);
                g.RotateTransform(left ? 40 : -40);
                g.TranslateTransform(-x, -y);
                DrawHand(g, TiltedHand, box, mirror, Skin);
                if (back) BackMarks(g, box, mirror, accent, TiltedHand.Limbs, [P(39.5, 54), P(49, 51), P(58.5, 53), P(67.5, 58)]);
                break;
            // A hand frame belongs to one hand, so its picture is always that hand, whatever list shows it.
            case GestureHandCondition.FrontLeftFrame or GestureHandCondition.FrontRightFrame:
                mirror = condition == GestureHandCondition.FrontLeftFrame;
                WindowCorner(g, box, mirror, lower: false, accent);
                DrawHand(g, FramePalmHand, box, mirror, Skin);
                break;
            case GestureHandCondition.BackLeftFrame or GestureHandCondition.BackRightFrame:
                mirror = condition == GestureHandCondition.BackLeftFrame;
                WindowCorner(g, box, mirror, lower: true, accent);
                DrawHand(g, FrameBackHand, box, mirror, Skin);
                BackMarks(g, box, mirror, accent, FrameBackHand.Limbs[3..], [P(54, 53), P(53, 66), P(54, 77), P(56, 87)]);
                break;
            case GestureHandCondition.Present:
                Viewfinder(g, box, accent);
                DrawHand(g, OpenHand, Shrink(box, .76f), mirror, Skin);
                break;
            case GestureHandCondition.NotPresent:
                Viewfinder(g, box, Color.FromArgb(150, 148, 163, 184));
                DrawHand(g, OpenHand, Shrink(box, .76f), mirror, Ghost);
                Slash(g, box);
                break;
            case GestureHandCondition.Indifferent:
                DrawHand(g, OpenHand, Shrink(box, .8f), mirror, Ghost);
                DashedRing(g, box);
                break;
        }
    }

    private enum Palette { Skin, Ghost }
    private const Palette Skin = Palette.Skin, Ghost = Palette.Ghost;

    private static RectangleF Shrink(RectangleF box, float factor)
    {
        float size = box.Width * factor;
        return new RectangleF(box.X + (box.Width - size) / 2, box.Y + (box.Height - size) / 2 + box.Height * .02f, size, size);
    }

    private static PointF Map(PointF point, RectangleF box, bool mirror) =>
        new(box.X + (mirror ? 100 - point.X : point.X) * box.Width / 100f, box.Y + point.Y * box.Height / 100f);

    private static void DrawHand(Graphics g, Hand hand, RectangleF box, bool mirror, Palette palette)
    {
        float scale = box.Width / 100f;
        float outline = Math.Max(1f, 1.5f * scale);
        bool ghost = palette == Ghost;
        // A soft drop shadow under the whole hand gives it depth on any background.
        if (!ghost)
        {
            var saved = g.Save();
            g.TranslateTransform(0, Math.Max(1f, 2.2f * scale));
            using var shadow = new SolidBrush(Color.FromArgb(70, 0, 0, 0));
            using var shadowPen = new Pen(Color.FromArgb(70, 0, 0, 0), 1);
            DrawShapes(g, hand, box, mirror, shadow, shadowPen, shadowPen, outline, shadowOnly: true);
            g.Restore(saved);
        }
        using var fill = ghost ? (Brush)new SolidBrush(GhostFill) : new LinearGradientBrush(box, SkinLight, SkinDeep, 60f);
        using var edge = new Pen(ghost ? GhostEdge : SkinEdge, outline * 2) { LineJoin = LineJoin.Round };
        using var limbFill = new Pen(fill, 1) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        DrawShapes(g, hand, box, mirror, fill, edge, limbFill, outline, shadowOnly: false);
    }

    private static void DrawShapes(Graphics g, Hand hand, RectangleF box, bool mirror, Brush fill, Pen edge, Pen limbFill, float outline, bool shadowOnly)
    {
        float scale = box.Width / 100f;
        var palm = hand.Palm.Select(p => Map(p, box, mirror)).ToArray();
        using (var path = new GraphicsPath())
        {
            path.AddClosedCurve(palm, .35f);
            if (shadowOnly)
            {
                using var wide = new Pen(edge.Color, outline * 2) { LineJoin = LineJoin.Round };
                g.FillPath(fill, path);
                g.DrawPath(wide, path);
            }
            else
            {
                g.DrawPath(edge, path);
                g.FillPath(fill, path);
            }
        }
        foreach (var limb in hand.Limbs)
        {
            var points = limb.Points.Select(p => Map(p, box, mirror)).ToArray();
            using var path = new GraphicsPath();
            if (limb.Smooth && points.Length > 2) path.AddCurve(points, .5f);
            else path.AddLines(points);
            using var halo = new Pen(edge.Color, limb.Width * scale + outline * 2)
            { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawPath(halo, path);
            if (shadowOnly) continue;
            limbFill.Width = limb.Width * scale;
            g.DrawPath(limbFill, path);
        }
    }

    // Back of the hand: a nail on every fingertip and the four knuckles in the lane colour, which only the back shows.
    private static void BackMarks(Graphics g, RectangleF box, bool mirror, Color accent, Limb[] nails, PointF[] knuckles)
    {
        float scale = box.Width / 100f;
        float width = Math.Max(1f, 4.6f * scale), outline = Math.Max(1f, 1.5f * scale);
        using var edge = new Pen(SkinEdge, width + outline) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var nail = new Pen(Color.FromArgb(255, 246, 238), width) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        foreach (var limb in nails)
        {
            PointF tip = limb.Points[^1], before = limb.Points[^2];
            float dx = before.X - tip.X, dy = before.Y - tip.Y, length = MathF.Sqrt(dx * dx + dy * dy);
            if (!(length > 0)) continue;
            var from = Map(P(tip.X + dx / length * 1.8f, tip.Y + dy / length * 1.8f), box, mirror);
            var to = Map(P(tip.X + dx / length * 5.8f, tip.Y + dy / length * 5.8f), box, mirror);
            g.DrawLine(edge, from, to);
            g.DrawLine(nail, from, to);
        }
        using var knuckle = new SolidBrush(accent);
        float r = Math.Max(1f, 2.4f * scale);
        foreach (var point in knuckles)
        {
            var at = Map(point, box, mirror);
            g.FillEllipse(knuckle, at.X - r, at.Y - r, r * 2, r * 2);
        }
    }

    // The arrow sits on the palm side, pointing toward the ceiling or floor regardless of the hand.
    private static void PalmArrow(Graphics g, RectangleF box, bool down, Color accent)
    {
        PointF At(float x, float y) => Map(P(x, down ? 100 - y : y), box, false);
        PointF[] arrow = [At(50, 4), At(68, 21), At(56, 21), At(56, 34), At(44, 34), At(44, 21), At(32, 21)];
        using var edge = new Pen(Color.FromArgb(210, 12, 18, 26), Math.Max(1f, .03f * box.Width)) { LineJoin = LineJoin.Round };
        using var fill = new SolidBrush(accent);
        g.DrawPolygon(edge, arrow);
        g.FillPolygon(fill, arrow);
    }

    // Hand frame: the corner of the window that the index finger and the thumb enclose, in the lane colour.
    private static void WindowCorner(Graphics g, RectangleF box, bool mirror, bool lower, Color accent)
    {
        float scale = box.Width / 100f;
        PointF At(float x, float y) => Map(P(x, lower ? 100 - y : y), box, mirror);
        PointF[] edge = [At(10, 61), At(53, 61), At(53, 95)];
        using (var glow = new Pen(Color.FromArgb(70, accent), Math.Max(2, 9 * scale)) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLines(glow, edge);
        using var line = new Pen(accent, Math.Max(1.4f, 4 * scale)) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLines(line, edge);
    }

    // Claw open: a dashed arc across the open gap between thumb tip and index tip.
    private static void OpenGap(Graphics g, RectangleF box, bool mirror, Color accent)
    {
        float scale = box.Width / 100f;
        var thumb = Map(P(11.5, 60.5), box, mirror);
        var bend = Map(P(6.5, 48.75), box, mirror);
        var index = Map(P(14.5, 37), box, mirror);
        using var dashes = new Pen(accent, Math.Max(1.2f, 3.2f * scale)) { DashStyle = DashStyle.Custom, DashPattern = [1.4f, 1.3f], DashCap = DashCap.Round };
        g.DrawCurve(dashes, [thumb, bend, index], .6f);
        using var dot = new SolidBrush(accent);
        float r = Math.Max(1.2f, 3.3f * scale);
        g.FillEllipse(dot, thumb.X - r, thumb.Y - r, r * 2, r * 2);
        g.FillEllipse(dot, index.X - r, index.Y - r, r * 2, r * 2);
    }

    // Claw closed: a bright contact where the thumb tip meets the index fingertip.
    private static void GripSpark(Graphics g, RectangleF box, bool mirror, Color accent)
    {
        float scale = box.Width / 100f;
        var contact = Map(P(15, 56), box, mirror);
        float glow = Math.Max(2.5f, 8.5f * scale), core = Math.Max(1.5f, 4.2f * scale);
        using var halo = new SolidBrush(Color.FromArgb(90, accent));
        g.FillEllipse(halo, contact.X - glow, contact.Y - glow, glow * 2, glow * 2);
        using var dot = new SolidBrush(accent);
        g.FillEllipse(dot, contact.X - core, contact.Y - core, core * 2, core * 2);
        using var rim = new Pen(Color.FromArgb(200, 12, 18, 26), Math.Max(1f, 1.3f * scale));
        g.DrawEllipse(rim, contact.X - core, contact.Y - core, core * 2, core * 2);
    }

    // Present / Not present: the corners of the camera's view.
    private static void Viewfinder(Graphics g, RectangleF box, Color color)
    {
        float scale = box.Width / 100f, inset = 5 * scale, arm = 17 * scale;
        using var pen = new Pen(color, Math.Max(1.2f, 4.6f * scale)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        float l = box.X + inset, t = box.Y + inset, r = box.Right - inset, b = box.Bottom - inset;
        g.DrawLines(pen, [new PointF(l, t + arm), new PointF(l, t), new PointF(l + arm, t)]);
        g.DrawLines(pen, [new PointF(r - arm, t), new PointF(r, t), new PointF(r, t + arm)]);
        g.DrawLines(pen, [new PointF(l, b - arm), new PointF(l, b), new PointF(l + arm, b)]);
        g.DrawLines(pen, [new PointF(r - arm, b), new PointF(r, b), new PointF(r, b - arm)]);
    }

    private static void Slash(Graphics g, RectangleF box)
    {
        float scale = box.Width / 100f;
        var from = new PointF(box.X + 20 * scale, box.Y + 82 * scale);
        var to = new PointF(box.X + 80 * scale, box.Y + 18 * scale);
        using var shade = new Pen(Color.FromArgb(210, 12, 18, 26), Math.Max(2.5f, 9 * scale)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(shade, from, to);
        using var stroke = new Pen(Color.FromArgb(248, 113, 113), Math.Max(1.4f, 5.4f * scale)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(stroke, from, to);
    }

    private static void DashedRing(Graphics g, RectangleF box)
    {
        float scale = box.Width / 100f, inset = 6 * scale;
        using var pen = new Pen(Color.FromArgb(170, 148, 163, 184), Math.Max(1.2f, 3.6f * scale)) { DashStyle = DashStyle.Custom, DashPattern = [2.2f, 1.6f], DashCap = DashCap.Round };
        g.DrawEllipse(pen, box.X + inset, box.Y + inset, box.Width - inset * 2, box.Height - inset * 2);
    }

    /// <summary>
    /// A padlock: closed for Lock, open while a grip lets go. <paramref name="keyhole"/> colours the keyhole
    /// when the padlock sits on a coloured disc.
    /// </summary>
    internal static void DrawPadlock(Graphics g, RectangleF box, Color color, bool open = false, Color? keyhole = null)
    {
        if (box.Width < 3 || box.Height < 3) return;
        var saved = g.Save();
        try
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float w = box.Width, h = box.Height;
            float bodyTop = box.Y + h * .46f;
            var body = new RectangleF(box.X + w * .16f, bodyTop, w * .68f, h * .48f);
            float shackleWidth = Math.Max(1.1f, w * .12f), sx = box.X + w * .3f, sw = w * .4f, lift = open ? h * .13f : 0;
            float arcTop = box.Y + h * .1f - lift;
            using (var pen = new Pen(color, shackleWidth) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var shackle = new GraphicsPath())
            {
                shackle.AddLine(sx + sw, bodyTop + h * .02f, sx + sw, arcTop + sw / 2);
                shackle.AddArc(sx, arcTop, sw, sw, 0, -180);
                shackle.AddLine(sx, arcTop + sw / 2, sx, open ? arcTop + sw / 2 + h * .05f : bodyTop + h * .02f);
                g.DrawPath(pen, shackle);
            }
            using (var fill = new SolidBrush(color))
            using (var shape = new GraphicsPath())
            {
                shape.AddRoundedRectangle(body, new SizeF(w * .18f, w * .18f));
                g.FillPath(fill, shape);
            }
            if (keyhole is Color hole && w >= 9)
            {
                using var brush = new SolidBrush(hole);
                float r = w * .075f, cx = body.X + body.Width / 2, cy = body.Y + body.Height * .42f;
                g.FillEllipse(brush, cx - r, cy - r, r * 2, r * 2);
                g.FillRectangle(brush, cx - r * .45f, cy, r * .9f, body.Height * .3f);
            }
        }
        finally { g.Restore(saved); }
    }
}
