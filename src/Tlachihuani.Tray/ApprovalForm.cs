// Tlachihuani — Angela López Mendoza · XAIHT
using Tlachihuani.Contracts;
using Tlachihuani.Windows;

namespace Tlachihuani.Tray;

// "Tlamatini asks for this": the only place where something that needs the person's permission is
// approved (docs/controller-door.md). It stays above the other windows, starts on No, and closes by
// itself when Tlamatini stops waiting for the answer. HandGI, Flow Pills and XT share it.
internal sealed class ApprovalForm : StudioForm
{
    private readonly TaskCompletionSource<bool> answer = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly System.Windows.Forms.Timer waiting = new() { Interval = 500 };
    private readonly StudioButton yes;
    private readonly long shown = Environment.TickCount64;

    private ApprovalForm(Icon? icon, AbilityQuestion question, Func<bool> stillWanted)
        : base(icon, "Tlachihuani · Tlamatini", question.Language == "es" ? "Tlachihuani   /   Tlamatini pide permiso" : "Tlachihuani   /   Tlamatini asks for permission",
            question.Language == "es" ? "¿Lo permites?" : "Do you allow this?", new Size(600, 330), new Size(520, 300))
    {
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = true;
        TopMost = true;
        var layout = Studio.Grid([-1], [58, 8, -1]);
        var what = Studio.Label(question.Title, Studio.Strong, Studio.Text);
        what.AutoEllipsis = false; what.UseMnemonic = false;
        var why = Studio.Label(question.Text, Studio.Regular, Studio.Body);
        why.AutoEllipsis = false; why.UseMnemonic = false; why.TextAlign = ContentAlignment.TopLeft;
        layout.Controls.Add(what, 0, 0);
        layout.Controls.Add(why, 0, 2);
        BodyArea.Controls.Add(layout);
        var no = Command(question.No, () => Finish(false));
        yes = Command(question.Yes, () => Finish(true), question.Permanent ? ButtonTone.Danger : ButtonTone.Primary);
        Commands.Controls.Add(no);
        Commands.Controls.Add(yes);
        CancelButton = no;
        AcceptButton = no;      // Enter never approves
        ActiveControl = no;
        yes.Enabled = false;    // a key or click meant for another window does not approve either
        waiting.Tick += (_, _) =>
        {
            if (!yes.Enabled && Environment.TickCount64 - shown > 700) yes.Enabled = true;
            if (stillWanted()) return;
            TraceLog.I("Tlamatini stopped waiting; the question closed without an answer");
            Finish(false);
        };
        FormClosed += (_, _) => { waiting.Stop(); answer.TrySetResult(false); };
        Shown += (_, _) => { waiting.Start(); Activate(); };
    }

    private void Finish(bool allowed)
    {
        answer.TrySetResult(allowed);
        Close();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) waiting.Dispose();
        base.Dispose(disposing);
    }

    // Asks without stopping the program that asks: HandGI keeps reading the camera meanwhile.
    internal static async Task<bool> AskAsync(Icon? icon, AbilityQuestion question, Func<bool> stillWanted)
    {
        using var form = new ApprovalForm(icon, question, stillWanted);
        form.Show();
        return await form.answer.Task;
    }
}
