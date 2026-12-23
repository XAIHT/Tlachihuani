// Tlachihuani — Angela López Mendoza · XAIHT
using System.Numerics;
using HandGI.Core.Engine;
using HandGI.Core.Vision;

internal static class OpenPalmEvidenceChecks
{
    internal static void Run()
    {
        foreach (var (scale, angle, mirror) in new[] { (1f, 0f, false), (.5f, .12f, false), (1.8f, -.12f, true) })
        {
            var hand = OpenHand(scale, angle, mirror);
            var report = Read(hand);
            Check(report.SignName == "Open hand" && report.OpenPalmGeometrySupport > .90f &&
                report.Confidence == (.45f + report.OpenPalmGeometrySupport) * .5f && report.Confidence <= .75f &&
                report.Ready.SequenceEqual(hand.Ready), "Upright mirrored and scaled hands must retain the raw scores and corroborate Open.");
            var copy = new HandFrame();
            report.CopyTo(copy);
            Check(copy.OpenPalmGeometrySupport == report.OpenPalmGeometrySupport, "Frame copying lost landmark corroboration.");
            copy.Set(new HandObservation(), 640, 480);
            Check(copy.OpenPalmGeometrySupport == 0 && copy.SignName is null, "A lost hand retained landmark evidence.");
        }
        foreach (var angle in new[] { 1.55f, -1.1f, MathF.PI })
        {
            var report = Read(OpenHand(angle: angle));
            Check(report is { OpenShape: true, Upright: false, SignName: null, NamedSign: null, OpenPalmGeometrySupport: 0 },
                "A rotated hand keeps its open shape but must never corroborate Open or guess an anatomical side.");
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
        // A hand close to the camera may lose only its wrist past the frame edge; the visible
        // straight digits still corroborate. A wrist far outside the frame is extrapolated.
        var nearCamera = OpenHand();
        for (int i = 0; i < nearCamera.Landmarks.Length / 3; i++) nearCamera.Landmarks[i * 3 + 1] += 225;
        var near = Read(nearCamera);
        Check(nearCamera.Landmarks[1] >= 480 && near.SignName == "Open hand" && near.OpenPalmGeometrySupport > .90f,
            "A clear open hand with only its wrist outside the frame was not corroborated.");
        Reject(hand => hand.Landmarks[1] = -200, "Wrist far outside the frame");
        Reject(hand => hand.Landmarks[62] = float.NaN, "Invalid landmark");
        Reject(hand => { hand.Ready[0] = .8f; hand.Ready[4] = .2f; }, "Strong None");
        Reject(hand => { hand.Ready[0] = .49f; hand.Ready[1] = .11f; hand.Ready[4] = .4f; }, "Substantial named competitor");
        Reject(hand => { hand.Ready[0] = .1f; hand.Ready[3] = .50f; hand.Ready[4] = .40f; }, "Winning named sign", "Closed fist");
        Reject(hand => hand.Ready[2] = float.NaN, "Malformed classifier result");
        var strong = OpenHand();
        strong.Ready[0] = .04f; strong.Ready[4] = .96f;
        Check(Read(strong) is { Confidence: .96f, OpenPalmGeometrySupport: 0 }, "Strong neural Open evidence must keep its full original confidence.");
        ShapeFacts();
        Console.WriteLine("PASS Upright open palm, rotation-independent shape, raw-score preservation, curled digits, thumb, clipping, invalid samples and competing classes.");
    }

    // The landmark shapes and strongest named class the gesture runtime uses to keep a lock and to
    // veto a contradicted sign. They must never change the reported sign.
    private static void ShapeFacts()
    {
        var open = Read(OpenHand());
        Check(open.OpenShape && !open.FistShape && open.SignName == "Open hand" && open.NamedSign == "Open hand" && open.NamedScore == .45f,
            "An open hand must report its shape and strongest named sign without changing the reported sign.");
        var fistHand = OpenHand();
        for (int finger = 0; finger < 4; finger++)
        {
            int mcp = 5 + finger * 4;
            Point(fistHand, mcp).CopyTo(fistHand.Landmarks, (mcp + 3) * 3);
            Point(fistHand, mcp + 1).CopyTo(fistHand.Landmarks, (mcp + 2) * 3);
        }
        var fist = Read(fistHand);
        Check(fist.FistShape && !fist.OpenShape && fist.SignName is null, "Four folded fingers must report the fist shape and never change the sign.");
        var copy = new HandFrame();
        fist.CopyTo(copy);
        Check(copy.FistShape && copy.NamedSign == fist.NamedSign && copy.NamedScore == fist.NamedScore, "Frame copying lost the shape facts.");
        copy.Set(new HandObservation(), 640, 480);
        Check(!copy.FistShape && !copy.OpenShape && copy.NamedSign is null, "A lost hand kept its shape facts.");
        fistHand.Landmarks[20 * 3] = -1;
        Check(!Read(fistHand).FistShape, "A clipped finger must not report a fist shape.");
        var tie = OpenHand();
        tie.Ready[0] = .2f; tie.Ready[3] = .4f; tie.Ready[4] = .4f;
        Check(Read(tie).NamedSign is null, "A tie between named signs must not name one.");
        var uncertain = OpenHand();
        uncertain.Presence = .89f;
        Check(!Read(uncertain).OpenShape, "An uncertain hand must not report a shape.");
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
            hand.Landmarks[i * 3 + 1] = 260 - point.Y;
            hand.Landmarks[i * 3 + 2] = point.Z;
        }
        return hand;
    }

    private static void Check(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException(message);
    }
}
