// Tlachihuani — Angela López Mendoza · XAIHT
using System.Numerics;
using HandGI.Core.Engine;
using HandGI.Core.Vision;

internal static class OpenPalmEvidenceChecks
{
    internal static void Run()
    {
        foreach (var (scale, angle, mirror) in new[] { (1f, 0f, false), (.5f, 1.55f, false), (1.8f, -1.1f, true) })
        {
            var hand = OpenHand(scale, angle, mirror);
            var report = Read(hand);
            Check(report.SignName == "Open hand" && report.OpenPalmGeometrySupport > .90f &&
                report.Confidence == (.45f + report.OpenPalmGeometrySupport) * .5f && report.Confidence <= .75f &&
                report.Ready.SequenceEqual(hand.Ready), "Equivalent rotated, mirrored and scaled open hands must retain the raw scores and corroborate Open.");
            var copy = new HandFrame();
            report.CopyTo(copy);
            Check(copy.OpenPalmGeometrySupport == report.OpenPalmGeometrySupport, "Frame copying lost landmark corroboration.");
            copy.Set(new HandObservation(), 640, 480);
            Check(copy.OpenPalmGeometrySupport == 0 && copy.SignName is null, "A lost hand retained landmark evidence.");
        }
        foreach (var extended in new[] { 0, 1, 2 })
        {
            var hand = OpenHand();
            // Close all fingers for a fist, leave one straight for pointing or two for Victory.
            for (int finger = extended; finger < 4; finger++)
            {
                int mcp = 5 + finger * 4;
                Point(hand, mcp).CopyTo(hand.Landmarks, (mcp + 3) * 3);
                Point(hand, mcp + 1).CopyTo(hand.Landmarks, (mcp + 2) * 3);
            }
            Check(Read(hand).SignName is null, "A partially curled hand must not become an open palm.");
        }
        Reject(hand => Point(hand, 5).CopyTo(hand.Landmarks, 4 * 3), "Tucked thumb");
        Reject(hand => hand.Presence = .89f, "Uncertain presence");
        Reject(hand => hand.Landmarks[12] = -1, "Clipped thumb");
        Reject(hand => hand.Landmarks[62] = float.NaN, "Invalid landmark");
        Reject(hand => { hand.Ready[0] = .8f; hand.Ready[4] = .2f; }, "Strong None");
        Reject(hand => { hand.Ready[0] = .49f; hand.Ready[1] = .11f; hand.Ready[4] = .4f; }, "Substantial named competitor");
        Reject(hand => { hand.Ready[0] = .1f; hand.Ready[3] = .50f; hand.Ready[4] = .40f; }, "Winning named sign", "Closed fist");
        Reject(hand => hand.Ready[2] = float.NaN, "Malformed classifier result");
        var strong = OpenHand();
        strong.Ready[0] = .04f; strong.Ready[4] = .96f;
        Check(Read(strong) is { Confidence: .96f, OpenPalmGeometrySupport: 0 }, "Strong neural Open evidence must keep its full original confidence.");
        Console.WriteLine("PASS Open palm landmark corroboration: 3D angle/scale/mirror invariance, raw-score preservation, curled digits, thumb, clipping, invalid samples and competing classes.");
    }

    private static void Reject(Action<HandObservation> change, string description, string? expected = null)
    {
        var hand = OpenHand();
        change(hand);
        var frame = Read(hand);
        Check(frame.SignName == expected && frame.OpenPalmGeometrySupport == 0, description + " was incorrectly corroborated.");
    }

    private static HandFrame Read(HandObservation hand)
    {
        var frame = new HandFrame();
        frame.Set(hand, 640, 480);
        return frame;
    }

    private static float[] Point(HandObservation hand, int index) => hand.Landmarks[(index * 3)..(index * 3 + 3)];

    private static HandObservation OpenHand(float scale = 1, float angle = 0, bool mirror = false)
    {
        var hand = new HandObservation { HasHand = true, Presence = .98f, Handedness = .98f, TrackId = 1 };
        hand.Ready[0] = .55f; hand.Ready[4] = .45f;
        Vector3[] joints = [ new(0, 0, 0),
            new(-15, 8, 0), new(-25, 14, 0), new(-38, 22, 0), new(-50, 29, 0),
            new(-21, 45, 0), new(-25, 64, 1), new(-28, 78, 2), new(-31, 90, 2),
            new(-5, 48, 0), new(-6, 70, 1), new(-7, 85, 2), new(-8, 100, 2),
            new(10, 46, 0), new(12, 65, 1), new(14, 80, 2), new(16, 92, 2),
            new(23, 39, 0), new(30, 54, 1), new(35, 65, 2), new(39, 75, 2) ];
        var rotation = Matrix4x4.CreateRotationY(.27f) * Matrix4x4.CreateRotationZ(angle);
        for (int i = 0; i < joints.Length; i++)
        {
            var point = Vector3.Transform(joints[i] * scale, rotation);
            hand.Landmarks[i * 3] = 320 + (mirror ? -point.X : point.X);
            hand.Landmarks[i * 3 + 1] = 220 + point.Y;
            hand.Landmarks[i * 3 + 2] = point.Z;
        }
        return hand;
    }

    private static void Check(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException(message);
    }
}
