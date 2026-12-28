// Tlachihuani — Angela López Mendoza · XAIHT
using System.Text.Json;
using System.Text.Json.Nodes;
using Tlachihuani.RC;
using Tlachihuani.Windows;

namespace Tlachihuani.Tray;

internal sealed class XaihtAccountsForm : StudioForm
{
    private readonly XaihtIdentity identity;
    private readonly Func<JsonObject, CancellationToken, Task<JsonObject>> native;
    private readonly CancellationTokenSource closing = new();
    private readonly CheckedListBox accounts = new() { Dock = DockStyle.Fill, CheckOnClick = true,
        BorderStyle = BorderStyle.None, BackColor = Studio.Surface, ForeColor = Studio.Body,
        Font = Studio.Regular, AccessibleName = "Accounts allowed through xaiht.org", IntegralHeight = false };
    private readonly Label message = Studio.Label("Loading local accounts…", Studio.Small, Studio.Muted);
    private readonly StudioButton save, erase;
    private Choice[] closed = [];
    private sealed record Choice(string Id, string Label) { public override string ToString() => Label; }

    internal XaihtAccountsForm(Form owner, XaihtIdentity identity,
        Func<JsonObject, CancellationToken, Task<JsonObject>>? call = null, XaihtLinkOwner? websiteOwner = null)
        : base(owner.Icon, "Tlachihuani · Website accounts", "Tlachihuani   /   xaiht.org", "Choose remote accounts", new(700, 470), new(620, 430))
    {
        this.identity = identity; native = call ?? RcEndpoint.CallInstalledAsync;
        var layout = Studio.Grid([-1], [106, 10, -1, 10, 54]);
        var recipient = websiteOwner?.Label(identity.UserId) ?? $"website user #{identity.UserId}";
        var explanation = Studio.Label($"Allow {recipient} on {identity.Origin}, computer #{identity.ComputerId}, to chat with the accounts checked below. "
            + "The website carries prompts and answers over HTTPS; this connection is not end-to-end or post-quantum encrypted. Uncheck an account to revoke its access.", Studio.Small, Studio.Body);
        explanation.AutoEllipsis = false; explanation.TextAlign = ContentAlignment.TopLeft;
        layout.Controls.Add(explanation, 0, 0);
        layout.Controls.Add(Studio.Card(accounts, new Padding(10)), 0, 2);
        message.AutoEllipsis = false; message.TextAlign = ContentAlignment.TopLeft; layout.Controls.Add(message, 0, 4);
        BodyArea.Controls.Add(layout);
        save = Command("Save account access", () => _ = Save(), ButtonTone.Primary); save.Enabled = false;
        erase = Command("Erase old accounts…", () => _ = EraseClosed()); erase.Visible = false;
        Commands.Controls.Add(save); Commands.Controls.Add(erase); var cancel = Command("Close", Close); Commands.Controls.Add(cancel); CancelButton = cancel;
        Shown += async (_, _) => await LoadAccounts();
        FormClosed += (_, _) => closing.Cancel();
    }
    private JsonObject Request(string op) => new() { ["op"] = op, ["identity"] = JsonSerializer.SerializeToNode(identity, RcProtocol.Json) };
    private async Task<JsonObject> Call(JsonObject request)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(closing.Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(8));
        return await native(request, timeout.Token);
    }
    private async Task LoadAccounts()
    {
        try
        {
            var result = await Call(Request("xaiht-accounts"));
            if (closing.IsCancellationRequested) return;
            var approved = result["approved"]?.Deserialize<string[]>(RcProtocol.Json) ?? [];
            accounts.Items.Clear();
            // The account that can answer comes first; the ones nobody has open come last.
            var found = (result["accounts"]?.AsArray() ?? []).Select(item => (State: (string?)item?["application_state"],
                Choice: new Choice((string?)item?["id"] ?? "", $"{item?["display_name"]} · {item?["edition"]} · {item?["application_state"]}")))
                .OrderBy(x => x.State switch { "ready" => 0, "loading" => 1, _ => 2 }).ToArray();
            foreach (var (_, choice) in found) accounts.Items.Add(choice, approved.Contains(choice.Id, StringComparer.Ordinal));
            // Offered only while Tlamatini is open, so the account in use is known.
            closed = found.Any(x => x.State == "ready") ? [.. found.Where(x => x.State == "offline" && !approved.Contains(x.Choice.Id, StringComparer.Ordinal)).Select(x => x.Choice)] : [];
            erase.Visible = closed.Length > 0;
            message.Text = accounts.Items.Count == 0 ? "Start Tlamatini, sign in to the intended account and enable Remote-Controller there, then reopen this dialog."
                : "Only the checked accounts are available remotely. Tlamatini and Remote-Controller must remain running.";
            save.Enabled = true;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        { if (!closing.IsCancellationRequested) message.Text = "Unable to load accounts. Start Remote-Controller in XT first. " + ex.Message; }
    }
    private async Task EraseClosed()
    {
        var names = string.Join(Environment.NewLine, closed.GroupBy(x => x.Label, StringComparer.Ordinal).Select(g => g.Count() == 1 ? g.Key : $"{g.Key}   × {g.Count()}"));
        if (!ServiceDialogs.Confirm(this, closed.Length == 1 ? "Erase 1 old account?" : $"Erase {closed.Length} old accounts?",
            "This cannot be undone:" + Environment.NewLine + names + Environment.NewLine + Environment.NewLine
            + "Nobody has them open now. Their remote permissions, prompts, answers and schedules on this PC are erased too. "
            + "Your Tlamatini chats are not touched. If you still use one of them, press Cancel, open that Tlamatini and come back.", "Erase")) return;
        save.Enabled = erase.Enabled = false;
        try
        {
            var erased = await Call(new() { ["op"] = "erase-accounts", ["binding_ids"] = JsonSerializer.SerializeToNode(closed.Select(x => x.Id).ToArray(), RcProtocol.Json) });
            await LoadAccounts();
            if (!closing.IsCancellationRequested) { message.Text = $"Old accounts erased: {erased["erased"]}."; message.ForeColor = Studio.AccentHover; }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        { if (!closing.IsCancellationRequested) { message.Text = "The old accounts were not erased: " + ex.Message; message.ForeColor = Studio.Danger; } }
        finally { if (!closing.IsCancellationRequested) save.Enabled = erase.Enabled = true; }
    }
    private async Task Save()
    {
        save.Enabled = false; accounts.Enabled = false;
        try
        {
            var request = Request("xaiht-set-accounts");
            request["binding_ids"] = JsonSerializer.SerializeToNode(accounts.CheckedItems.Cast<Choice>().Select(x => x.Id).ToArray(), RcProtocol.Json);
            await Call(request);
            if (!closing.IsCancellationRequested) { message.Text = "Account access saved. Refresh the account list on your phone."; message.ForeColor = Studio.AccentHover; }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        { if (!closing.IsCancellationRequested) { message.Text = "Account access was not saved: " + ex.Message; message.ForeColor = Studio.Danger; } }
        finally { if (!closing.IsCancellationRequested) { save.Enabled = true; accounts.Enabled = true; } }
    }
    protected override void Dispose(bool disposing) { if (disposing) closing.Dispose(); base.Dispose(disposing); }
}
