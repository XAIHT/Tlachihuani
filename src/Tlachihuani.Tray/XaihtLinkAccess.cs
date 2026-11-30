// Tlachihuani — Angela López Mendoza · XAIHT
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Tlachihuani.Tray;

// Identity remains the immutable website user ID. These verified website
// profile fields are display-only and never participate in authorization.
internal sealed record XaihtLinkOwner(string? Email, string? Name)
{
    internal static XaihtLinkOwner? Read(JsonNode? node)
    {
        if (node is not JsonObject owner) return null;
        static string? Field(JsonNode? value, int limit) => value is JsonValue scalar
            && scalar.TryGetValue<string>(out var text) && !string.IsNullOrWhiteSpace(text)
            && text.Length <= limit && !text.Any(char.IsControl) ? text : null;
        var email = Field(owner["email"], 320);
        var name = Field(owner["name"], 160);
        return email is null && name is null ? null : new(email, name);
    }
    internal string Label(long userId) => Email is { } email
        ? $"{email} (website user #{userId})" : $"website user #{userId}";
}

// RevokesLocalGrants: the key can never be accepted again (removed computer or
// revoked authorization), so XT withdraws this connection's local account grants.
// Waiting for approval is not a withdrawal: the same key resumes once approved.
internal sealed record XaihtLinkRejection(string Message, bool RevokesLocalGrants);

internal static class XaihtLinkAccess
{
    // A proxy/WAF may also answer 403. Only the website's closed error codes
    // establish access rejection; arbitrary HTML/body text is never displayed.
    internal static async Task<XaihtLinkRejection?> Rejection(HttpResponseMessage response, CancellationToken token)
    {
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            return new("xaiht.org did not accept this computer's key. Create a new computer key and connect again.", true);
        if (response.StatusCode != HttpStatusCode.Forbidden
            || response.Content.Headers.ContentType?.MediaType != "application/json") return null;
        try
        {
            var node = JsonNode.Parse(await XaihtCommands.ReadBounded(response.Content, 4096, token));
            var code = node is JsonObject body && body["error"] is JsonValue value
                && value.TryGetValue<string>(out var text) ? text : null;
            return code switch
            {
                "rc_access_pending" => new("This Google account is waiting for Tlamatini-RC approval. Ask the website administrator to approve access; this computer key and its local account approvals are kept.", false),
                "rc_access_revoked" => new("Remote access for this computer has been revoked. Sign in to xaiht.org to review account approval and create a new computer key, then reconnect and approve local accounts again.", true),
                _ => null
            };
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException) { return null; }
    }
}
