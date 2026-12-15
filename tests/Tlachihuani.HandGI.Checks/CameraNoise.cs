// Tlachihuani — Angela López Mendoza · XAIHT
// A dim room and a noisy camera, added to recorded pixels. Offline replays only.

/// <summary>
/// The same seed always gives the same pictures, so two versions of the recognizer meet identical noise.
/// Grain changes from pixel to pixel and from frame to frame. Blotches are soft 8-pixel patches of wrong
/// color, as cameras that compress a dim picture leave them. Both are standard deviations in 0-255 levels.
/// </summary>
internal sealed class CameraNoise
{
    private const int Patch = 8;
    private readonly float[] normal = new float[1 << 20];
    private readonly float light, grain, blotch;
    private readonly int seed;

    internal CameraNoise(float light, float grain, float blotch, int seed)
    {
        if (light is not (> 0 and <= 1) || grain is not (>= 0 and <= 100) || blotch is not (>= 0 and <= 100))
            throw new ArgumentOutOfRangeException(nameof(light), "Use light above 0 up to 1, and noise from 0 to 100.");
        (this.light, this.grain, this.blotch, this.seed) = (light, grain, blotch, seed);
        var random = new Random(20261215);
        for (int i = 0; i < normal.Length; i += 2)
        {
            double radius = Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())), angle = 2 * Math.PI * random.NextDouble();
            normal[i] = (float)(radius * Math.Cos(angle));
            normal[i + 1] = (float)(radius * Math.Sin(angle));
        }
    }

    internal void Apply(byte[] bgra, int width, int height, int stride, long frame)
    {
        int columns = width / Patch + 2, rows = height / Patch + 2;
        var patches = new float[rows * columns * 3];
        for (int i = 0; i < patches.Length; i++) patches[i] = normal[Mix(frame, -1 - i)];
        Parallel.For(0, height, y =>
        {
            var line = bgra.AsSpan(y * stride, width * 4);
            int at = Mix(frame, y), mask = normal.Length - 1;
            int above = y / Patch * columns * 3, below = above + columns * 3;
            float down = (y % Patch + .5f) / Patch;
            for (int x = 0; x < width; x++)
            {
                float shared = grain * normal[at++ & mask], across = (x % Patch + .5f) / Patch;
                int patch = x / Patch * 3;
                for (int c = 0; c < 3; c++)
                {
                    float top = patches[above + patch + c] * (1 - across) + patches[above + patch + 3 + c] * across;
                    float bottom = patches[below + patch + c] * (1 - across) + patches[below + patch + 3 + c] * across;
                    float value = light * line[x * 4 + c] + shared + .5f * grain * normal[at++ & mask]
                        + blotch * (top * (1 - down) + bottom * down);
                    line[x * 4 + c] = (byte)Math.Clamp(value + .5f, 0, 255);
                }
            }
        });
    }

    // A well-spread place in the bank for each frame and row (SplitMix64).
    private int Mix(long frame, long row)
    {
        unchecked
        {
            ulong z = (ulong)(seed * 1_000_003L + frame) * 0x9E3779B97F4A7C15UL + (ulong)row * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return (int)((z ^ (z >> 31)) & (ulong)(normal.Length - 1));
        }
    }
}
