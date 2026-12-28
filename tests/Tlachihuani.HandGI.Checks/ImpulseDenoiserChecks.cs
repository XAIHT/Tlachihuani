// Tlachihuani — Angela López Mendoza · XAIHT
using System.Diagnostics;
using HandGI.Core.Engine;
using HandGI.Core.Vision;

internal static class ImpulseDenoiserChecks
{
    internal static void Run()
    {
        using var denoiser = new ImpulseDenoiser();
        foreach (var kind in Enum.GetValues<PixelLayoutKind>())
        {
            // Deliberately leave a partial SIMD block at the end of each row.
            var packed = FrameLayout.Packed(kind, 146, 98);
            CheckFrame(denoiser, packed, limited: false);
            int stride = packed.Stride0 + 11, uvStride = packed.Stride1 + 7;
            int uvStart = 17 + stride * packed.Height;
            bool nv12 = kind == PixelLayoutKind.Nv12;
            var padded = packed with
            {
                Offset0 = 9 + stride * (packed.Height - 1), Stride0 = -stride,
                Offset1 = nv12 ? uvStart + uvStride * (packed.Height / 2 - 1) : 0,
                Stride1 = nv12 ? -uvStride : 0,
                ByteLength = uvStart + (nv12 ? uvStride * (packed.Height / 2) : 0) + 13,
            };
            CheckFrame(denoiser, padded, limited: padded.IsYuv);
        }
        CheckFrame(denoiser, FrameLayout.Packed(PixelLayoutKind.Gray8, 16, 120), limited: false);
        foreach (int width in new[] { 1, 2, 3 })
        {
            using var small = new FrameBuffer(FrameLayout.Packed(PixelLayoutKind.Gray8, width, 4));
            Require(ReferenceEquals(small.Value, denoiser.Filter(small.Value, small.Layout)), "Changed a tiny frame.");
        }
        Measure(denoiser);
        Console.WriteLine("PASS adaptive impulse removal, clean bypass, signed strides, alpha, chroma and input ownership.");
    }

    private static void Measure(ImpulseDenoiser denoiser)
    {
        var layout = FrameLayout.Packed(PixelLayoutKind.Bgra8, 1920, 1080);
        using var frame = new FrameBuffer(layout);
        double MedianMs(bool noisy, bool reduceGrain = false)
        {
            for (int i = 0; i < 4; i++)
            {
                var result = denoiser.Filter(frame.Value, layout, reduceGrain);
                Require(ReferenceEquals(frame.Value, result) != noisy && denoiser.IsFiltered(result) == noisy
                    && !denoiser.IsFiltered(frame.Value), "Unexpected 1080p filter selection.");
            }
            Span<double> times = stackalloc double[21];
            for (int i = 0; i < times.Length; i++)
            {
                long start = Stopwatch.GetTimestamp();
                denoiser.Filter(frame.Value, layout, reduceGrain);
                times[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }
            times.Sort();
            return times[times.Length / 2];
        }
        Array.Fill(frame.Data, (byte)120);
        double clean = MedianMs(noisy: false);
        var random = new Random(2712);
        for (int i = 0; i < frame.Data.Length; i += 4)
        {
            int grain = random.Next(-18, 19), impulse = random.Next(100);
            frame.Data.AsSpan(i, 3).Fill((byte)(impulse < 4 ? impulse < 2 ? 0 : 255 : 120 + grain));
        }
        double filtered = MedianMs(noisy: true);
        double retry = MedianMs(noisy: true, reduceGrain: true);
        Console.WriteLine($"{layout} median over 21 frames, probe only {clean:F3} ms, median {filtered:F3} ms, grain retry {retry:F3} ms.");
    }

    private static void CheckFrame(ImpulseDenoiser denoiser, FrameLayout layout, bool limited)
    {
        using var frame = new FrameBuffer(layout);
        byte[] bytes = frame.Data;
        var random = new Random(2712);
        random.NextBytes(bytes); // Unique padding, alpha and chroma expose stray writes.
        int step = layout.Kind switch
        {
            PixelLayoutKind.Bgra8 or PixelLayoutKind.Rgba8 => 4,
            PixelLayoutKind.Yuy2 => 2,
            _ => 1,
        };
        int channels = step == 4 ? 3 : 1;
        int At(int x, int y) => layout.Offset0 + y * layout.Stride0 + x * step;
        void Bypass(string scene)
        {
            var saved = bytes.ToArray();
            Require(ReferenceEquals(frame.Value, denoiser.Filter(frame.Value, layout)) &&
                ReferenceEquals(frame.Value, denoiser.Filter(frame.Value, layout, reduceGrain: true)) &&
                bytes.AsSpan().SequenceEqual(saved),
                $"{layout} failed to bypass {scene}.");
        }

        for (int y = 0; y < layout.Height; y++)
            for (int x = 0; x < layout.Width; x++)
                bytes.AsSpan(At(x, y), channels).Fill((byte)(((x + y) & 1) * 255));
        Bypass("a clean checkerboard");

        // A sharp step separates two regions. A spatial blur would spread that
        // edge. Give the channels separate baselines to expose colour mixing.
        for (int y = 0; y < layout.Height; y++)
            for (int x = 0; x < layout.Width; x++)
                for (int c = 0; c < channels; c++)
                    bytes[At(x, y) + c] = (byte)((x < layout.Width / 2 ? 74 : 168) + c * 9);
        var clean = bytes.ToArray();
        Bypass("a clean edge");
        bytes.AsSpan(At(1, 1), channels).Fill(255);
        Bypass("a single speck");
        clean.CopyTo(bytes, 0);

        // Same stress distribution as SideMediaChecks, also at video-range levels.
        int black = limited ? 16 : 0, white = limited ? 235 : 255;
        for (int y = 0; y < layout.Height; y++)
            for (int x = 0; x < layout.Width; x++)
            {
                int grain = random.Next(-18, 19), impulse = random.Next(100);
                for (int c = 0; c < channels; c++)
                {
                    int i = At(x, y) + c;
                    bytes[i] = (byte)(impulse < 4 ? impulse < 2 ? black : white : bytes[i] + grain);
                }
            }
        var noisy = bytes.ToArray();
        var result = denoiser.Filter(frame.Value, layout);
        Require(!ReferenceEquals(result, frame.Value) && bytes.AsSpan().SequenceEqual(noisy),
            $"{layout} missed dense impulses or changed the source.");
        var filtered = result.GetTensorDataAsSpan<byte>();
        long before = 0, after = 0;
        int outliers = 0, remaining = 0;
        var expected = noisy.ToArray();
        Span<byte> window = stackalloc byte[9];
        for (int y = 0; y < layout.Height; y++)
            for (int x = 0; x < layout.Width; x++)
                for (int c = 0; c < channels; c++)
                {
                    int i = At(x, y) + c;
                    int inputError = Math.Abs(clean[i] - noisy[i]), outputError = Math.Abs(clean[i] - filtered[i]);
                    before += inputError;
                    after += outputError;
                    if (inputError > 48) outliers++;
                    if (outputError > 48) remaining++;
                    int n = 0;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                            window[n++] = noisy[At(Math.Clamp(x + dx, 0, layout.Width - 1), Math.Clamp(y + dy, 0, layout.Height - 1)) + c];
                    window.Sort();
                    expected[i] = window[4];
                }
        Require(filtered.SequenceEqual(expected), $"{layout} differed from the scalar median or changed unrelated bytes.");
        Require(after * 2 < before && remaining * 10 < outliers,
            $"{layout} insufficient reduction in error ({before} to {after}) or impulses ({outliers} to {remaining}).");
        Require(ReferenceEquals(result, denoiser.Filter(frame.Value, layout)), $"{layout} did not reuse its output.");
        var retry = denoiser.Filter(frame.Value, layout, reduceGrain: true);
        Require(ReferenceEquals(result, retry) && noisy.AsSpan().SequenceEqual(bytes), $"{layout} changed a buffer on retry.");
        var smooth = expected.ToArray();
        long retryError = 0;
        for (int y = 0; y < layout.Height; y++)
            for (int x = 0; x < layout.Width; x++)
                for (int c = 0; c < channels; c++)
                {
                    int i = At(x, y) + c;
                    if (x > 0 && x + 1 < layout.Width)
                    {
                        int a = expected[i - step], b = expected[i], d = expected[i + step];
                        if (Math.Max(a, Math.Max(b, d)) - Math.Min(a, Math.Min(b, d)) <= 24)
                            smooth[i] = (byte)((a + 2 * b + d + 2) / 4);
                    }
                    retryError += Math.Abs(clean[i] - smooth[i]);
                }
        Require(retry.GetTensorDataAsSpan<byte>().SequenceEqual(smooth) && retryError < after,
            $"{layout} grain retry differed from scalar output or failed to reduce error ({after} to {retryError}).");
        clean.CopyTo(bytes, 0);
        Bypass("a clean frame immediately after a noisy one");
        Console.WriteLine($"{layout}, stride {layout.Stride0}: absolute error {before} → {after} → {retryError}, median outliers {outliers} → {remaining}.");
    }

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
}
