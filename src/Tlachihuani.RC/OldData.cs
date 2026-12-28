// Tlachihuani — Angela López Mendoza · XAIHT
using System.Text.Json;

namespace Tlachihuani.RC;

/// <summary>
/// Erases what no longer works, so it does not stay on every list for ever: an
/// account that a newer one replaced (a reinstalled Tlamatini makes a new account
/// with the same name) and permissions that were already revoked. The day each
/// account was last open is kept in its own file: state.json keeps its format.
/// </summary>
public sealed class OldData
{
    /// <summary>A replaced or disabled account is erased after nobody opened it for this long.</summary>
    public static readonly TimeSpan Unused = TimeSpan.FromDays(7);
    /// <summary>How often to sweep, and how exactly the last use is remembered.</summary>
    public static readonly TimeSpan Every = TimeSpan.FromHours(1);
    private readonly StateStore store;
    private readonly Access access;
    private readonly TimeProvider clock;
    private readonly string path;
    private readonly Dictionary<string, DateTimeOffset> seen;

    public OldData(StateStore store, Access access, TimeProvider clock, string directory)
    {
        this.store = store; this.access = access; this.clock = clock;
        path = Path.Combine(directory, "last-open.json");
        seen = Load();
    }

    /// <summary>Tlamatini has this account open. Called on every heartbeat, written at most once an hour.</summary>
    public void Opened(string bindingId)
    {
        var now = clock.GetUtcNow();
        if (seen.TryGetValue(bindingId, out var at) && at <= now && now - at < Every) return;
        seen[bindingId] = now;
        try { Save(); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // The next hour writes it.
    }

    /// <summary>Returns how many accounts and permissions were erased.</summary>
    public (int Accounts, int Devices) Sweep()
    {
        var now = clock.GetUtcNow();
        var state = store.Read(s => s);
        // An account never observed before starts its days now; nothing is erased on first sight.
        foreach (var binding in state.Bindings.Values)
            if (!seen.TryGetValue(binding.Id, out var at) || at > now) seen[binding.Id] = now;
        foreach (var id in seen.Keys.Where(id => !state.Bindings.ContainsKey(id)).ToArray()) seen.Remove(id);
        Save();
        var accounts = state.Bindings.Values.Where(b => Replaced(state, b, now)).ToArray();
        foreach (var binding in accounts) EraseAccount(binding.Id, binding.WindowsSid);
        return (accounts.Length, EraseRevoked());
    }

    private bool Replaced(DurableState state, AccountBinding old, DateTimeOffset now) =>
        now - seen[old.Id] >= Unused && !Working(state, o => o.BindingId == old.Id)
        && (!old.Enabled || state.Bindings.Values.Any(b => b.Id != old.Id && b.Enabled && b.WindowsSid == old.WindowsSid && b.Edition == old.Edition
            && b.DisplayName.Equals(old.DisplayName, StringComparison.OrdinalIgnoreCase) && now - seen[b.Id] < Unused));

    /// <summary>Erases one account of this Windows user with its permissions, prompts, answers and schedules. It cannot be undone.</summary>
    public void EraseAccount(string bindingId, string windowsSid)
    {
        var binding = store.Read(s => s.Bindings.GetValueOrDefault(bindingId)) ?? throw new RcFault("not_found", "Account binding not found.", 404);
        if (binding.WindowsSid != windowsSid) throw new RcFault("forbidden", "Account belongs to another local operator.", 403);
        // Ends every open session of the account before its records disappear.
        access.DisableBinding(bindingId, binding.AdapterId, windowsSid);
        store.Write(s =>
        {
            var invitations = s.Invitations.Values.Where(i => i.BindingId == bindingId).Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
            Erase(s.Enrollments, e => invitations.Contains(e.InvitationId));
            Erase(s.Invitations, i => i.BindingId == bindingId);
            Erase(s.XaihtGrants, g => g.BindingId == bindingId);
            Erase(s.Devices, d => d.BindingId == bindingId);
            Erase(s.Operations, o => o.BindingId == bindingId);
            Erase(s.Schedules, x => x.BindingId == bindingId);
            s.Events.RemoveAll(e => e.BindingId == bindingId);
            s.Bindings.Remove(bindingId);
            StateStore.Event(s, clock, "account.erased");
            return true;
        });
    }

    private int EraseRevoked()
    {
        static bool Old(DurableState s, DeviceGrant d) => d.Revoked && !Working(s, o => o.DeviceId == d.Id);
        if (!store.Read(s => s.Devices.Values.Any(d => Old(s, d)))) return 0;
        return store.Write(s =>
        {
            var old = s.Devices.Values.Where(d => Old(s, d)).ToArray();
            foreach (var device in old) EraseDevice(s, device);
            return old.Length;
        });
    }

    internal static bool Working(DurableState state, Func<OperationReceipt, bool> of) =>
        state.Operations.Values.Any(o => o.State is "accepted" or "running" && of(o));

    internal static void EraseDevice(DurableState state, DeviceGrant device)
    {
        Erase(state.XaihtGrants, g => g.DeviceId == device.Id);
        // Only its own connection could read a website prompt; nobody can now.
        if (device.AuthenticationKind == "xaiht") Erase(state.Operations, o => o.DeviceId == device.Id);
        state.Devices.Remove(device.Id);
    }

    private static void Erase<T>(Dictionary<string, T> items, Func<T, bool> old)
    { foreach (var key in items.Where(p => old(p.Value)).Select(p => p.Key).ToArray()) items.Remove(key); }

    private Dictionary<string, DateTimeOffset> Load()
    {
        try
        {
            StateStore.RejectProfileOrReparse(path);
            if (File.Exists(path) && new FileInfo(path).Length < 65536)
                return new(JsonSerializer.Deserialize<Dictionary<string, DateTimeOffset>>(File.ReadAllBytes(path), RcProtocol.Json) ?? [], StringComparer.Ordinal);
        }
        catch (JsonException) { } // Unreadable: every account simply starts its days again.
        return new(StringComparer.Ordinal);
    }

    private void Save()
    {
        var staging = path + ".pending";
        StateStore.RejectProfileOrReparse(staging);
        File.WriteAllBytes(staging, JsonSerializer.SerializeToUtf8Bytes(seen, RcProtocol.Json));
        File.Move(staging, path, true);
    }
}
