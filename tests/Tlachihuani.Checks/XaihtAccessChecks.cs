// Tlachihuani — Angela López Mendoza · XAIHT
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Tlachihuani.RC;
using Tlachihuani.Tray;

internal static class XaihtAccessChecks
{
    private static void Require(bool value, string reason)
    { if (!value) throw new InvalidOperationException(reason); Console.WriteLine("PASS " + reason); }

    private sealed class Responses(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        { token.ThrowIfCancellationRequested(); return Task.FromResult(respond(request)); }
    }
    private static HttpResponseMessage Json(HttpStatusCode status, string json) => new(status)
    { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    internal static async Task Run()
    {
        foreach (var code in new[] { "rc_access_pending", "rc_access_revoked" })
        {
            using var denied = Json(HttpStatusCode.Forbidden, $$"""{"error":"{{code}}","message":"UNTRUSTED DISPLAY TEXT"}""");
            var reason = await XaihtLinkAccess.Rejection(denied, CancellationToken.None);
            Require(reason is not null && !reason.Message.Contains("UNTRUSTED"), code + " has actionable fixed wording");
            Require(reason!.RevokesLocalGrants == (code == "rc_access_revoked"), code == "rc_access_revoked"
                ? "Revoked website access withdraws local account grants"
                : "Pending website approval keeps the key's local account grants");
        }
        foreach (var body in new[] { "{}", "<html>Firewall</html>", "{\"error\":{}}", "{\"error\":\"unknown\"}", new string('x', 5000) })
        {
            using var response = Json(HttpStatusCode.Forbidden, body);
            Require(await XaihtLinkAccess.Rejection(response, CancellationToken.None) is null,
                "Unrecognized or malformed 403 cannot revoke local account grants");
        }
        using (var html = new HttpResponseMessage(HttpStatusCode.Forbidden)
            { Content = new StringContent("{\"error\":\"rc_access_revoked\"}", Encoding.UTF8, "text/html") })
            Require(await XaihtLinkAccess.Rejection(html, CancellationToken.None) is null, "Firewall HTML is not website approval policy");
        using (var unauthorized = Json(HttpStatusCode.Unauthorized, "{}"))
            Require(await XaihtLinkAccess.Rejection(unauthorized, CancellationToken.None) is { RevokesLocalGrants: true }, "Removed computer key is rejected");
        var profile = XaihtLinkOwner.Read(JsonNode.Parse("{\"email\":\"alice@xaiht.org\",\"name\":\"Alice\"}"));
        Require(profile?.Label(23) == "alice@xaiht.org (website user #23)", "Consent identifies verified account and immutable user ID");
        Require(XaihtLinkOwner.Read(JsonNode.Parse("{\"email\":\"alice\\nforged\",\"name\":42}")) is null,
            "Owner display rejects control characters and non-string fields");
        await Revocation(HttpStatusCode.Forbidden, "{\"error\":\"rc_access_revoked\"}");
        await Revocation(HttpStatusCode.Unauthorized, "{}");
    }

    private static async Task Revocation(HttpStatusCode denialStatus, string denial)
    {
        var binding = RcProtocol.Id(); var requestId = RcProtocol.Id(); var operationId = RcProtocol.Id();
        var settings = new XaihtLinkSettings("http://127.0.0.1:19401", "xrc_" + new string('a', 43));
        var revoked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var commandStarted = false; var polls = 0; var operationPolls = 0; string? revokedConnection = null;
        using var lifetime = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        Task<JsonObject> Native(JsonObject value, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            switch ((string?)value["op"])
            {
                case "xaiht-revoke-connection":
                    revokedConnection = (string?)value["connection_id"]; revoked.SetResult();
                    return Task.FromResult(new JsonObject { ["revoked"] = true });
                case "xaiht-command": commandStarted = true; break;
                case "xaiht-operation": operationPolls++; break;
                default: throw new InvalidOperationException("Unexpected native operation: " + value["op"]);
            }
            return Task.FromResult(new JsonObject { ["operation"] = new JsonObject { ["id"] = operationId, ["state"] = "running" } });
        }
        HttpResponseMessage Respond(HttpRequestMessage request)
        {
            if (request.Method == HttpMethod.Post) return Json(HttpStatusCode.OK, "{}");
            if (++polls > 1) return Json(denialStatus, denial);
            return Json(HttpStatusCode.OK, new JsonObject
            {
                ["computer"] = new JsonObject { ["id"] = 45, ["user_id"] = 23, ["name"] = "Alice desktop" },
                ["owner"] = new JsonObject { ["email"] = "alice@xaiht.org", ["name"] = "Alice" },
                ["commands"] = new JsonArray(new JsonObject { ["id"] = 10, ["delivery_id"] = RcProtocol.Id(),
                    ["payload"] = new JsonObject { ["request_id"] = requestId, ["operation"] = "conversation.submit", ["binding_id"] = binding } })
            }.ToJsonString());
        }
        var link = new XaihtLink(Native, () => settings, () => new HttpClient(new Responses(Respond)));
        var running = link.RunAsync(lifetime.Token);
        try
        {
            await revoked.Task.WaitAsync(lifetime.Token);
            Require(commandStarted, "Real XT relay admits a running command before access withdrawal");
            Require(revokedConnection == RcProtocol.Hash(settings.Server + "\n" + settings.Key), "Website rejection revokes only the exact local connection");
            Require(link.Identity is null && link.Owner is null && link.Status.State == "rejected", "Rejected connection clears stale identity and owner");
            await Task.Delay(100, lifetime.Token);
            Require(operationPolls == 0, "Access withdrawal stops the active command watcher");
        }
        finally { lifetime.Cancel(); await running; }
    }
}
