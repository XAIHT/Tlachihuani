// HandGI engine (Angela López Mendoza · XAIHT), part of Tlachihuani. tlachihuani:trace-off (runs on every camera frame and in tight GPU and training loops; its own messages reach Tlachihuani.log through the HandGI log bridge)
namespace HandGI.Core.Vision;

/// <summary>Pixel layouts HandGI reads straight from the camera buffer (no CPU colour conversion).</summary>
public enum PixelLayoutKind
{
    Nv12,
    Yuy2,
    Bgra8,
    Rgba8,
    Gray8,
}

/// <summary>YUV quantisation range. Webcams almost always deliver "limited" (16–235) video range.</summary>
public enum YuvRange
{
    Limited,
    Full,
}

/// <summary>
/// The exact byte layout of a camera frame buffer: planes, offsets and strides. The GPU graphs are
/// generated for one layout, so strides and plane offsets become constants inside the graph.
/// </summary>
public sealed record FrameLayout(
    PixelLayoutKind Kind,
    int Width,
    int Height,
    int ByteLength,
    int Offset0,
    int Stride0,
    int Offset1,
    int Stride1)
{
    public string Key => $"{Kind}:{Width}x{Height}:{ByteLength}:{Offset0}/{Stride0}:{Offset1}/{Stride1}";

    public bool IsYuv => Kind is PixelLayoutKind.Nv12 or PixelLayoutKind.Yuy2;

    public override string ToString() => $"{Kind} {Width}×{Height}";

    /// <summary>Verify every sampled pixel is inside the buffer, including padded or bottom-up planes.</summary>
    public void Validate()
    {
        if (!Enum.IsDefined(Kind) || Width <= 0 || Height <= 0 || ByteLength <= 0)
            throw new ArgumentException("Frame layout requires a known pixel format and positive dimensions/buffer length.");
        if ((Kind is PixelLayoutKind.Nv12 or PixelLayoutKind.Yuy2) && (Width & 1) != 0)
            throw new ArgumentException("Subsampled YUV frames require an even width.");
        if (Kind == PixelLayoutKind.Nv12 && (Height & 1) != 0)
            throw new ArgumentException("NV12 frames require an even height.");
        long rowBytes = (long)Width * (Kind switch
        {
            PixelLayoutKind.Bgra8 or PixelLayoutKind.Rgba8 => 4,
            PixelLayoutKind.Yuy2 => 2,
            _ => 1,
        });
        ValidatePlane(Offset0, Stride0, Height, rowBytes);
        if (Kind == PixelLayoutKind.Nv12) ValidatePlane(Offset1, Stride1, Height / 2, Width);
    }

    private void ValidatePlane(int offset, int stride, int rows, long rowBytes)
    {
        long lastRow = offset + (long)(rows - 1) * stride;
        if (Math.Abs((long)stride) < rowBytes || Math.Min(offset, lastRow) < 0 ||
            Math.Max(offset, lastRow) + rowBytes > ByteLength)
            throw new ArgumentException("Frame plane offsets or strides extend beyond the camera buffer.");
    }

    /// <summary>A tightly packed layout (used by tests and synthetic frames).</summary>
    public static FrameLayout Packed(PixelLayoutKind kind, int width, int height)
    {
        FrameLayout result;
        checked
        {
            result = kind switch
            {
                PixelLayoutKind.Nv12 => new FrameLayout(kind, width, height, width * height + width * (height / 2), 0, width, width * height, width),
                PixelLayoutKind.Yuy2 => new FrameLayout(kind, width, height, width * height * 2, 0, width * 2, 0, 0),
                PixelLayoutKind.Bgra8 or PixelLayoutKind.Rgba8 => new FrameLayout(kind, width, height, width * height * 4, 0, width * 4, 0, 0),
                PixelLayoutKind.Gray8 => new FrameLayout(kind, width, height, width * height, 0, width, 0, 0),
                _ => throw new ArgumentOutOfRangeException(nameof(kind)),
            };
        }
        result.Validate();
        return result;
    }
}
