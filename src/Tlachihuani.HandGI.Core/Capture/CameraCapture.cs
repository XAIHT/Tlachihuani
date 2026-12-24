// HandGI engine (Angela López Mendoza · XAIHT), part of Tlachihuani. tlachihuani:trace-off (runs on every camera frame and in tight GPU and training loops; its own messages reach Tlachihuani.log through the HandGI log bridge)
using System.Runtime.InteropServices;
using HandGI.Core.Util;
using HandGI.Core.Vision;
using Windows.Graphics.Imaging;
using Windows.Media.Capture;
using Windows.Media.Capture.Frames;
using Windows.Media.MediaProperties;
using WinRT;

namespace HandGI.Core.Capture;

public enum CameraKind { Color, Infrared }

/// <summary>A camera stream the user can pick (a colour or infrared source of a camera).</summary>
public sealed record CameraInfo(string GroupId, string GroupName, string SourceId, CameraKind Kind)
{
    public string DisplayName => Kind == CameraKind.Infrared ? $"{GroupName} (infrared)" : GroupName;
    public override string ToString() => DisplayName;
}

/// <summary>One capture mode of a camera.</summary>
public sealed record CameraFormat(string Subtype, uint Width, uint Height, uint FpsNumerator, uint FpsDenominator)
{
    private static readonly string[] Raw = { "NV12", "YUY2", "RGB32", "ARGB32", "L8", "BGRA8" };

    public double Fps => FpsDenominator == 0 ? 0 : (double)FpsNumerator / FpsDenominator;

    /// <summary>Uncompressed formats reach the GPU untouched; MJPEG needs a CPU decode first.</summary>
    public bool Uncompressed => Raw.Contains(Subtype);

    public string Key => $"{Subtype}:{Width}x{Height}@{FpsNumerator}/{FpsDenominator}";

    public override string ToString() =>
        $"{Width}×{Height} · {Fps:0.#} fps · {Subtype}" + (Uncompressed ? "" : "  (needs CPU decode)");

    /// <summary>Lowest latency first: highest frame rate among raw formats, then the size closest to 1280×720.</summary>
    public static CameraFormat? Recommend(IEnumerable<CameraFormat> formats) =>
        formats.Where(f => f.Uncompressed && f.Width <= 1920)
            .OrderByDescending(f => Math.Round(f.Fps))
            .ThenBy(f => Math.Abs((long)f.Width * f.Height - 1280L * 720L))
            .FirstOrDefault()
        ?? formats.OrderByDescending(f => Math.Round(f.Fps)).FirstOrDefault();
}

public static class CameraCatalog
{
    /// <summary>Every colour and infrared camera stream Windows exposes.</summary>
    public static async Task<IReadOnlyList<CameraInfo>> ListAsync()
    {
        var result = new List<CameraInfo>();
        var groups = await MediaFrameSourceGroup.FindAllAsync();
        foreach (var group in groups)
        {
            foreach (var kind in new[] { MediaFrameSourceKind.Color, MediaFrameSourceKind.Infrared })
            {
                var infos = group.SourceInfos
                    .Where(i => i.SourceKind == kind &&
                                (i.MediaStreamType == MediaStreamType.VideoRecord || i.MediaStreamType == MediaStreamType.VideoPreview))
                    .ToList();
                if (infos.Count == 0) continue;
                var info = infos.FirstOrDefault(i => i.MediaStreamType == MediaStreamType.VideoRecord) ?? infos[0];
                result.Add(new CameraInfo(group.Id, group.DisplayName, info.Id,
                    kind == MediaFrameSourceKind.Color ? CameraKind.Color : CameraKind.Infrared));
            }
        }
        return result;
    }

    /// <summary>The capture modes of one camera stream (opened read-only, so it works even if another app uses the camera).</summary>
    public static async Task<IReadOnlyList<CameraFormat>> ListFormatsAsync(CameraInfo camera)
    {
        var group = await MediaFrameSourceGroup.FromIdAsync(camera.GroupId);
        if (group is null) return Array.Empty<CameraFormat>();
        using var capture = new MediaCapture();
        await capture.InitializeAsync(new MediaCaptureInitializationSettings
        {
            SourceGroup = group,
            SharingMode = MediaCaptureSharingMode.SharedReadOnly,
            MemoryPreference = MediaCaptureMemoryPreference.Cpu,
            StreamingCaptureMode = StreamingCaptureMode.Video,
        });
        if (!capture.FrameSources.TryGetValue(camera.SourceId, out var source)) return Array.Empty<CameraFormat>();
        return source.SupportedFormats
            .Where(f => f.VideoFormat is not null)
            .Select(f => new CameraFormat(
                Normalize(f.Subtype),
                f.VideoFormat.Width,
                f.VideoFormat.Height,
                f.FrameRate?.Numerator ?? 0,
                f.FrameRate?.Denominator ?? 1))
            .Distinct()
            .OrderByDescending(f => f.Uncompressed)
            .ThenByDescending(f => f.Width * f.Height)
            .ThenByDescending(f => f.Fps)
            .ToList();
    }

    internal static string Normalize(string subtype) => (subtype ?? "").Trim().ToUpperInvariant();
}

/// <summary>Raw camera bytes, their layout and the capture timestamp (QPC, 100-ns units).</summary>
public delegate void RawFrameHandler(ReadOnlySpan<byte> data, FrameLayout layout, long timestamp100ns);

/// <summary>
/// Real-time camera capture through Windows.Media.Capture: <c>MediaFrameReaderAcquisitionMode.Realtime</c>
/// drops frames the consumer has not taken (no queue, no added latency), frames stay in their native
/// NV12 / YUY2 / BGRA / Gray layout and are handed over without any CPU conversion.
/// </summary>
public sealed class CameraCapture : IAsyncDisposable
{
    private readonly ILog _log;
    private MediaCapture? _capture;
    private MediaFrameReader? _reader;
    private int _busy;
    private long _arrived;
    private long _withoutBitmap;
    private long _skippedBusy;
    private long _lastErrorLog;
    private string? _failureMessage;
    private Windows.Media.Devices.ExposurePriorityVideoControl? _restoreExposurePriority;

    public event RawFrameHandler? FrameArrived;
    public event Action<string>? Failed;

    private CameraCapture(ILog log) => _log = log;

    public string Description { get; private set; } = "";
    public bool CpuDecode { get; private set; }
    public bool Shared { get; private set; }
    public CameraFormat? ActiveFormat { get; private set; }
    public long FramesArrived => Interlocked.Read(ref _arrived);
    public long FramesWithoutBitmap => Interlocked.Read(ref _withoutBitmap);
    internal string? FailureMessage => Volatile.Read(ref _failureMessage);
    /// <summary>Frames Windows announced while the previous one was still being copied (dropped, newest wins).</summary>
    public long FramesSkippedBusy => Interlocked.Read(ref _skippedBusy);

    /// <summary>
    /// Opens the camera on a worker thread, whichever thread asks. Windows ties the camera object to
    /// the kind of thread that made it: a window's thread reaches it only through a stand-in, and
    /// taking the camera's notices off through that stand-in ended HandGI with an access violation
    /// every time the camera was changed. Made and closed on worker threads, it is reached directly.
    /// </summary>
    public static Task<CameraCapture> OpenAsync(CameraInfo camera, CameraFormat? format, bool shared, ILog log, CancellationToken token = default)
        => Task.Run(() => OpenCoreAsync(camera, format, shared, log, token), token);

    private static async Task<CameraCapture> OpenCoreAsync(CameraInfo camera, CameraFormat? format, bool shared, ILog log, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var group = await MediaFrameSourceGroup.FromIdAsync(camera.GroupId).AsTask(token).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The selected camera is no longer connected.");
        token.ThrowIfCancellationRequested();

        var result = new CameraCapture(log);
        try
        {
            var capture = new MediaCapture();
            result._capture = capture;
            try
            {
                await capture.InitializeAsync(Settings(group, shared)).AsTask(token).ConfigureAwait(false);
            }
            catch (UnauthorizedAccessException)
            {
                throw new InvalidOperationException(
                    "Windows blocked camera access. Open Settings → Privacy & security → Camera and allow camera access for desktop apps.");
            }
            catch (Exception ex) when (!shared && !token.IsCancellationRequested && ex is not OperationCanceledException)
            {
                log.Warn($"Exclusive camera access failed ({ex.Message}); retrying in shared read-only mode.");
                capture.Dispose();
                capture = new MediaCapture();
                result._capture = capture;
                await capture.InitializeAsync(Settings(group, shared: true)).AsTask(token).ConfigureAwait(false);
                shared = true;
            }
            token.ThrowIfCancellationRequested();

            if (!capture.FrameSources.TryGetValue(camera.SourceId, out var source))
            {
                throw new InvalidOperationException("The selected camera stream is not available.");
            }

            if (!shared && format is not null)
            {
                var match = source.SupportedFormats.FirstOrDefault(f =>
                    f.VideoFormat is not null &&
                    CameraCatalog.Normalize(f.Subtype) == format.Subtype &&
                    f.VideoFormat.Width == format.Width &&
                    f.VideoFormat.Height == format.Height &&
                    (f.FrameRate?.Numerator ?? 0) == format.FpsNumerator &&
                    (f.FrameRate?.Denominator ?? 1) == format.FpsDenominator);
                if (match is not null) await source.SetFormatAsync(match).AsTask(token).ConfigureAwait(false);
                else log.Warn($"Format {format} not offered any more; using the camera's current format.");
            }
            token.ThrowIfCancellationRequested();
            if (!shared) result.KeepFullFrameRate(source);

            var current = source.CurrentFormat;
            var active = new CameraFormat(
                CameraCatalog.Normalize(current.Subtype),
                current.VideoFormat?.Width ?? 0,
                current.VideoFormat?.Height ?? 0,
                current.FrameRate?.Numerator ?? 0,
                current.FrameRate?.Denominator ?? 1);
            bool decode = !active.Uncompressed;

            var reader = decode
                ? await capture.CreateFrameReaderAsync(source, MediaEncodingSubtypes.Nv12).AsTask(token).ConfigureAwait(false)
                : await capture.CreateFrameReaderAsync(source).AsTask(token).ConfigureAwait(false);
            result._reader = reader;
            token.ThrowIfCancellationRequested();
            reader.AcquisitionMode = MediaFrameReaderAcquisitionMode.Realtime;
            reader.FrameArrived += result.OnFrameArrived;
            capture.Failed += result.OnFailed;

            var status = await reader.StartAsync().AsTask(token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (status != MediaFrameReaderStartStatus.Success)
            {
                throw new InvalidOperationException($"The camera did not start ({status}).");
            }

            result.CpuDecode = decode;
            result.Shared = shared;
            result.ActiveFormat = active;
            result.Description = $"{camera.DisplayName} · {active.Width}×{active.Height} @ {active.Fps:0.#} fps · {active.Subtype}"
                                 + (decode ? " → NV12 (CPU decode)" : "")
                                 + (shared ? " · shared" : "");
            log.Info($"Camera started: {result.Description}");
            return result;
        }
        catch
        {
            // Every failure stage owns its native resources, including failed Initialize,
            // shared-mode retry, SetFormat, CreateFrameReader and StartAsync exceptions.
            try { await result.DisposeAsync().ConfigureAwait(false); }
            catch (Exception ex) { log.Warn($"Camera initialization cleanup: {ex.Message}"); }
            throw;
        }
    }

    private void OnFailed(MediaCapture sender, MediaCaptureFailedEventArgs args)
    {
        Volatile.Write(ref _failureMessage, args.Message);
        try { Failed?.Invoke(args.Message); }
        catch (Exception ex) { _log.Warn($"Camera failure handler: {ex.Message}"); }
    }

    private static MediaCaptureInitializationSettings Settings(MediaFrameSourceGroup group, bool shared) => new()
    {
        SourceGroup = group,
        SharingMode = shared ? MediaCaptureSharingMode.SharedReadOnly : MediaCaptureSharingMode.ExclusiveControl,
        MemoryPreference = MediaCaptureMemoryPreference.Cpu,
        StreamingCaptureMode = StreamingCaptureMode.Video,
    };

    /// <summary>
    /// In dim light most webcams lengthen the exposure and lower their frame rate ("exposure priority"):
    /// 30 fps becomes 20 fps or less, and every frame waits longer inside the camera. HandGI asks the camera
    /// to keep its full frame rate instead; it raises the gain (a slightly noisier picture, which the hand
    /// models tolerate well). The camera's own setting is restored when HandGI closes it.
    /// </summary>
    private void KeepFullFrameRate(MediaFrameSource source)
    {
        try
        {
            var control = source.Controller.VideoDeviceController.ExposurePriorityVideoControl;
            if (!control.Supported)
            {
                _log.Info("Exposure priority: this camera does not offer the setting, so in dim light it may still lower its frame rate (more light helps).");
                return;
            }
            if (!control.Enabled)
            {
                _log.Info("Exposure priority is already off: the camera keeps its full frame rate in dim light.");
                return;
            }
            control.Enabled = false;
            _restoreExposurePriority = control;
            _log.Info("Exposure priority turned off: the camera keeps its full frame rate in dim light instead of exposing longer (restored when HandGI closes the camera).");
        }
        catch (Exception ex)
        {
            _log.Warn($"Could not change the camera's exposure priority ({ex.Message}); in dim light it may lower its frame rate.");
        }
    }

    private unsafe void OnFrameArrived(MediaFrameReader sender, MediaFrameArrivedEventArgs args)
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1)
        {
            Interlocked.Increment(ref _skippedBusy);
            return;
        }
        try
        {
            using var frame = sender.TryAcquireLatestFrame();
            if (frame is null) return;
            var bitmap = frame.VideoMediaFrame?.SoftwareBitmap;
            if (bitmap is null)
            {
                Interlocked.Increment(ref _withoutBitmap);
                return;
            }

            using (bitmap)
            {
                PixelLayoutKind? kind = bitmap.BitmapPixelFormat switch
                {
                    BitmapPixelFormat.Nv12 => PixelLayoutKind.Nv12,
                    BitmapPixelFormat.Yuy2 => PixelLayoutKind.Yuy2,
                    BitmapPixelFormat.Bgra8 => PixelLayoutKind.Bgra8,
                    BitmapPixelFormat.Rgba8 => PixelLayoutKind.Rgba8,
                    BitmapPixelFormat.Gray8 => PixelLayoutKind.Gray8,
                    _ => null,
                };
                if (kind is null)
                {
                    LogRateLimited($"Unsupported camera pixel format {bitmap.BitmapPixelFormat}.");
                    return;
                }

                using var buffer = bitmap.LockBuffer(BitmapBufferAccessMode.Read);
                int planes = buffer.GetPlaneCount();
                var p0 = buffer.GetPlaneDescription(0);
                var p1 = planes > 1 ? buffer.GetPlaneDescription(1) : default;
                using var reference = buffer.CreateReference();
                var access = reference.As<IMemoryBufferByteAccess>();
                access.GetBuffer(out byte* data, out uint capacity);

                var layout = new FrameLayout(kind.Value, bitmap.PixelWidth, bitmap.PixelHeight, (int)capacity,
                    p0.StartIndex, p0.Stride, p1.StartIndex, p1.Stride);
                long timestamp = frame.SystemRelativeTime?.Ticks ?? QpcClock.Now100ns();
                Interlocked.Increment(ref _arrived);
                FrameArrived?.Invoke(new ReadOnlySpan<byte>(data, (int)capacity), layout, timestamp);
            }
        }
        catch (Exception ex)
        {
            LogRateLimited($"Camera frame error: {ex.Message}");
        }
        finally
        {
            Volatile.Write(ref _busy, 0);
        }
    }

    private void LogRateLimited(string message)
    {
        long now = Environment.TickCount64;
        if (now - Interlocked.Read(ref _lastErrorLog) < 5000) return;
        Interlocked.Exchange(ref _lastErrorLog, now);
        _log.Warn(message);
    }

    /// <summary>
    /// Closes the camera on a worker thread, whichever thread asks (see <see cref="OpenAsync"/>).
    /// A camera change asks from the window's thread; closing in place there ended HandGI.
    /// </summary>
    public ValueTask DisposeAsync()
    {
        var reader = Interlocked.Exchange(ref _reader, null);
        var capture = Interlocked.Exchange(ref _capture, null);
        return new ValueTask(Task.Run(() => CloseAsync(reader, capture)));
    }

    private async Task CloseAsync(MediaFrameReader? reader, MediaCapture? capture)
    {
        try
        {
            if (capture is not null)
            {
                // On its own: a notice that cannot be taken off must not keep the camera in use.
                try { capture.Failed -= OnFailed; }
                catch (Exception ex) { _log.Warn($"Camera close (failure notice): {ex.Message}"); }
            }
            if (reader is not null)
            {
                try
                {
                    reader.FrameArrived -= OnFrameArrived;
                    await reader.StopAsync().AsTask().ConfigureAwait(false);
                }
                catch
                {
                    // camera may already be gone or reader never started
                }
                reader.Dispose();
            }
        }
        finally
        {
            RestoreExposurePriority();
            capture?.Dispose();
        }
    }

    /// <summary>Gives the camera back the exposure-priority setting it had before HandGI opened it.</summary>
    private void RestoreExposurePriority()
    {
        var restore = _restoreExposurePriority;
        _restoreExposurePriority = null;
        if (restore is null) return;
        try
        {
            restore.Enabled = true;
        }
        catch
        {
            // camera may already be gone
        }
    }

    [ComImport]
    [Guid("5B0D3235-4DBA-4D44-865E-8F1D0E4FD04D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private unsafe interface IMemoryBufferByteAccess
    {
        void GetBuffer(out byte* buffer, out uint capacity);
    }
}
