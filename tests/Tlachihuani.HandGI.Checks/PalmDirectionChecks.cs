// Tlachihuani — Angela López Mendoza · XAIHT
using System.Numerics;
using HandGI.Core.Engine;
using HandGI.Core.Gestures;
using HandGI.Core.Vision;

internal static class PalmDirectionChecks
{
    internal static HandObservation Pose(int side, bool up, float yaw = 0, float y = 360)
    {
        var hand = new HandObservation { HasHand = true, TrackId = side + 1, Presence = .98f, Handedness = side };
        hand.Ready[ReadyGestures.OpenPalmLabel] = 1;
        float reflection = (side == 1) == up ? 1 : -1;
        var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw * MathF.PI / 180f);
        void Set(int index, float x, float z)
        {
            var p = Vector3.Transform(new Vector3(x * reflection, 0, -z), rotation);
            hand.Landmarks[3 * index] = 640 + p.X;
            hand.Landmarks[3 * index + 1] = y;
            hand.Landmarks[3 * index + 2] = p.Z;
        }
        Set(0, 0, 0);
        for (int i = 1; i <= 4; i++) Set(i, -22 * i, 20 * i);
        for (int finger = 0; finger < 4; finger++)
            for (int j = 0; j < 4; j++)
                Set(5 + finger * 4 + j, 26 * (finger - 1.5f), 100 + j * (finger == 3 ? 24 : 31));
        return hand;
    }

    internal static void Run()
    {
        foreach (int side in new[] { 0, 1 })
        foreach (bool up in new[] { true, false })
        {
            string name = side == 0 ? up ? HandFrame.LeftPalmUp : HandFrame.LeftPalmDown
                : up ? HandFrame.RightPalmUp : HandFrame.RightPalmDown;
            foreach (float yaw in new[] { -90, -45, 0, 45, 90 })
            foreach (float y in new[] { 90, 360, 630 })
            {
                var hand = Pose(side, up, yaw, y);
                foreach (int lane in new[] { side, 1 - side, -1 })
                {
                    string? expected = lane == side ? name : null;
                    var frame = new HandFrame();
                    frame.Set(hand, 1280, 720, lane);
                    var shape = HandFrame.Shape(hand, 1280, 720, lane);
                    if (frame.SignName != expected || shape.PalmDirectionSign != expected ||
                        frame.OpenShape || frame.FistShape || frame.ClawOpen || frame.ClawClosed ||
                        frame.PalmFacing || frame.BackFacing || frame.Corner != WindowCorner.None ||
                        ReadyGestures.All.Any(g => GestureFusion.ReadyScore(g, hand.Ready, shape) != (g.Name == expected ? 1 : 0)))
                        throw new InvalidOperationException($"Palm conflict for {name}, yaw {yaw}, y {y}, lane {lane}.");
                }
            }
            void Reject(Action<HandObservation> edit)
            {
                var hand = Pose(side, up);
                edit(hand);
                if (PalmDirectionEvidence.Sign(hand, 1280, 720, side) != null)
                    throw new InvalidOperationException($"Accepted invalid {name}.");
            }
            Reject(hand => hand.Presence = .89f);
            Reject(hand => hand.Landmarks[11] = float.NaN);
            Reject(hand => hand.Landmarks[24] = -2000);
            Reject(hand => Array.Clear(hand.Landmarks));
            Reject(hand => Array.Copy(hand.Landmarks, 15, hand.Landmarks, 24, 3));
            Reject(hand => hand.Handedness = 1 - side);

            var edge = Pose(side, up, yaw: side == 0 ? 90 : -90);
            for (int i = 0; i < edge.Landmarks.Length; i += 3)
                edge.Landmarks[i] += side == 0 ? -440 : 440;
            edge.Presence = .92f;
            if (PalmDirectionEvidence.Sign(edge, 1280, 720, side) != name)
                throw new InvalidOperationException($"Lost a clean edge pose for {name}.");
            edge.NoiseRecovery = true;
            var copy = new HandObservation();
            edge.CopyTo(copy);
            if (PalmDirectionEvidence.Sign(copy, 1280, 720, side) is not null)
                throw new InvalidOperationException($"Accepted a weak noisy edge pose for {name}.");
            copy.Presence = .98f;
            if (PalmDirectionEvidence.Sign(copy, 1280, 720, side) != name)
                throw new InvalidOperationException($"Lost a clear edge pose for {name}.");
            copy.Clear();
            if (copy.NoiseRecovery) throw new InvalidOperationException("Noise state leaked to the next crop.");
            var centre = Pose(side, up, y: 10);
            centre.Presence = .92f;
            centre.NoiseRecovery = true;
            if (PalmDirectionEvidence.Sign(centre, 1280, 720, side) != name)
                throw new InvalidOperationException($"Lost an unobstructed noisy pose for {name}.");
        }
        // Pitch the hand out of the level-plane shortcut and give the thumb
        // separate depth. Reflect the landmarks, not just the preview.
        int classified = 0;
        foreach (float pitch in new[] { -.65f, -.38f, .38f, .65f })
        foreach (float yaw in new[] { -60f, -30f, 0f, 30f, 60f })
        foreach (float thumbLift in new[] { -65f, 15f, 65f })
        {
            var hand = Pose(1, true, yaw);
            hand.Landmarks[13] += thumbLift;
            var origin = new Vector3(640, 360, 0);
            for (int i = 0; i < 63; i += 3)
            {
                var point = new Vector3(hand.Landmarks.AsSpan(i, 3));
                var tilted = Vector3.Transform(point - origin, Quaternion.CreateFromAxisAngle(Vector3.UnitX, pitch));
                (origin + tilted).CopyTo(hand.Landmarks.AsSpan(i, 3));
            }
            var first = PalmDirectionEvidence.Measure(hand, 1280, 720);
            hand.Handedness = 0;
            for (int i = 0; i < 63; i += 3) hand.Landmarks[i] = 1280 - hand.Landmarks[i];
            var other = PalmDirectionEvidence.Measure(hand, 1280, 720);
            if (first.HasValue != other.HasValue || first is { } a && other is { } b &&
                (a.Side == b.Side || a.Down != b.Down))
                throw new InvalidOperationException("Reflection must preserve up/down and switch the physical hand.");
            if (first.HasValue) classified++;
        }
        if (classified == 0) throw new InvalidOperationException("No oblique palms recognized.");
        Console.WriteLine("Palm directions passed at three heights, five angles and both anatomical sides.");
    }
}
