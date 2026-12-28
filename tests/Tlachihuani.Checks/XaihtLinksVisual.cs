// Tlachihuani — Angela López Mendoza · XAIHT
using System.Text.Json;
using System.Text.Json.Nodes;
using Tlachihuani.RC;
using Tlachihuani.Tray;
using static DesktopChecks;

// XT's real Services window, connections and key file for tests/integration/xaiht_two_accounts.py, which
// runs the real website pages beside it. Only Remote-Controller is simulated: its answers name the website
// user they were made for, so an answer that reached the wrong person would be seen. The script writes
// step.json; the window does it by pressing its own buttons and says so in window.json.
internal static class XaihtLinksVisual
{
    internal static int Run(string output, string server)
    {
        output = Path.GetFullPath(output); Directory.CreateDirectory(output);
        if (XaihtLinkStore.NormalizeServer(server) is not { } site || !new Uri(site).IsLoopback) throw new ArgumentException("Use the isolated loopback server.");
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TLACHIHUANI_USER_DIR"))) throw new ArgumentException("Set TLACHIHUANI_USER_DIR to an isolated folder.");
        Exception? failure = null;
        var thread = new Thread(() => { try { Exercise(output, site); } catch (Exception ex) { failure = ex; } });
        thread.SetApartmentState(ApartmentState.STA); thread.Start(); thread.Join();
        if (failure is null) return 0;
        Console.Error.WriteLine(failure); File.WriteAllText(Path.Combine(output, "window-failure.txt"), failure.ToString()); return 1;
    }

    private static Task<JsonObject> RemoteController(JsonObject request, CancellationToken token)
    {
        long user = (long?)request["identity"]?["user_id"] ?? 0;
        var binding = user.ToString("x").PadLeft(32, '0');
        var command = request["command"] as JsonObject;
        return Task.FromResult((string?)command?["operation"] switch
        {
            "accounts.list" => new JsonObject { ["accounts"] = new JsonArray(new JsonObject { ["id"] = binding,
                ["display_name"] = "account of user " + user, ["edition"] = "english", ["application_state"] = "ready" }) },
            "conversation.submit" => new JsonObject { ["operation"] = new JsonObject { ["id"] = RcProtocol.Id(), ["binding_id"] = binding, ["kind"] = "conversation.submit",
                ["state"] = "succeeded", ["result"] = new JsonObject { ["text"] = $"Answer for user {user}: {command!["payload"]!["text"]}" } } },
            _ => new JsonObject()
        });
    }

    private static void Exercise(string output, string site)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2); Application.EnableVisualStyles();
        using var resource = typeof(ServicesForm).Assembly.GetManifestResourceStream("Tlachihuani.XT.ico")!;
        using var icon = new Icon(resource);
        using var closing = new CancellationTokenSource();
        var links = new XaihtLinks(RemoteController); var work = Task.Run(() => links.RunAsync(closing.Token));
        using var window = new ServicesForm(icon, links);
        using var timer = new System.Windows.Forms.Timer { Interval = 250 };
        string stepFile = Path.Combine(output, "step.json"), stateFile = Path.Combine(output, "window.json");
        int done = 0; string? key = null; bool answering = false; Exception? failure = null;
        Button Find(Control parent, string name) => All(parent).OfType<Button>().Single(b => b.Visible && (b.Text == name || b.AccessibleName == name));
        Form? Open(string caption) => Application.OpenForms.OfType<Form>().FirstOrDefault(f => f.Text == caption);
        timer.Tick += (_, _) =>
        {
            try
            {
                if (key is not null && Open("Tlachihuani · xaiht.org link") is { } connect)
                {
                    All(connect).OfType<TextBox>().Single(b => b.AccessibleName == "Website").Text = site;
                    All(connect).OfType<TextBox>().Single(b => b.AccessibleName == "Computer key").Text = key;
                    if (done == 0) { Audit(connect, "Connect"); }
                    key = null; Find(connect, "Connect").PerformClick();
                }
                if (answering && Open("Tlachihuani · Confirm") is { } confirm) { answering = false; Audit(confirm, "Disconnect question"); Find(confirm, "Disconnect").PerformClick(); }
                if (window.OwnedForms.Any(f => f.Visible)) return;
                File.WriteAllText(stateFile + ".tmp", JsonSerializer.Serialize(new { done, accounts = links.All.Select(x => new { user = x.Identity?.UserId, state = x.Status.State, email = x.Owner?.Email }),
                    text = All(window).OfType<Label>().Where(l => l.Visible).Select(l => l.Text) }));
                File.Move(stateFile + ".tmp", stateFile, overwrite: true);
                if (!File.Exists(stepFile)) return;
                string text;
                try { text = File.ReadAllText(stepFile); File.Delete(stepFile); }
                catch (IOException) { return; }   // still being written; the next tick reads it
                var step = JsonNode.Parse(text)!;
                switch ((string?)step["do"])
                {
                    case "connect": key = (string?)step["key"]; window.BeginInvoke(() => { Find(window, "Connect…").PerformClick(); done++; }); break;
                    case "disconnect": answering = true; window.BeginInvoke(() => { Find(window, "Disconnect " + (string?)step["name"]).PerformClick(); done++; }); break;
                    case "layout":
                        var size = window.Size; Audit(window, "Services");
                        window.Size = window.MinimumSize; Pump(200); Audit(window, "Services, smallest"); window.Size = size;
                        Console.WriteLine("PASS Every account card fits, also at the smallest size"); done++; break;
                    case "stop": done++; window.Close(); break;
                    default: throw new InvalidDataException("Unknown step.");
                }
            }
            catch (Exception ex) { failure = ex; window.Close(); }
        };
        window.Shown += (_, _) => { window.Location = Screen.PrimaryScreen!.WorkingArea.Location + new Size(20, 20); Find(window, "xaiht.org").PerformClick(); window.Activate(); timer.Start(); };
        Application.Run(window);
        timer.Stop(); closing.Cancel(); work.Wait(TimeSpan.FromSeconds(10));
        if (failure is not null) throw new InvalidOperationException("The window check failed.", failure);
    }
}
