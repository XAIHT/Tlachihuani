// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (per-frame pixel sampling)
using System.Numerics;
using System.Runtime.CompilerServices;
using HandGI.Core.Engine;
using Microsoft.ML.OnnxRuntime;

namespace HandGI.Core.Vision;

/// <summary>
/// Detect widespread isolated bright or dark pixels before the model sampler
/// takes its first crop. Clean pictures, including the preview, keep their bytes.
/// </summary>
internal sealed class ImpulseDenoiser : IDisposable
{
    private FrameBuffer? _output;
    private byte[] _medianRow = [];
    private bool _disposed;

    internal bool IsFiltered(OrtValue frame) => ReferenceEquals(frame, _output?.Value);

    /// <summary>Borrowed result, valid through this picture's inference. The caller retains the input.</summary>
    internal OrtValue Filter(OrtValue frame, FrameLayout layout, bool reduceGrain = false)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        layout.Validate();
        var source = frame.GetTensorDataAsSpan<byte>()[..layout.ByteLength];
        int step = layout.Kind switch
        {
            PixelLayoutKind.Bgra8 or PixelLayoutKind.Rgba8 => 4,
            PixelLayoutKind.Yuy2 => 2,
            _ => 1,
        };
        if (!Noisy(source, layout, step)) return frame;

        if (_output is null || _output.Layout != layout)
        {
            _output?.Dispose();
            _output = new FrameBuffer(layout);
        }
        // Preserve both the original capture and every byte outside the colour
        // channels. In YUV only the luma samples are filtered, never shared chroma.
        source.CopyTo(_output.Data);
        if (reduceGrain && _medianRow.Length < layout.Width * step)
            _medianRow = new byte[layout.Width * step];
        FilterRows(source, _output.Data, layout, step, reduceGrain ? _medianRow : default);
        return _output.Value;
    }

    private static bool Noisy(ReadOnlySpan<byte> data, FrameLayout layout, int step)
    {
        // Probe at most 64 × 64 points. Stagger columns on each row to avoid
        // repeatedly landing on the same part of a patterned background.
        int width = layout.Width, height = layout.Height, stride = layout.Stride0;
        if (width < 3 || height < 3) return false;
        int dx = 1 + (width - 3) / 64, dy = 1 + (height - 3) / 64;
        int probes = 0, hits = 0;
        uint regions = 0;
        // Video-range black and white are 16 and 235. On RGB use green as the
        // brightness proxy and require the whole pixel to be near the same extreme.
        int low = layout.IsYuv ? 20 : 4, high = layout.IsYuv ? 231 : 251;
        for (int y = 1 + dy / 2, row = 0; y < height - 1; y += dy, row++)
        {
            int start = layout.Offset0 + y * stride + (step == 4 ? 1 : 0);
            for (int x = 1 + row * 17 % dx; x < width - 1; x += dx)
            {
                probes++;
                int at = start + x * step, centre = data[at];
                if (centre > low && centre < high) continue;
                if (step == 4 && (Math.Abs(data[at - 1] - centre) > 8 || Math.Abs(data[at + 1] - centre) > 8)) continue;
                // Edges, lines and checkerboards have at least one similar neighbour.
                const int contrast = 56;
                if (Math.Abs(data[at - step] - centre) < contrast || Math.Abs(data[at + step] - centre) < contrast ||
                    Math.Abs(data[at - stride] - centre) < contrast || Math.Abs(data[at + stride] - centre) < contrast ||
                    Math.Abs(data[at - stride - step] - centre) < contrast || Math.Abs(data[at - stride + step] - centre) < contrast ||
                    Math.Abs(data[at + stride - step] - centre) < contrast || Math.Abs(data[at + stride + step] - centre) < contrast) continue;
                hits++;
                regions |= 1u << ((x < width / 2 ? 0 : 1) + (y < height / 2 ? 0 : 2));
            }
        }
        // Require at least 1 in 160 probes in at least three quadrants. A single
        // speck or a patch of high-contrast texture cannot switch on the filter.
        return hits >= 8 && hits * 160 >= probes && BitOperations.PopCount(regions) >= 3;
    }

    private static void FilterRows(ReadOnlySpan<byte> source, Span<byte> destination, FrameLayout layout, int step,
        Span<byte> medianRow)
    {
        // A 3 × 3 median rejects both polarities without averaging across edges.
        // Each vector starts on a pixel boundary. Windows x64 stores the low byte first.
        var mask = step switch
        {
            4 => Vector.AsVectorByte(new Vector<uint>(0x00ffffffu)),
            2 => Vector.AsVectorByte(new Vector<ushort>(0x00ff)),
            _ => Vector<byte>.AllBitsSet,
        };
        int stride = layout.Stride0, rowBytes = layout.Width * step;
        int size = Vector<byte>.Count;
        for (int y = 0; y < layout.Height; y++)
        {
            int row = layout.Offset0 + y * stride;
            var above = source.Slice(y == 0 ? row : row - stride, rowBytes);
            var here = source.Slice(row, rowBytes);
            var below = source.Slice(y == layout.Height - 1 ? row : row + stride, rowBytes);
            var output = destination.Slice(row, rowBytes);
            int end = rowBytes - step;
            // Overlap the final vector with its predecessor for a short tail.
            // Both read only from the original frame.
            if (end - step >= size)
            {
                for (int i = step; ; i += size)
                {
                    int x = Math.Min(i, end - size);
                    var a = Sorted(above, x, step);
                    var b = Sorted(here, x, step);
                    var c = Sorted(below, x, step);
                    var low = Vector.Max(a.Low, Vector.Max(b.Low, c.Low));
                    var mid = Median(a.Mid, b.Mid, c.Mid);
                    var high = Vector.Min(a.High, Vector.Min(b.High, c.High));
                    var filtered = Vector.ConditionalSelect(mask, Median(low, mid, high), new Vector<byte>(here[x..]));
                    filtered.CopyTo(output[x..]);
                    if (x + size == end) break;
                }
            }
            // Handle the outside columns and rows too narrow for one vector.
            int increment = end - step >= size ? end : step;
            for (int x = 0; x <= end; x += increment)
                for (int channel = 0; channel < (step == 4 ? 3 : 1); channel++)
                    output[x + channel] = BorderMedian(above, here, below, x + channel, step);
            if (!medianRow.IsEmpty)
            {
                output.CopyTo(medianRow);
                ReduceGrain(medianRow[..rowBytes], output, step, mask);
            }
        }
    }

    // After three misses, smooth small residual fluctuations along
    // each scan line. Keep both sides of an edge intact. Never mix channels.
    private static void ReduceGrain(ReadOnlySpan<byte> row, Span<byte> output, int step, Vector<byte> mask)
    {
        const byte range = 24;
        int end = row.Length - step, size = Vector<byte>.Count;
        if (end - step < size)
        {
            for (int x = step; x < end; x += step)
                for (int c = x; c < x + (step == 4 ? 3 : 1); c++)
                {
                    int a = row[c - step], b = row[c], d = row[c + step];
                    if (Math.Max(a, Math.Max(b, d)) - Math.Min(a, Math.Min(b, d)) <= range)
                        output[c] = (byte)((a + 2 * b + d + 2) / 4);
                }
            return;
        }
        static Vector<ushort> Blend(Vector<ushort> a, Vector<ushort> b, Vector<ushort> c) =>
            (a + b + b + c + new Vector<ushort>(2)) >> 2;
        for (int i = step; ; i += size)
        {
            int x = Math.Min(i, end - size);
            var a = new Vector<byte>(row[(x - step)..]);
            var b = new Vector<byte>(row[x..]);
            var c = new Vector<byte>(row[(x + step)..]);
            var spread = Vector.Max(a, Vector.Max(b, c)) - Vector.Min(a, Vector.Min(b, c));
            var smooth = Vector.Narrow(Blend(Vector.WidenLower(a), Vector.WidenLower(b), Vector.WidenLower(c)),
                Blend(Vector.WidenUpper(a), Vector.WidenUpper(b), Vector.WidenUpper(c)));
            Vector.ConditionalSelect(mask & Vector.LessThanOrEqual(spread, new Vector<byte>(range)), smooth, b).CopyTo(output[x..]);
            if (x + size == end) break;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static (Vector<byte> Low, Vector<byte> Mid, Vector<byte> High) Sorted(ReadOnlySpan<byte> row, int x, int step)
    {
        var a = new Vector<byte>(row[(x - step)..]);
        var b = new Vector<byte>(row[x..]);
        var c = new Vector<byte>(row[(x + step)..]);
        var low = Vector.Min(a, b);
        var high = Vector.Max(a, b);
        return (Vector.Min(low, c), Vector.Max(low, Vector.Min(high, c)), Vector.Max(high, c));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<byte> Median(Vector<byte> a, Vector<byte> b, Vector<byte> c) =>
        Vector.Max(Vector.Min(a, b), Vector.Min(Vector.Max(a, b), c));

    private static byte BorderMedian(ReadOnlySpan<byte> above, ReadOnlySpan<byte> here, ReadOnlySpan<byte> below, int at, int step)
    {
        int left = at < step ? at : at - step;
        int right = at + step >= here.Length ? at : at + step;
        Span<byte> samples = [above[left], above[at], above[right], here[left], here[at], here[right], below[left], below[at], below[right]];
        samples.Sort();
        return samples[4];
    }

    public void Dispose()
    {
        _output?.Dispose();
        _output = null;
        _disposed = true;
    }
}
