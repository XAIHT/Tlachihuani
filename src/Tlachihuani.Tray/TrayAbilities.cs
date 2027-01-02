// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (account names are private; what was asked, approved and done is written explicitly)
using System.Text.Json;
using System.Text.Json.Nodes;
using Tlachihuani.Contracts;
using Tlachihuani.Core;
using Tlachihuani.RC;
using Tlachihuani.Windows;

namespace Tlachihuani.Tray;

// What Tlamatini's agent Tlachihuani-Controller can do in XT (docs/controller-door.md): open its
// pages, start and stop, and the phone's connections. It never sees a computer key and never lets a
// new account, device or phone in; those pages are opened for the person instead.
internal sealed partial class TrayContext
{
    private ControlPipe? pipe;

    private void OpenPipe()
    {
        var desk = new AbilityDesk(PrepareAsync, (question, wanted) => ApprovalForm.AskAsync(icon, question, wanted));
        try
        {
            pipe = new ControlPipe("XT", UserPipe.XT.PipeName(), request => desk.Answer(request) ?? AbilityDesk.Fault(Refused("XT does not know that request.")),
                SynchronizationContext.Current ?? throw new InvalidOperationException("XT needs a window message loop."));
            UserProcessRecord.ForThisProcess().Publish(UserPipe.XT.RecordPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        { TraceLog.W("XT works, but Tlamatini cannot ask it anything: " + ex.Message); }
    }

    private void ClosePipe()
    {
        if (pipe is null) return;
        UserProcessRecord.Clear(UserPipe.XT.RecordPath, Environment.ProcessId);
        pipe.Dispose(); pipe = null;
    }

    private static AbilityException Refused(string message, string next = "") => new("refused", message, next);

    private async Task<AbilityStep> PrepareAsync(AbilityCall call)
    {
        if (ending || closing.IsCancellationRequested) throw new AbilityException("busy", "XT is closing.", "Open it again from the Start menu: Tlachihuani.");
        return call.Ability switch
        {
            "xt.open" => AbilityStep.Now(() => OpenPage(call.Word("page", "panel").ToLowerInvariant())),
            "services.start_all" => new(() => ChangeAllAsync("start-services")),
            "services.stop_all" => new(() => ChangeAllAsync("stop-services")),
            "services.stop" => new(() => ChangeServiceAsync(call.Word("part").ToLowerInvariant(), "stop")),
            "services.restart" => new(() => ChangeServiceAsync(call.Word("part").ToLowerInvariant(), "restart")),
            "flows.close" => new(() => CloseFlowPillsAsync(false)),
            "flows.restart" => new(() => CloseFlowPillsAsync(true)),
            "phone.links" => AbilityStep.Now(ListLinks),
            "phone.account.disconnect" => DisconnectAccount(call),
            "phone.device.remove" => await RemoveDeviceAsync(call),
            "phone.accounts.erase" => await EraseAccountsAsync(),
            _ => throw Refused($"XT does not do \"{call.Ability}\".")
        };
    }

    // ---- windows ----------------------------------------------------------------------------

    private AbilityOutcome OpenPage(string page)
    {
        if (page == "remote-controller") ShowRemoteController();
        else if (page == "flow pills") ShowFlowPills();
        else
        {
            var waiting = Application.OpenForms.Cast<Form>().LastOrDefault(window => window is { Modal: true, Visible: true });
            if (waiting is ServicesForm services && page != "log")
            {
                if (page == "panel") page = "services";
                services.Activate();
                services.BeginInvoke(() => services.ShowPage(page));
            }
            else if (waiting is not null) throw new AbilityException("busy", $"XT is waiting in its window \"{waiting.Text}\".", "Finish or close that window, then ask again.");
            else
            {
                ShowPanel();
                // Those pages wait for the person, so they open after this request is answered.
                if (page != "panel") form.BeginInvoke(() => form.ShowPage(page));
            }
        }
        TraceLog.I($"XT opens \"{page}\", asked by Tlamatini");
        return AbilityOutcome.Of($"XT is open at {page}.", changed: true, state: "open", nextStep: page switch
        {
            "connect" => "Paste the key that xaiht.org gave you there and press Connect. Nobody else should see it.",
            "accounts" => "Check the Tlamatini accounts you want to use from the phone and press Save account access.",
            "file erasure" => "Press Review erasure to read the exact list before you decide.",
            _ => ""
        });
    }

    // ---- services ---------------------------------------------------------------------------

    private async Task<AbilityOutcome> ChangeAllAsync(string operation)
    {
        if (ending || changing || closing.IsCancellationRequested) throw new AbilityException("busy", "XT is already starting or stopping something.", "Try again in a moment.");
        Exception? failure = null;
        await RunAsync(operation, error => failure = error);
        if (failure is not null) throw new AbilityException("failed", failure is AggregateException many ? string.Join(" ", many.InnerExceptions.Select(x => x.Message)) : failure.Message, "Read the log: read log 40");
        if (ending || closing.IsCancellationRequested) throw new AbilityException("failed", "XT was closed before it finished.");
        bool start = operation == "start-services";
        if (start ? !Ready : !Stopped) throw new AbilityException("failed", start ? "Some Windows services are not ready." : "Some Windows services have not stopped.", "Say: status");
        return AbilityOutcome.Of(start ? "All three Windows services are ready. Check HandGI and Flow Pills separately." : "No Tlachihuani Windows service is running. XT stays open.", changed: true, state: start ? "running" : "stopped");
    }

    private async Task<AbilityOutcome> ChangeServiceAsync(string part, string action)
    {
        var token = closing.Token;
        if (part == "tlachihuani")
        {
            var reply = await Task.Run(() => controller.ExecuteAsync(action, token), token);
            if (!reply.Ok) throw new AbilityException(reply.Error?.Code is "not_installed" or "busy" or "timeout" ? reply.Error.Code : "failed", reply.Error?.Message ?? $"Tlachihuani did not {action}.");
        }
        else if (part == "jobs")
            await Task.Run(async () => { var scm = ScmBackend.ForJobs(); scm.ValidateJobsInstallation(); await new Lifecycle(scm).ExecuteAsync(action, TimeSpan.FromSeconds(30), token); }, token);
        else await RcLifecycle.ExecuteAsync(action, token);
        string state = (await Task.Run(() => part switch { "jobs" => ScmBackend.ForJobs().Query(), "remote-controller" => ScmBackend.ForRemoteController().Query(), _ => new ScmBackend().Query() }, token)).State;
        _ = RunAsync("status");
        if (state != (action == "stop" ? "stopped" : "running")) throw new AbilityException("failed", $"The service {part} is {StatusForm.Pretty(state)}.", "Read the log: read log 40");
        return AbilityOutcome.Of($"The service {part} is {state}.", changed: true, value: part, state: state);
    }

    private async Task<AbilityOutcome> CloseFlowPillsAsync(bool openAgain)
    {
        var (running, runs) = FlowPillsLauncher.Observe();
        if (!running && !openAgain) return AbilityOutcome.Of("Flow Pills was already closed.", state: "closed");
        await FlowPillsLauncher.StopAsync(closing.Token);
        if (openAgain) await FlowPillsLauncher.StartAsync(closing.Token);
        return AbilityOutcome.Of((openAgain ? "Flow Pills was opened again." : "Flow Pills is closed.") + (runs == 0 ? "" : $" It stopped {runs} flow{(runs == 1 ? "" : "s")}."),
            changed: true, state: openAgain ? "open" : "closed");
    }

    // ---- the phone --------------------------------------------------------------------------

    // The email is enough to recognize one's own account; the whole one stays in XT's window.
    private static string Masked(string name) => name.IndexOf('@') is > 0 and var at ? name[0] + "•••" + name[at..] : name;

    private static AbilityOutcome ListLinks()
    {
        var all = XaihtLinks.Shared.All;
        if (XaihtLinks.Shared.Problem is { } problem) throw new AbilityException("failed", problem);
        return AbilityOutcome.Of(all.Count == 0 ? "No xaiht.org account is connected on this computer." : $"{all.Count(link => link.Status.State == "online")} of {all.Count} xaiht.org accounts online.",
            detail: AbilityOutcome.Lines(all.Select((link, i) => $"{i + 1} · {Masked(ServicesForm.NameOf(link))} · {link.Status.State}"
                + (link.Status.Computer is { } computer ? $" · {computer}" : "") + (link.Status.State == "online" ? "" : $" · {link.Status.Detail}"))),
            value: all.Count, state: all.Any(link => link.Status.State == "online") ? "online" : all.Count == 0 ? "not_connected" : "offline",
            nextStep: all.Count == 0 ? "Say: connect my phone" : "");
    }

    // By its number in "list links", or by its name or email.
    private static AbilityStep DisconnectAccount(AbilityCall call)
    {
        var all = XaihtLinks.Shared.All;
        string wanted = call.Word("account");
        if (all.Count == 0) throw Refused("No xaiht.org account is connected on this computer.");
        var link = int.TryParse(wanted, out int number) && number >= 1 && number <= all.Count ? all[number - 1]
            : all.Where(item => Masked(ServicesForm.NameOf(item)).Equals(wanted, StringComparison.OrdinalIgnoreCase)).ToArray() is { Length: 1 } masked ? masked[0]
            : AbilityList.Pick(all, wanted, ServicesForm.NameOf, "connected xaiht.org account", "Say: list links");
        string name = ServicesForm.NameOf(link);
        return AbilityStep.Now(() =>
        {
            if (!XaihtLinks.Shared.All.Contains(link)) throw Refused("That account is no longer connected.");
            try { XaihtLinks.Shared.Remove(link); }
            catch (Exception ex) when (XaihtLinkStore.Unreadable(ex)) { throw new AbilityException("failed", "The key could not be removed: " + ex.Message); }
            TlachihuaniLog.Info("xaiht.org", "One xaiht.org account was disconnected, asked by Tlamatini and approved by the person; its key was removed.");
            return AbilityOutcome.Of($"{Masked(name)} is disconnected. The other accounts stay connected.", changed: true, state: "disconnected");
        })
        with { Names = new Dictionary<string, string> { ["account"] = name }, Detail = call.Language == "es" ? "Esta computadora olvida su clave. Las demás cuentas siguen conectadas." : "This computer forgets its key. The other accounts stay connected." };
    }

    private async Task<JsonObject> RemoteAsync(string op, params (string Name, JsonNode? Value)[] more)
    {
        string state = (await Task.Run(() => ScmBackend.ForRemoteController().Query(), closing.Token)).State;
        if (state != "running") throw new AbilityException(state == "not_installed" ? state : "not_running", $"Remote-Controller is {StatusForm.Pretty(state).ToLowerInvariant()}.",
            state == "not_installed" ? "Install the latest Tlachihuani; it keeps your settings." : "Say: start remote-controller");
        var request = new JsonObject { ["op"] = op };
        foreach (var (name, value) in more) request[name] = value;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(closing.Token);
        limit.CancelAfter(TimeSpan.FromSeconds(8));
        return await RcEndpoint.CallInstalledAsync(request, limit.Token);
    }

    private sealed record Device(string Id, string Name, string Account, string Edition, string Binding);

    private async Task<Device[]> DevicesAsync() => [.. ((await RemoteAsync("devices"))["devices"] as JsonArray ?? []).OfType<JsonObject>().Where(item => (bool?)item["revoked"] != true)
        .Select(item => new Device((string)item["id"]!, (string?)item["name"] ?? "", (string?)item["account_name"] ?? "", (string?)item["edition"] ?? "", (string?)item["binding_id"] ?? ""))];

    private async Task<AbilityStep> RemoveDeviceAsync(AbilityCall call)
    {
        var devices = await DevicesAsync();
        string wanted = call.Word("device");
        string full(Device item) => $"{item.Name} · {item.Account}";
        var device = devices.FirstOrDefault(item => item.Id == wanted);
        if (device is null)
        {
            var same = devices.Where(item => AbilityList.Fold(item.Name) == AbilityList.Fold(wanted)).ToArray();
            if (same.Length > 1) throw Refused($"There are {same.Length} devices called \"{same[0].Name}\". Say which one: {string.Join(" or ", same.Select(full))}.");
            device = same.Length == 1 ? same[0] : AbilityList.Pick(devices, wanted, full, "device with access", "Say: list devices");
        }
        return new AbilityStep(async () =>
        {
            await RemoteAsync("revoke", ("device_id", device.Id));
            if ((await DevicesAsync()).Any(item => item.Id == device.Id)) throw new AbilityException("failed", "Remote-Controller still lists that device.");
            return AbilityOutcome.Of($"{device.Name} no longer has access.", changed: true, state: "removed");
        })
        { Names = new Dictionary<string, string> { ["device"] = device.Name }, Detail = $"{device.Account} · Tlamatini {device.Edition}" };
    }

    // The same accounts that Accounts… → Erase old accounts… offers: closed ones that no connected
    // person and no device may use, and only while another account is open, so the one in use is known.
    private async Task<AbilityStep> EraseAccountsAsync()
    {
        var links = XaihtLinks.Shared.All;
        if (links.Any(link => link.Identity is null)) throw Refused("Not every xaiht.org account has answered yet, so I do not know which Tlamatini accounts they use.", "Wait until all of them are online: list links");
        var accounts = ((await RemoteAsync("accounts"))["accounts"] as JsonArray ?? []).OfType<JsonObject>().ToArray();
        if (!accounts.Any(item => (string?)item["application_state"] == "ready")) throw Refused("Open Tlamatini first. Then I know which account is in use.");
        var used = (await DevicesAsync()).Select(item => item.Binding).ToHashSet(StringComparer.Ordinal);
        foreach (var link in links)
            used.UnionWith((await RemoteAsync("xaiht-accounts", ("identity", JsonSerializer.SerializeToNode(link.Identity, RcProtocol.Json))))["approved"]?.Deserialize<string[]>(RcProtocol.Json) ?? []);
        var old = accounts.Where(item => (string?)item["application_state"] == "offline" && !used.Contains((string)item["id"]!)).ToArray();
        if (old.Length == 0) return AbilityStep.Now(() => AbilityOutcome.Of("There are no old accounts to erase.")) with { NothingToDo = true };
        var names = old.GroupBy(item => $"{item["display_name"]} · Tlamatini {item["edition"]}", StringComparer.Ordinal).Select(group => group.Count() == 1 ? group.Key : $"{group.Key}   × {group.Count()}");
        return new AbilityStep(async () =>
        {
            var erased = await RemoteAsync("erase-accounts", ("binding_ids", JsonSerializer.SerializeToNode(old.Select(item => (string)item["id"]!).ToArray(), RcProtocol.Json)));
            return AbilityOutcome.Of($"Old accounts erased: {erased["erased"]}.", changed: true, value: old.Length);
        })
        { Detail = AbilityOutcome.Lines(names, 1500) + "\n\nNobody has them open now. Their remote permissions, prompts, answers and schedules on this computer are erased too. Your Tlamatini chats are not touched." };
    }
}
