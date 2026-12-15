// HandGI expert window (Angela López Mendoza · XAIHT), part of Tlachihuani. tlachihuani:trace-off (repaints and polls the engine every 15 ms; its actions are written to Tlachihuani.log through the HandGI log bridge)
using HandGI.Core.Audio;
using HandGI.Core.Capture;
using HandGI.Core.Engine;
using HandGI.Core.Gestures;
using HandGI.Core.Gpu;
using HandGI.Core.Util;

namespace HandGI.App;

/// <summary>
/// Everything HandGI's windows share: log, settings, the volume endpoint, the gesture profile, devices
/// and the engine. The HandGI service owns it; the windows only read and drive it.
/// </summary>
internal sealed partial class AppController
{
    public const int NoAdapter = int.MinValue;

    /// <param name="log">Inside Tlachihuani the log writes no file of its own: LogBridge sends every line to Tlachihuani.log.</param>
    public AppController(HandGiLog log) : this(log, new WindowGestureActions()) { }

    // Internal verification can constrain dispatch to a separately owned test app;
    // ordinary product construction always uses the production active-window path.
    internal AppController(HandGiLog log, WindowGestureActions windowActions)
    {
        WindowActions = windowActions ?? throw new ArgumentNullException(nameof(windowActions));
        Log = log;
        WindowActions.GrabTick += OnGrabTick;
        WindowActions.GrabEnded += message => Log.Info($"Window grab ended: {message}");
        Log.Info($"HandGI {Version} starting · {Environment.OSVersion} · {Environment.ProcessorCount} logical processors · .NET {Environment.Version}");
        Settings = AppSettings.Load(Log);
        Volume = new VolumeController(Log);
        Profile = LoadStartupProfile();
        GestureLibrary = new GestureLibrary();
        GestureLibrary.Changed += ConfigureGestures;
        ConfigureGestures();
    }

    public static string Version => System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(typeof(AppController).Assembly)?.InformationalVersion.Split('+')[0]
        ?? typeof(AppController).Assembly.GetName().Version?.ToString(3) ?? "0.1.0";

    public HandGiLog Log { get; }
    public AppSettings Settings { get; }
    public VolumeController Volume { get; }
    public GestureProfile Profile { get; private set; }
    public GestureEngine? Engine { get; private set; }
    public IReadOnlyList<GpuInfo> Gpus { get; private set; } = Array.Empty<GpuInfo>();
    public IReadOnlyList<CameraInfo> Cameras { get; private set; } = Array.Empty<CameraInfo>();
    public string? ModelProblem { get; private set; }
    public string PreviewDecision { get; private set; } = "";
    public bool IsClosed { get; private set; }

    public event Action? ProfileChanged;
    internal event Action<bool>? GestureBannerVisibilityChanged;

    internal void SetGestureBannerVisible(bool visible)
    {
        if (Settings.ShowGestureBanner == visible) return;
        Settings.ShowGestureBanner = visible;
        GestureBannerVisibilityChanged?.Invoke(visible);
        Settings.Save(Log);
    }

    /// <summary>Raised on whichever thread the engine changed state on.</summary>
    public event Action<EngineState, string>? EngineStateChanged;

    public void RefreshGpus()
    {
        try
        {
            Gpus = GpuCatalog.Enumerate();
        }
        catch (Exception ex)
        {
            Log.Error("GPU enumeration failed", ex);
            Gpus = Array.Empty<GpuInfo>();
        }
        foreach (var gpu in Gpus) Log.Info($"GPU [{gpu.DxgiIndex}] {gpu.Summary}: {gpu.CheckSupport().Reason}");
    }

    public async Task RefreshCamerasAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(IsClosed, this);
        try
        {
            var cameras = await CameraCatalog.ListAsync().WaitAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            ObjectDisposedException.ThrowIf(IsClosed, this);
            Cameras = cameras;
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not ObjectDisposedException)
        {
            Log.Error("Camera enumeration failed", ex);
            Cameras = Array.Empty<CameraInfo>();
        }
        Log.Info($"{Cameras.Count} camera stream(s): {string.Join(", ", Cameras.Select(c => c.DisplayName))}");
    }

    /// <summary>The adapter the next start will use, its display name and an explanation for the user.</summary>
    public (int Adapter, string Name, string Note) ResolveAdapter()
    {
        if (Settings.Adapter == OrtFactory.CpuAdapter)
            return (OrtFactory.CpuAdapter, "CPU (compatibility mode)", "Compatibility mode: the CPU does the work. It is slower and not GPU-exclusive.");

        if (Settings.Adapter >= 0)
        {
            var chosen = Gpus.FirstOrDefault(g => g.DxgiIndex == Settings.Adapter);
            if (chosen is not null)
            {
                var (ok, reason) = chosen.CheckSupport();
                return (chosen.DxgiIndex, chosen.Name, ok ? $"{reason}." : $"Not on HandGI's supported list ({reason}); used because you chose it.");
            }
        }

        var best = GpuCatalog.PickBest(Gpus);
        return best is null
            ? (NoAdapter, "", "No supported NVIDIA GPU (GTX 1060 or newer) was found. HandGI runs on the GPU; choose CPU compatibility mode to run anyway.")
            : (best.DxgiIndex, best.Name, $"Automatic: {best.CheckSupport().Reason}.");
    }

    /// <summary>Google's gesture networks, read and verified once (the Trainer needs them even before the camera starts).</summary>
    public MediaPipeGestureModel GestureModel => _gestureModel ??= ModelCatalog.LoadGestures();
    private MediaPipeGestureModel? _gestureModel;

    public bool EnsureEngine()
    {
        ObjectDisposedException.ThrowIf(IsClosed, this);
        if (Engine is not null) return true;
        try
        {
            var palm = ModelCatalog.LoadVerified(ModelCatalog.Palm);
            var hand = ModelCatalog.LoadVerified(ModelCatalog.Hand);
            var gestures = GestureModel;
            Log.Info($"Google's gestures ready: {gestures.Describe()}.");
            Engine = new GestureEngine(palm, hand, gestures, Volume, Log, Profile);
            Engine.Armed = Settings.StartArmed;
            Engine.SuppressActions = gestureSuspensions > 0;
            ConfigureSequenceSignReservations();
            Engine.StateChanged += (state, message) => EngineStateChanged?.Invoke(state, message);
            ModelProblem = null;
            return true;
        }
        catch (Exception ex)
        {
            ModelProblem = ex.Message;
            Log.Error("The hand models are not available", ex);
            return false;
        }
    }

    public CameraInfo? SavedCamera() =>
        Cameras.FirstOrDefault(c => c.GroupId == Settings.CameraGroupId && c.SourceId == Settings.CameraSourceId)
        ?? Cameras.FirstOrDefault(c => c.Kind == CameraKind.Color)
        ?? Cameras.FirstOrDefault();

    public async Task StartAsync(CameraInfo camera, CameraFormat? format, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ObjectDisposedException.ThrowIf(IsClosed, this);
        if (!EnsureEngine()) throw new InvalidOperationException(ModelProblem);
        var (adapter, name, note) = ResolveAdapter();
        if (adapter == NoAdapter) throw new InvalidOperationException(note);

        bool explicitWidth = Settings.PreviewWidth > 0;
        var (width, reason) = SchedulingPolicy.PreviewWidth(explicitWidth ? Settings.PreviewWidth : 960, Environment.ProcessorCount, explicitWidth);
        PreviewDecision = reason;
        Log.Info(reason);

        Settings.CameraGroupId = camera.GroupId;
        Settings.CameraSourceId = camera.SourceId;
        Settings.CameraFormatKey = format?.Key;
        Settings.Save(Log);

        await Engine!.StartAsync(camera, format, Settings.SharedCamera, new EngineOptions
        {
            DxgiIndex = adapter,
            DeviceName = name,
            AllowCpuFallback = Settings.AllowCpuFallback,
            Range = Settings.Range,
            PalmThreshold = Settings.PalmThreshold,
            PresenceThreshold = Settings.PresenceThreshold,
            Preview = Settings.Preview,
            PreviewMaxWidth = width,
            Mirror = Settings.Mirror,
            Scheduling = Settings.Scheduling,
        }, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        ObjectDisposedException.ThrowIf(IsClosed, this);
    }

    public Task StopAsync() => Engine?.StopAsync() ?? Task.CompletedTask;

    internal Task StopForCameraChangeAsync() => Engine?.StopAsync(preserveHandControl: true) ?? Task.CompletedTask;

    public void SetProfile(GestureProfile profile)
    {
        Profile = profile;
        ApplySignLocks(notify: false); // a sign an enabled gesture uses stays locked in the new profile too
        Engine?.SetProfile(profile);
        ProfileChanged?.Invoke();
    }

    /// <summary>Call after editing the current profile (classes, samples, weights, decision rules).</summary>
    public void ProfileEdited()
    {
        ApplySignLocks(notify: false); // a new taught replacement of a locked sign is locked with it
        Engine?.SetProfile(Profile);
        ProfileChanged?.Invoke();
    }

    public string SaveProfile(string? path = null)
        => SaveProfile(Profile, path);

    internal string SaveProfile(GestureProfile profile, string? path = null)
    {
        ObjectDisposedException.ThrowIf(IsClosed, this);
        path ??= profile.FilePath ?? Path.Combine(AppPaths.ProfilesDir, GestureProfile.SafeFileName(profile.Name) + ".handgi.json");
        profile.Save(path);
        Settings.LastProfile = path;
        Settings.Save(Log);
        Log.Info($"Profile saved: {path}");
        return path;
    }

    private GestureProfile LoadStartupProfile()
    {
        if (Settings.LastProfile is string path && File.Exists(path))
        {
            try
            {
                var profile = GestureProfile.Load(path);
                string mine = profile.MineCount == 0 ? "only Google's gestures"
                    : $"{profile.MineCount} of your own gestures with {profile.Samples.Count} examples, {(profile.IsTrained ? "learned" : "not learned yet")}";
                Log.Info($"Profile loaded: {path} ({mine})");
                if (profile.MigrationNote is not null) Log.Info(profile.MigrationNote);
                return profile;
            }
            catch (Exception ex)
            {
                Log.Warn($"The last profile could not be loaded ({ex.Message}); starting a new one.");
            }
        }
        return GestureProfile.CreateDefault();
    }

    public void Shutdown()
    {
        if (IsClosed) return;
        CloseGestureWindows();
        GestureLibrary.Changed -= ConfigureGestures;
        IsClosed = true;
        try
        {
            // The message loop is gone: stop on the thread pool so no continuation waits for it.
            Task.Run(StopAsync).Wait(TimeSpan.FromSeconds(6));
        }
        catch (Exception ex)
        {
            Log.Warn($"Stopping the engine: {ex.Message}");
        }
        if (LegacyImport.ShouldSaveOnShutdown(Settings, AppPaths.DataRoot)) Settings.Save(Log);
        Volume.Dispose();
        Log.Info("HandGI closed.");
        Log.Dispose();
    }
}
