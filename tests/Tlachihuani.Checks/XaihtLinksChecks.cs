// Tlachihuani — Angela López Mendoza · XAIHT
using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Tlachihuani.RC;
using Tlachihuani.Tray;

// Several people's xaiht.org accounts on one PC, with a simulated website and the real XT connections and key file.
internal static class XaihtLinksChecks
{
    private const string Server = "http://127.0.0.1:19402";
    private static void Require(bool value, string reason)
    { if (!value) throw new InvalidOperationException(reason); Console.WriteLine("PASS " + reason); }

    // Answers the first request at once and holds the next ones, as xaiht.org does.
    private sealed class Website : HttpMessageHandler
    {
        internal readonly ConcurrentDictionary<string, (long Computer, long User, string Email)> Keys = new();
        internal readonly ConcurrentDictionary<string, int> Dropped = new();
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var key = request.Headers.Authorization!.Parameter!;
            for (var left = request.RequestUri!.Query == "?wait=0" ? 0 : 250; ; left--)
            {
                if (!Keys.TryGetValue(key, out var owner)) return Json(HttpStatusCode.Unauthorized, "{}");
                if (left <= 0) return Json(HttpStatusCode.OK, new JsonObject
                {
                    ["computer"] = new JsonObject { ["id"] = owner.Computer, ["user_id"] = owner.User, ["name"] = "Shared PC" },
                    ["owner"] = new JsonObject { ["email"] = owner.Email }
                }.ToJsonString());
                try { await Task.Delay(100, token); }
                catch (OperationCanceledException) { Dropped.AddOrUpdate(key, 1, (_, n) => n + 1); throw; }
            }
        }
        private static HttpResponseMessage Json(HttpStatusCode status, string json) => new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }

    internal static async Task Run()
    {
        var before = Environment.GetEnvironmentVariable("TLACHIHUANI_USER_DIR");
        var folder = Directory.CreateTempSubdirectory("tlachihuani-links-").FullName;
        Environment.SetEnvironmentVariable("TLACHIHUANI_USER_DIR", folder);
        try { await Exercise(); }
        finally { Environment.SetEnvironmentVariable("TLACHIHUANI_USER_DIR", before); }
    }

    private static async Task Exercise()
    {
        static XaihtLinkSettings Key(char c) => new(Server, "xrc_" + new string(c, 43));
        XaihtLinkSettings alice = Key('a'), bob = Key('b'), newer = Key('n'), carol = Key('c');
        var website = new Website();
        website.Keys[alice.Key] = (1, 11, "alice@qa.example.test"); website.Keys[bob.Key] = (2, 22, "bob@qa.example.test");
        website.Keys[newer.Key] = (3, 11, "alice@qa.example.test"); website.Keys[carol.Key] = (4, 33, "carol@qa.example.test");
        var revoked = new ConcurrentQueue<string>();
        Task<JsonObject> Native(JsonObject value, CancellationToken token)
        { if ((string?)value["op"] == "xaiht-revoke-connection") revoked.Enqueue((string)value["connection_id"]!); return Task.FromResult(new JsonObject()); }
        XaihtLinks Pc() => new(Native, () => new HttpClient(website, disposeHandler: false));

        var links = Pc(); using var closing = new CancellationTokenSource(); var work = links.RunAsync(closing.Token);
        XaihtLink? Of(XaihtLinks pc, long user) => pc.All.FirstOrDefault(x => x.Identity?.UserId == user);
        bool Online(XaihtLinks pc, params long[] users) => pc.All.Count == users.Length && users.All(u => Of(pc, u)?.Status.State == "online");
        async Task Until(Func<bool> ready, string reason)
        {
            for (var i = 0; i < 100 && !ready(); i++) await Task.Delay(50);
            Require(ready(), reason);
        }
        links.Add(alice); await Until(() => Online(links, 11), "The first account connects");
        var first = Of(links, 11);
        links.Add(bob); await Until(() => Online(links, 11, 22), "The second account connects and the first one stays online");
        await Task.Delay(1500);
        Require(Online(links, 11, 22) && ReferenceEquals(first, Of(links, 11)) && !website.Dropped.ContainsKey(alice.Key), "Connecting the second account never interrupted the first");
        Require(XaihtLinkStore.Load().SequenceEqual([alice, bob]), "Both keys are saved");
        var file = File.ReadAllText(XaihtLinkStore.FilePath);
        Require(!file.Contains(alice.Key) && !file.Contains(bob.Key), "Saved keys are protected by Windows");

        var second = Of(links, 22);
        links.Add(newer); await Until(() => links.All.Count == 2 && Of(links, 11) is { } now && now != first && now.Status.State == "online", "A newer key of the same person replaces only that person's earlier key");
        Require(ReferenceEquals(second, Of(links, 22)) && XaihtLinkStore.Load().SequenceEqual([bob, newer]), "The other person's connection is the same one as before");

        website.Keys.TryRemove(bob.Key, out _);
        await Until(() => links.All.Any(x => x.Refused), "A key removed on the website is refused");
        Require(Of(links, 11)?.Status.State == "online" && revoked.SequenceEqual([RcProtocol.Hash(Server + "\n" + bob.Key)]), "Only the refused account loses its local permissions");
        links.Add(carol); await Until(() => Online(links, 11, 33), "The next account clears the refused key and joins the others");

        closing.Cancel(); await work.WaitAsync(TimeSpan.FromSeconds(5));
        Require(links.All.Count == 0, "Exiting XT ends every connection");
        links = Pc(); using var again = new CancellationTokenSource(); work = links.RunAsync(again.Token);
        await Until(() => Online(links, 11, 33), "Every account connects again when XT starts");
        links.Remove(Of(links, 33)!); await Until(() => Online(links, 11), "Disconnect removes only the chosen account");
        File.WriteAllText(XaihtLinkStore.FilePath, "{ damaged");
        links.Add(carol); await Until(() => Online(links, 11, 33), "A damaged key file does not lose the connected accounts");
        for (var c = 'p'; links.All.Count < XaihtLinks.Maximum; c++)
        { website.Keys[Key(c).Key] = (100 + c, 100 + c, c + "@qa.example.test"); var expected = links.All.Count + 1; links.Add(Key(c)); await Until(() => links.All.Count == expected, $"Account {expected} is added"); }
        var refused = false; try { links.Add(Key('z')); } catch (InvalidOperationException) { refused = true; }
        Require(refused && XaihtLinkStore.Load().Count == XaihtLinks.Maximum, "The limit refuses another account and keeps the saved ones");
        again.Cancel(); await work.WaitAsync(TimeSpan.FromSeconds(5));

        // XT 1.14.0 and earlier wrote one account, and reads the same fields of the new file.
        XaihtLinkStore.Save([alice]); var single = JsonNode.Parse(File.ReadAllText(XaihtLinkStore.FilePath))!.AsObject();
        Require(single.Select(x => x.Key).SequenceEqual(["server", "key", "version"]) && XaihtLinkStore.Load().SequenceEqual([alice]), "One account keeps the 1.14.0 file format");
        XaihtLinkStore.Save([alice, bob]); var two = JsonNode.Parse(File.ReadAllText(XaihtLinkStore.FilePath))!.AsObject(); two.Remove("others");
        File.WriteAllText(XaihtLinkStore.FilePath, two.ToJsonString());
        Require(XaihtLinkStore.Load().SequenceEqual([bob]), "An earlier XT still finds the newest account");
        XaihtLinkStore.Save([]); Require(!File.Exists(XaihtLinkStore.FilePath) && XaihtLinkStore.Load().Count == 0, "Disconnecting the last account deletes the file");
    }
}
