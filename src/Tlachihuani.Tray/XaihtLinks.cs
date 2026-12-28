// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (computer keys pass through here; explicit connection logging remains)
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Tlachihuani.RC;

namespace Tlachihuani.Tray;

internal static class XaihtLinkStore
{
    private static readonly byte[] entropy = Encoding.UTF8.GetBytes("XAIHT.Tlachihuani.XaihtLink.v1");
    internal static string FilePath => Path.Combine(TlachihuaniLog.Folder, "xaiht-link.json");
    internal const string DefaultServer = "https://xaiht.org";

    // Every key is protected with Windows DPAPI for the current user; only this
    // Windows account on this computer can read it back. The newest account stays
    // in the fields XT 1.14.0 and earlier read, so going back to one still connects it.
    internal static void Save(IReadOnlyList<XaihtLinkSettings> links)
    {
        if (links.Count == 0) { if (File.Exists(FilePath)) File.Delete(FilePath); return; }
        static JsonObject Entry(XaihtLinkSettings link) => new() { ["server"] = link.Server,
            ["key"] = Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(link.Key), entropy, DataProtectionScope.CurrentUser)) };
        var json = Entry(links[^1]);
        json["version"] = 1;
        if (links.Count > 1) json["others"] = new JsonArray([.. links.SkipLast(1).Select(Entry)]);
        Directory.CreateDirectory(TlachihuaniLog.Folder);
        var temporary = FilePath + ".tmp";
        File.WriteAllText(temporary, json.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
        File.Move(temporary, FilePath, overwrite: true);
    }

    // Oldest first.
    internal static IReadOnlyList<XaihtLinkSettings> Load()
    {
        if (!File.Exists(FilePath) || new FileInfo(FilePath).Length > 65536) return [];
        static XaihtLinkSettings Entry(JsonNode? node)
        {
            var json = node as JsonObject ?? throw new InvalidDataException("xaiht-link.json has an invalid account.");
            var key = Convert.FromBase64String((string?)json["key"] ?? throw new InvalidDataException("xaiht-link.json has no key."));
            return new(NormalizeServer((string?)json["server"] ?? DefaultServer) ?? throw new InvalidDataException("xaiht-link.json has an invalid website."),
                Encoding.UTF8.GetString(ProtectedData.Unprotect(key, entropy, DataProtectionScope.CurrentUser)));
        }
        var file = JsonNode.Parse(File.ReadAllText(FilePath));
        return [.. (file?["others"] as JsonArray ?? []).Select(Entry), Entry(file)];
    }

    // Damaged can never be read again; an ordinary file error may pass by itself.
    internal static bool Damaged(Exception ex) => ex is JsonException or FormatException or InvalidDataException or InvalidOperationException or CryptographicException;
    internal static bool Unreadable(Exception ex) => Damaged(ex) || ex is IOException or UnauthorizedAccessException;

    // https only; plain http is accepted for this computer itself, for tests.
    internal static string? NormalizeServer(string? value)
    {
        if (!Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var uri) || uri.UserInfo.Length > 0) return null;
        if (uri.Scheme != Uri.UriSchemeHttps && !(uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)) return null;
        if (uri.AbsolutePath != "/" || uri.Query.Length > 0 || uri.Fragment.Length > 0) return null;
        return uri.GetLeftPart(UriPartial.Authority);
    }

    internal static bool LooksLikeKey(string? key) => key is { Length: >= 40 and <= 200 } && key.StartsWith("xrc_", StringComparison.Ordinal)
        && key.Skip(4).All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
}

// Every person who uses this PC through xaiht.org has their own Google account and
// their own computer key. XT keeps one connection for each of them, all at the same
// time: adding an account never disconnects another person's. Only a newer key for
// the same website user takes the place of the earlier one.
internal sealed class XaihtLinks
{
    internal static XaihtLinks Shared { get; } = new();
    internal const int Maximum = 8;

    private sealed record Running(XaihtLinkSettings Settings, XaihtLink Link, CancellationTokenSource Stop, Task Work);
    private readonly object gate = new();
    private readonly List<Running> running = [];
    private readonly List<Running> ended = [];
    private readonly SemaphoreSlim wake = new(0, 1);
    private readonly Func<IReadOnlyList<XaihtLinkSettings>> load;
    private readonly Action<IReadOnlyList<XaihtLinkSettings>> save;
    private readonly Func<JsonObject, CancellationToken, Task<JsonObject>>? native;
    private readonly Func<HttpClient>? client;
    private int started;

    internal XaihtLinks(Func<JsonObject, CancellationToken, Task<JsonObject>>? call = null, Func<HttpClient>? clientFactory = null,
        Func<IReadOnlyList<XaihtLinkSettings>>? load = null, Action<IReadOnlyList<XaihtLinkSettings>>? save = null)
    { native = call; client = clientFactory; this.load = load ?? XaihtLinkStore.Load; this.save = save ?? XaihtLinkStore.Save; }

    // The accounts in the order they were added.
    internal IReadOnlyList<XaihtLink> All { get { lock (gate) return [.. running.Select(x => x.Link)]; } }
    internal string? Problem { get; private set; }

    internal async Task RunAsync(CancellationToken closing)
    {
        try
        {
            while (true)
            {
                Follow(closing);
                await wake.WaitAsync(closing);
            }
        }
        catch (OperationCanceledException) when (closing.IsCancellationRequested) { }
        finally
        {
            Running[] all;
            lock (gate) { all = [.. running, .. ended]; running.Clear(); ended.Clear(); }
            foreach (var item in all) item.Stop.Cancel();
            try { await Task.WhenAll(all.Select(x => x.Work)); }
            finally { foreach (var item in all) item.Stop.Dispose(); }
        }
    }

    // Starts what was added and stops what was removed; every other connection goes on undisturbed.
    private void Follow(CancellationToken closing)
    {
        Running[] gone;
        lock (gate)
        {
            IReadOnlyList<XaihtLinkSettings> saved;
            try { saved = load(); Problem = null; }
            catch (Exception ex) when (XaihtLinkStore.Unreadable(ex))
            {
                Problem = "The saved xaiht.org keys could not be read. Connect again.";
                TlachihuaniLog.Error("xaiht.org", Problem);
                return;
            }
            gone = [.. running.Where(x => !saved.Contains(x.Settings))];
            running.RemoveAll(gone.Contains); ended.AddRange(gone);
            foreach (var settings in saved.Where(x => running.All(r => r.Settings != x)).ToArray())
            {
                var stop = CancellationTokenSource.CreateLinkedTokenSource(closing);
                var link = new XaihtLink(native, () => settings, client, ++started, Identified);
                running.Add(new(settings, link, stop, Task.Run(() => link.RunAsync(stop.Token), CancellationToken.None)));
            }
        }
        foreach (var item in gone) item.Stop.Cancel();
    }

    private void Wake() { try { wake.Release(); } catch (SemaphoreFullException) { } }   // already awake

    // Keys xaiht.org refused for good leave as soon as a new one arrives. The same key again only retries it.
    internal void Add(XaihtLinkSettings added)
    {
        lock (gate)
        {
            List<XaihtLinkSettings> saved;
            try { saved = [.. load()]; }
            catch (Exception ex) when (XaihtLinkStore.Damaged(ex)) { saved = [.. running.Select(x => x.Settings)]; }
            saved.RemoveAll(x => x == added || running.Any(r => r.Settings == x && r.Link.Refused));
            if (saved.Count >= Maximum) throw new InvalidOperationException($"XT keeps up to {Maximum} xaiht.org accounts. Disconnect one of them first.");
            saved.Add(added); save(saved);
            running.FirstOrDefault(x => x.Settings == added)?.Link.Reconfigure();
        }
        Wake();
    }

    internal void Remove(XaihtLink link)
    {
        lock (gate) if (running.FirstOrDefault(x => x.Link == link) is { } item) save([.. load().Where(x => x != item.Settings)]);
        Wake();
    }

    // xaiht.org has just said whose key this is. Two keys of one website user are the same
    // connection made twice; the newer one stays, whichever of them answers first.
    private void Identified(XaihtLink link)
    {
        lock (gate)
        {
            if (link.Identity is not { } owner) return;
            var same = running.Where(x => x.Link.Identity is { } other && other.Origin == owner.Origin && other.UserId == owner.UserId).ToArray();
            if (same.Length < 2) return;
            try { save([.. load().Where(x => same.SkipLast(1).All(old => old.Settings != x))]); }
            catch (Exception ex) when (XaihtLinkStore.Unreadable(ex))
            { TlachihuaniLog.Warn("xaiht.org", "The earlier key of the same website user could not be removed: " + ex.Message); return; }
        }
        TlachihuaniLog.Info("xaiht.org", "A newer computer key of the same website user replaced the earlier one. Other accounts stay connected.");
        Wake();
    }
}
