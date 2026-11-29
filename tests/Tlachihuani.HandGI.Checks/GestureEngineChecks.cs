// Tlachihuani — Angela López Mendoza · XAIHT
// Synthetic frames and transport only: these regressions never open a camera or audio endpoint.
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using HandGI.Core.Audio;
using HandGI.Core.Capture;
using HandGI.Core.Engine;
using HandGI.Core.Util;
using HandGI.Core.Vision;

internal static class GestureEngineChecks
{
    private static readonly ILog Log = new QuietLog();

    public static async Task Run()
    {
        CheckFrameOwnership();
        CheckInvalidInference();
        CheckAudioShutdown();
        await CheckCanceledStartup();
        await CheckHungWorkerOwnership();
        await CheckModelDownloads();
        Console.WriteLine("PASS Gesture engine: frame validation, inference clearing, audio shutdown, lifecycle cancellation/ownership and verified bounded downloads.");
    }

    private static void CheckFrameOwnership()
    {
        using var slot = new LatestFrameSlot();
        var layout = FrameLayout.Packed(PixelLayoutKind.Gray8, 2, 2);
        slot.Publish([1, 2, 3, 4], layout, 10);
        var first = slot.Take(0) ?? throw new Exception("First frame missing.");
        slot.Return(first);
        Throws<ArgumentException>(() => slot.Publish([9, 9, 9], layout, 20));
        Require(slot.Published == 1 && slot.Take(0) is null, "Truncated data must not reuse stale tail pixels.");
        slot.Publish([5, 6, 7, 8], layout, 30);
        Throws<ArgumentException>(() => slot.Publish([1], layout, 40));
        var pending = slot.Take(0) ?? throw new Exception("Invalid frame destroyed the pending valid frame.");
        Require(pending.Data.SequenceEqual(new byte[] { 5, 6, 7, 8 }) && pending.CameraTime100ns == 30,
            "A rejected frame must leave the latest complete frame unchanged.");
        slot.Return(pending);
        Throws<ArgumentException>(() => slot.Publish([], layout with { ByteLength = GestureEngine.MaxFrameBytes + 1 }, 50));
        Throws<ArgumentException>(() => slot.Publish([1, 2, 3, 4], layout with { Stride0 = 3 }, 60));
        slot.Publish([1, 1, 1, 1], layout, 70);
        slot.Publish([2, 2, 2, 2], layout, 80);
        var newest = slot.Take(0) ?? throw new Exception("Newest frame missing.");
        Require(newest.Data.All(b => b == 2) && slot.Replaced == 1, "The newest complete frame must win.");
        slot.Dispose();
        slot.Return(newest);
        slot.Wake();
        Require(slot.Take(0) is null, "Shutdown must tolerate a late consumer wake/take.");
        Console.WriteLine("PASS Complete frames survive malformed input; newest-frame ownership and shutdown remain safe.");
    }

    private static void CheckInvalidInference()
    {
        Require(!HandTracker.AcceptPresence(float.NaN, .5f) && !HandTracker.AcceptPresence(float.PositiveInfinity, .5f),
            "Non-finite presence must never be accepted as a detected hand.");
        Require(!HandTracker.AcceptPresence(1.5f, .5f) && HandTracker.AcceptPresence(.75f, .5f), "Presence must be a valid probability.");
        Require(!HandTracker.Finite([1f, float.NaN]) && !HandTracker.Finite([float.NegativeInfinity]) && HandTracker.Finite([1f, 2f]),
            "Malformed landmark/classifier output must be rejected.");
        var observation = new HandObservation { HasHand = true };
        foreach (var values in new[] { observation.Landmarks, observation.GestureInput, observation.Ready, observation.Own, observation.Embedding })
            Array.Fill(values, .8f);
        observation.Clear();
        Require(!observation.HasHand && new[] { observation.Landmarks, observation.GestureInput, observation.Ready, observation.Own, observation.Embedding }
            .All(a => a.All(v => v == 0)), "No-hand reports must not contain the last hand's coordinates or classifier scores.");
        Console.WriteLine("PASS Non-finite inference is rejected and no-hand reports clear previous observations.");
    }

    private static void CheckAudioShutdown()
    {
        using var audio = new VolumeController(Log, startWorker: false);
        Throws<ArgumentOutOfRangeException>(() => audio.SetLevel(float.NaN));
        Throws<ArgumentOutOfRangeException>(() => audio.SetLevel(float.PositiveInfinity));
        Parallel.Invoke(() => { for (int i = 0; i < 2000; i++) audio.SetLevel(.4f); },
            () => { for (int i = 0; i < 2000; i++) audio.ToggleMute(); }, audio.Dispose);
        audio.Dispose();
        audio.SetLevel(.5f);
        audio.ToggleMute();
        Console.WriteLine("PASS Audio enqueue/close races and repeated disposal do not escape into gesture processing (no endpoint opened).");
    }

    private static GestureEngine Engine() => new([], [], null!, new FakeVolume(), Log);

    private static async Task CheckCanceledStartup()
    {
        await using var engine = Engine();
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var camera = new CameraInfo("synthetic-never-open", "Synthetic", "none", CameraKind.Color);
        await ThrowsAsync<OperationCanceledException>(() => engine.StartAsync(camera, null, false, new EngineOptions(), canceled.Token));
        await ThrowsAsync<OperationCanceledException>(() => CameraCapture.OpenAsync(camera, null, false, Log, canceled.Token));

        // Hold the lifecycle gate to model an in-flight native close. Stop arrives after Start is
        // queued; startup must cancel before model allocation or any WinRT camera API is reached.
        var gate = (SemaphoreSlim)Field(engine, "_lifecycle")!;
        await gate.WaitAsync();
        engine.Armed = true;
        var start = engine.StartAsync(camera, null, false, new EngineOptions());
        var stop = engine.StopAsync();
        Require(!engine.Armed, "Stop must disarm synchronously before waiting for native work.");
        gate.Release();
        await ThrowsAsync<OperationCanceledException>(() => start);
        await stop;
        Require(!engine.IsRunning && !engine.Armed, "A canceled start must not launch or re-arm a camera afterward.");

        engine.Armed = true;
        Invoke(engine, "OnCameraFailed", "synthetic camera disconnection");
        Require(engine.State == EngineState.Faulted && !engine.Armed, "A camera failure must disarm and fault the pipeline.");
        Invoke(engine, "SetState", EngineState.Running, "late GPU preparation");
        Require(engine.State == EngineState.Faulted, "Late GPU preparation must not hide a camera failure.");
        Console.WriteLine("PASS Canceled and stop-superseded startup never reaches camera access; camera faults cannot re-arm or become Running.");
    }

    private static async Task CheckHungWorkerOwnership()
    {
        await using var engine = Engine();
        using var release = new ManualResetEventSlim();
        var worker = new Thread(() => release.Wait()) { IsBackground = true, Name = "HandGI synthetic blocked worker" };
        worker.Start();
        SetField(engine, "_thread", worker);
        engine.Armed = true;
        try
        {
            await ThrowsAsync<TimeoutException>(() => engine.StopAsync());
            Require(!engine.Armed && engine.IsRunning && ReferenceEquals(Field(engine, "_thread"), worker),
                "Timed-out shutdown must retain the live worker instead of replacing its resources on restart.");
            Require(engine.State == EngineState.Faulted, "A blocked worker must be reported as a fault.");
        }
        finally
        {
            release.Set();
            await engine.StopAsync();
        }
        Require(!engine.IsRunning, "An exited retained worker must remain recoverable by a subsequent stop.");
        Console.WriteLine("PASS Five-second blocked-worker shutdown preserves ownership and later cleanup succeeds.");
    }

    private static async Task CheckModelDownloads()
    {
        string root = Path.Combine(AppContext.BaseDirectory, "gesture-engine-checks", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            byte[] data = [10, 20, 30, 40];
            var model = new ModelFile("Synthetic", "model.onnx", data.Length, Convert.ToHexString(SHA256.HashData(data)), "https://unit.invalid/model", "test");
            string target = Path.Combine(root, model.FileName);
            using var valid = Client(data);
            await Task.WhenAll(ModelCatalog.DownloadAsync(model, target, valid, null, default), ModelCatalog.DownloadAsync(model, target, valid, null, default));
            Require(File.ReadAllBytes(target).SequenceEqual(data), "Concurrent downloads must publish the exact verified model.");
            foreach (var malformed in new[] { new byte[] { 10, 20 }, new byte[] { 10, 20, 30, 40, 50 }, new byte[] { 99, 99, 99, 99 } })
            {
                using var http = Client(malformed);
                await ThrowsAsync<InvalidDataException>(() => ModelCatalog.DownloadAsync(model, target, http, null, default));
                Require(File.ReadAllBytes(target).SequenceEqual(data), "A rejected download must preserve a previously verified model.");
            }
            using var canceled = new CancellationTokenSource();
            canceled.Cancel();
            await ThrowsAsync<OperationCanceledException>(() => ModelCatalog.DownloadAsync(model, target, valid, null, canceled.Token));
            using var duringTransfer = new CancellationTokenSource();
            await ThrowsAsync<OperationCanceledException>(() => ModelCatalog.DownloadAsync(model, target, valid,
                new InlineProgress(() => duringTransfer.Cancel()), duringTransfer.Token));
            Require(File.ReadAllBytes(target).SequenceEqual(data), "Cancellation during transfer must preserve the existing model.");
            using var excessive = Client(new byte[512]);
            await ThrowsAsync<InvalidDataException>(() => ModelCatalog.DownloadAsync(model, Path.Combine(root, "rejected.onnx"), excessive, null, default));
            Require(Directory.GetFiles(root).Length == 1 && !Directory.EnumerateFiles(root, "*.partial").Any(),
                "Canceled, oversized and rejected downloads must not leave scratch files or partial models.");
            Console.WriteLine("PASS Bounded model transport: complete, concurrent, truncated, oversized, wrong hash and canceled downloads; no profile scratch files.");
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    private static HttpClient Client(byte[] data) => new(new MemoryHandler(data));
    private sealed class InlineProgress(Action report) : IProgress<(long Done, long Total)>
    {
        public void Report((long Done, long Total) value) => report();
    }
    private sealed class MemoryHandler(byte[] data) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new UnknownLengthContent(data) });
        }
    }
    private sealed class UnknownLengthContent(byte[] data) : HttpContent
    {
        protected override bool TryComputeLength(out long length) { length = 0; return false; }
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => stream.WriteAsync(data).AsTask();
        protected override Task<Stream> CreateContentReadStreamAsync() => Task.FromResult<Stream>(new MemoryStream(data, writable: false));
    }
    private sealed class FakeVolume : IVolumeSink
    {
        public float Level => .5f;
        public bool Muted => false;
        public void SetLevel(float value) => throw new Exception("Synthetic lifecycle checks must never change audio.");
        public void ToggleMute() => throw new Exception("Synthetic lifecycle checks must never change audio.");
        public event Action<float, bool>? Changed { add { } remove { } }
    }
    private sealed class QuietLog : ILog { public void Write(LogLevel level, string message) { } }
    private static object? Field(object instance, string name) => instance.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(instance);
    private static void SetField(object instance, string name, object value) => instance.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(instance, value);
    private static void Invoke(object instance, string name, params object[] args) => instance.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(instance, args);
    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Throws<T>(Action action) where T : Exception
    {
        try { action(); } catch (T) { return; }
        throw new Exception($"Expected {typeof(T).Name}.");
    }
    private static async Task ThrowsAsync<T>(Func<Task> action) where T : Exception
    {
        try { await action(); } catch (T) { return; }
        throw new Exception($"Expected {typeof(T).Name}.");
    }
}
