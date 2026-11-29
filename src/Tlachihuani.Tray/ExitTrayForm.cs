// Tlachihuani — Angela López Mendoza · XAIHT
namespace Tlachihuani.Tray;

internal sealed class ExitTrayForm : StudioForm
{
    internal ExitTrayForm(Icon? icon)
        : base(icon, "Tlachihuani · Exit Tray", "Tlachihuani   /   Background activity",
            "What should keep running?", new(720, 460), new(660, 460))
    {
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        var content = Studio.Grid([-1], [52, -1, 12, -1]);
        var intro = Studio.Label("XT has background monitoring and remote connections. Choose what happens to all Tlachihuani activity.");
        intro.AutoEllipsis = false;
        content.Controls.Add(intro, 0, 0);
        Control Option(string title, string explanation)
        {
            var rows = Studio.Grid([-1], [28, -1]);
            rows.Controls.Add(Studio.Label(title, Studio.Strong, Studio.Text), 0, 0);
            var detail = Studio.Label(explanation, Studio.Small);
            detail.AutoEllipsis = false;
            rows.Controls.Add(detail, 0, 1);
            return Studio.Card(rows, new Padding(12, 5, 12, 8));
        }
        content.Controls.Add(Option("Hide XT and keep running",
            "Remove only the XT icon and its overview. Services, downloads, flows, HandGI and remote connections continue. Open the Start or Desktop shortcut to restore XT."), 0, 1);
        content.Controls.Add(Option("End everything and exit",
            "Stop all Tlachihuani services and end any that do not stop, plus their owned workers, Flow Pills, HandGI and XT background activity. Active work is interrupted; files and configuration are retained."), 0, 3);
        BodyArea.Controls.Add(content);
        StudioButton Choice(string text, DialogResult result, ButtonTone tone)
        {
            var button = new StudioButton(text, tone) { DialogResult = result };
            // Leave room for GDI text rounding at 96 DPI as well as the scaled desktop font.
            button.Width += 16;
            Commands.Controls.Add(button);
            return button;
        }
        var cancel = Choice("Cancel", DialogResult.Cancel, ButtonTone.Secondary);
        Choice("Hide XT and keep running", DialogResult.Yes, ButtonTone.Primary);
        Choice("End everything and exit", DialogResult.No, ButtonTone.Danger);
        AcceptButton = CancelButton = cancel;
        ActiveControl = cancel;
        // Three explicit actions need the whole footer, including at the minimum width.
        FooterNote.Visible = false;
        var footer = (TableLayoutPanel)Commands.Parent!;
        footer.ColumnStyles[0].SizeType = SizeType.Absolute;
        footer.ColumnStyles[0].Width = 0;
    }
}
