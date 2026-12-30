// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (repainted every few seconds; connecting and disconnecting are logged explicitly)
namespace Tlachihuani.Tray;

// Services → xaiht.org. Every person's account has its own card, light and buttons, so it is
// always plain that connecting one leaves the others connected.
internal sealed partial class ServicesForm
{
    private const int CardHeight = 88;
    private readonly XaihtLinks links;
    private LinkCard[] linkCards = [];

    // The cards exist from the start and only show or hide, so Windows scales them all together.
    private sealed class LinkCard
    {
        private readonly StudioButton accounts, disconnect;
        private readonly Label detail = Studio.Label("", Studio.Small, Studio.Muted);
        private readonly ServiceLine line;
        private string? owner;
        internal XaihtLink? Link { get; private set; }
        internal Control View { get; }
        internal string Name => line.Title.Text;
        internal bool CanChoose => Link is { Identity: not null, Status.State: "online" };

        internal LinkCard(ToolTip tips, Action<LinkCard> choose, Action<LinkCard> remove)
        {
            line = new("xaiht.org account", "Connecting…", tips);
            accounts = new("Accounts…"); disconnect = new("Disconnect", ButtonTone.Danger);
            foreach (var button in new[] { accounts, disconnect }) button.Width = Math.Max(button.Width, ButtonWidth);
            accounts.Click += (_, _) => choose(this); disconnect.Click += (_, _) => remove(this);
            var body = Studio.Grid([-1], [Inner, -1]);
            detail.TextAlign = ContentAlignment.TopLeft; detail.Padding = new Padding(20, 0, 8, 0);
            body.Controls.Add(line.Build(accounts, disconnect), 0, 0); body.Controls.Add(detail, 0, 1);
            View = new Panel { Dock = DockStyle.Top, Height = CardHeight + Gap, Padding = new Padding(0, 0, 0, Gap), Margin = Padding.Empty, Visible = false };
            View.Controls.Add(Section(body));
        }

        internal void Show(XaihtLink? link)
        {
            if (Link != link) { Link = link; owner = null; }
            View.Visible = link is not null;
            if (link is null) return;
            var s = link.Status;
            if (link.Owner is { } known) owner = known.Email ?? known.Name;
            var name = owner ?? NameOf(link);
            line.Title.Text = View.AccessibleName = name;
            accounts.AccessibleName = "Accounts for " + name; disconnect.AccessibleName = "Disconnect " + name;
            line.Show(s.State switch
            {
                "online" => (Mood.On, "Online" + (s.Computer is null ? "" : $"   ·   {s.Computer}")),
                "offline" => (Mood.Busy, "Offline   ·   retrying"),
                "rejected" => (Mood.Problem, "Access not accepted"),
                _ => (Mood.Busy, "Connecting…")
            });
            detail.Text = s.State != "online" ? s.Detail : $"Last contact {s.LastContact?.LocalDateTime:HH:mm:ss}"
                + (s.LastMessage is { } last ? $"   ·   {s.Received} messages, last at {last.LocalDateTime:HH:mm:ss}" : "");
            accounts.Enabled = CanChoose;
        }
    }

    internal static string NameOf(XaihtLink link) => link.Owner?.Email ?? link.Owner?.Name
        ?? (link.Identity is { } id ? $"Website user #{id.UserId}" : $"Computer key ending in {link.KeyHint}");

    // xaiht.org → Tlamatini-RC → Add a computer gives a key; Connect saves it here.
    private Control BuildLink()
    {
        var page = Studio.Grid([-1], [OneRow, Gap + 4, -1, 60]);
        var connect = Command("Connect…", ConnectLink, ButtonTone.Primary);
        connect.Width = Math.Max(connect.Width, ButtonWidth);
        page.Controls.Add(Section(linkLine.Build(connect)), 0, 0);
        linkCards = [.. Enumerable.Range(0, XaihtLinks.Maximum).Select(_ => new LinkCard(tips, ChooseAccounts, DisconnectLink))];
        var list = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, AutoScroll = true };
        // Of controls docked to the top, the last one added is the highest.
        foreach (var card in linkCards.Reverse()) list.Controls.Add(card.View);
        page.Controls.Add(list, 0, 2);
        var note = Studio.Label("Each person connects their own xaiht.org account, and all of them stay connected together. "
            + "Accounts… chooses which Tlamatini accounts that person may use. XT only asks xaiht.org over HTTPS; this computer opens no port, and prompts and answers are not written to the log.", Studio.Small, Studio.Muted);
        note.AutoEllipsis = false; note.Padding = new Padding(4, 6, 4, 0); note.TextAlign = ContentAlignment.TopLeft;
        page.Controls.Add(note, 0, 3);
        return page;
    }

    private void ChooseAccounts(LinkCard card)
    {
        if (card.Link is not { Identity: { } identity } link) return;
        using var dialog = new XaihtAccountsForm(this, identity, websiteOwner: link.Owner); dialog.ShowDialog(this);
    }

    private void ConnectLink()
    {
        var chosen = ServiceDialogs.RequestXaihtLink(this, XaihtLinkStore.DefaultServer);
        if (chosen is null) return;
        try { links.Add(chosen); }
        catch (Exception ex) when (XaihtLinkStore.Unreadable(ex))
        { ServiceDialogs.Notice(this, "xaiht.org link", "The key could not be saved: " + ex.Message); return; }
        TlachihuaniLog.Info("xaiht.org", $"Key saved for {chosen.Server} by the Windows user.");
        PaintLink();
    }

    private void DisconnectLink(LinkCard card)
    {
        if (card.Link is not { } link || !ServiceDialogs.Confirm(this, "Disconnect this account?", card.Name + Environment.NewLine
            + "This computer forgets its key and stops answering it. The other accounts stay connected.", "Disconnect")) return;
        try { links.Remove(link); }
        catch (Exception ex) when (XaihtLinkStore.Unreadable(ex))
        { ServiceDialogs.Notice(this, "xaiht.org link", "The key could not be removed: " + ex.Message); return; }
        TlachihuaniLog.Info("xaiht.org", "One xaiht.org account was disconnected by the Windows user; its key was removed.");
        PaintLink();
    }

    private void PaintLink()
    {
        var all = links.All;
        for (int i = 0; i < linkCards.Length; i++) linkCards[i].Show(i < all.Count ? all[i] : null);
        int online = all.Count(x => x.Status.State == "online");
        linkLine.Show(links.Problem is { } problem ? (Mood.Problem, problem)
            : all.Count == 0 ? (Mood.Off, "Not connected")
            : online == all.Count ? (Mood.On, online == 1 ? "1 account connected" : $"{online} accounts connected together")
            : (Mood.Busy, $"{online} of {all.Count} accounts connected"));
    }
}
