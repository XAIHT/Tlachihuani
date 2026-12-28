// HandGI engine (Angela López Mendoza · XAIHT), part of Tlachihuani. tlachihuani:trace-off (runs on every camera frame and in tight GPU and training loops; its own messages reach Tlachihuani.log through the HandGI log bridge)
using HandGI.Core.Vision;

namespace HandGI.Core.Gestures;

/// <summary>
/// Geometry shared by static recognition and action selection for this frame.
/// </summary>
/// <param name="Corner">The window corner a hand frame shows; None without one.</param>
/// <param name="Framing">The index finger is straight and the others folded: no fist and no thumb sign, whatever the classifier says.</param>
/// <param name="Upright">All four long fingers point up.</param>
/// <param name="TiltedSign">A tilted hand identified by anatomical side and visible face.</param>
/// <param name="SideSign">An upright edge-on hand identified by its anatomical side.</param>
/// <param name="PalmDirectionSign">An open, flat palm identified by anatomical hand and upward or downward facing.</param>
public readonly record struct HandShapeSignals(bool BackFacing, bool ClawOpen, bool ClawClosed,
    WindowCorner Corner = WindowCorner.None, bool Framing = false, bool Upright = false, string? TiltedSign = null,
    string? SideSign = null, string? PalmDirectionSign = null)
{
    internal string? ExclusiveSign => SideSign ?? PalmDirectionSign;

    // An exclusive pose without a matching lane must not fall through to another sign.
    internal bool UnassignedSideHand { get; init; }

    // The same geometry gate is applied before allocating the learned share
    // and before smoothing. A replacement retains its ready-made sign's id.
    internal bool Eligible(GestureClass gesture)
    {
        if (!gesture.Enabled || gesture.Locked || UnassignedSideHand) return false;
        var original = gesture.ReadyMadeId is { } id ? ReadyGestures.Find(id) : null;
        return original is null ? !gesture.IsReadyMade : Allows(original);
    }

    internal bool Allows(ReadyGesture sign) => sign switch
    {
        _ when UnassignedSideHand => false,
        { Source: ReadySignSource.SideHand } => sign.Name == SideSign && PalmDirectionSign is null,
        { Source: ReadySignSource.PalmDirection } => sign.Name == PalmDirectionSign && SideSign is null,
        _ when ExclusiveSign is not null => false,
        { Source: ReadySignSource.Tilt } => sign.Name == TiltedSign,
        { Label: ReadyGestures.OpenPalmLabel } => Upright && BackFacing == (sign.Source == ReadySignSource.BackOfHand),
        _ => TiltedSign is null,
    };
}

/// <summary>
/// Turns the GPU's answers for one frame into one probability per gesture of the profile, the way
/// MediaPipe combines a custom and the canned classifier: your own gestures are asked first, and
/// whatever they leave goes to Google's ready-made gestures. A switched-off (or replaced) gesture
/// always gets 0. Your gesture also has to look like its recorded examples (cosine similarity to
/// their centre), so a hand shape HandGI never saw cannot be taken for one of yours. A gesture
/// learned for both hands is also compared with the mirror image of its examples (the other hand);
/// the hand it resembles more counts.
/// Pure CPU bookkeeping: about 2,000 multiplications per frame.
/// </summary>
public sealed class GestureFusion
{
    /// <summary>Above its floor, a gesture's similarity needs this much more to count fully.</summary>
    public const float GateRamp = 0.05f;

    private readonly float[] _white = new float[HandGraphs.EmbeddingSize];

    /// <summary>The share of this frame claimed by your own gestures (0 = all left to the ready-made ones).</summary>
    public float OwnShare { get; private set; }

    /// <summary>Cosine similarity of this frame to the centre of each of your gestures (by your-gesture position), for the hand it resembles more.</summary>
    public float[] Similarity { get; } = new float[HandGraphs.MaxOwnGestures];

    /// <param name="shape">Without measured geometry the open hands, tilts, side hands, palm directions, claws and frames receive zero.</param>
    public void Fuse(GestureProfile profile, MediaPipeGestureModel model, ReadOnlySpan<float> ready, ReadOnlySpan<float> own, ReadOnlySpan<float> embedding, Span<float> fused,
        HandShapeSignals shape = default)
    {
        fused.Clear();
        Array.Clear(Similarity);
        var classes = profile.Classes;
        float ownShare = 0;

        if (profile.IsTrained)
        {
            var w = profile.Weights!;
            model.Whiten(embedding, _white);
            double norm = 0;
            foreach (float v in _white) norm += v * v;
            norm = Math.Sqrt(norm) + 1e-9;

            var mine = profile.MineIndices;
            for (int j = 0; j < mine.Length && j < HandGraphs.MaxOwnGestures; j++)
            {
                int offset = j * HandGraphs.EmbeddingSize;
                float similarity = Cosine(w.Centroids, offset, norm);
                float margin = similarity - w.Floors[j];
                if (w.BothHands(j))
                {
                    float other = Cosine(w.MirrorCentroids, offset, norm);
                    if (other - w.MirrorFloors[j] > margin)
                    {
                        similarity = other;
                        margin = other - w.MirrorFloors[j];
                    }
                }
                Similarity[j] = similarity;
                if (!shape.Eligible(classes[mine[j]])) continue;
                float gate = Math.Clamp(margin / GateRamp, 0f, 1f);
                float p = own[j + 1] * gate;
                fused[mine[j]] = p;
                ownShare += p;
            }
        }

        float rest = Math.Max(0f, 1f - ownShare);
        for (int i = 0; i < classes.Count && i < fused.Length; i++)
        {
            var c = classes[i];
            if (!c.IsReadyMade || !c.Enabled || c.Locked || c.Ready is not { } r) continue;
            fused[i] = rest * ReadyScore(r, ready, shape);
        }
        OwnShare = ownShare;
    }

    /// <summary>
    /// The classifier's open-hand row is usable only for upright hands facing the camera.
    /// Tilts, side hands and palm directions use joint evidence even when the classifier returns None.
    /// </summary>
    public static float ReadyScore(ReadyGesture sign, ReadOnlySpan<float> ready, HandShapeSignals shape) =>
        !shape.Allows(sign) ? 0f : sign.Source switch
    {
        ReadySignSource.Classifier => ReadyGestures.Folded(sign.Label) && shape.Framing ? 0f : Row(ready, sign.Label),
        ReadySignSource.BackOfHand => Row(ready, sign.Label),
        ReadySignSource.Tilt or ReadySignSource.SideHand or ReadySignSource.PalmDirection => 1f,
        ReadySignSource.ClawOpen => shape.ClawOpen ? 1f : 0f,
        ReadySignSource.ClawClosed => shape.ClawClosed ? 1f : 0f,
        ReadySignSource.HandFrame => sign.Corner != WindowCorner.None && shape.Corner == sign.Corner ? 1f : 0f,
        _ => 0f,
    };

    // A shorter classifier buffer has no evidence for the rows it lacks.
    private static float Row(ReadOnlySpan<float> ready, int label) => label >= 0 && label < ready.Length ? ready[label] : 0f;

    /// <summary>Cosine similarity of the whitened frame to one unit-length centre.</summary>
    private float Cosine(float[] centres, int offset, double norm)
    {
        double dot = 0;
        for (int k = 0; k < HandGraphs.EmbeddingSize; k++) dot += _white[k] * centres[offset + k];
        return (float)(dot / norm);
    }
}
