using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ServerPickerX.Models;
using ServerPickerX.Services.Servers;
using ServerPickerX.Services.SystemFirewalls;

namespace ServerPickerX.Services.Party;

internal sealed class PartyFirewall(ISystemFirewallService firewall)
{
    private FirewallOwnershipRule[]? _snapshot;

    public bool HasSnapshot => _snapshot != null;

    private async Task<FirewallOwnershipRule[]> InspectAsync()
    {
        var result = await firewall.InspectOwnedRulesAsync(includeLegacy: false);
        if (!result.Succeeded || !result.IsFirewallAvailable)
            throw new IOException("Can't inspect ServerPicker+ rules. Check firewall access.");
        var rules = result.Rules.Where(r => r.Origin == FirewallRuleOrigin.ServerPickerPlus).ToArray();
        if (rules.Any(r => !r.IsEnabled))
            throw new IOException("Resolve disabled ServerPicker+ rules before syncing.");
        // iptables can split a list of addresses into one entry per address.
        return rules.GroupBy(r => r.RuleName).Select(group => group.First() with
        {
            RemoteAddresses = group.SelectMany(r => r.RemoteAddresses).Distinct().Order().ToArray()
        }).ToArray();
    }

    public async Task CaptureAsync() => _snapshot ??= await InspectAsync();

    public async Task<string[]> ReadBlockedAsync(string gameId, ServerData catalog)
    {
        var rules = (await InspectAsync()).Where(r => r.GameId == gameId).ToArray();
        var ips = rules.SelectMany(r => r.RemoteAddresses).ToHashSet();
        return catalog.UnclusteredServers.Where(s => PartyProtocol.ValidId(s.Name) &&
            (rules.Any(r => r.ServerKey == s.Name) || s.RelayModels.Any(r => ips.Contains(r.IPv4))))
            .Select(s => s.Name).Distinct().Order().ToArray();
    }

    // A promoted member can have individual rules even while viewing grouped rows.
    public async Task<FirewallOperationResult> UnblockAsync(ServerDefinition definition, ServerData catalog,
        IReadOnlyList<ServerModel> targets)
    {
        try
        {
            var addresses = targets.SelectMany(s => s.RelayModels).Select(r => r.IPv4).ToHashSet();
            var remove = catalog.UnclusteredServers.Where(s => targets.Contains(s) ||
                s.RelayModels.Any(r => addresses.Contains(r.IPv4))).Select(s => s.Name);
            var current = await ReadBlockedAsync(definition.Id, catalog);
            var remaining = current.Except(remove).ToArray();
            await ApplyAsync(new PartyState(1, definition.Id, remaining), definition, catalog);
            return new FirewallOperationResult
            {
                Succeeded = true, AttemptedCount = targets.Count, SucceededCount = targets.Count
            };
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException)
        {
            return new FirewallOperationResult { AttemptedCount = targets.Count, ErrorMessage = ex.Message };
        }
    }

    public static bool IsKnown(PartyState state, ServerDefinition? definition, ServerData catalog) =>
        definition?.Id == state.GameId && catalog.UnclusteredServers.Count > 0 &&
        state.BlockedClusterIds.All(id => PartyProtocol.ValidId(id) && catalog.UnclusteredServers.Any(s => s.Name == id));

    public async Task ApplyAsync(PartyState state, ServerDefinition definition, ServerData catalog)
    {
        if (!HasSnapshot || !IsKnown(state, definition, catalog))
            throw new InvalidDataException("Ignored a party update with an unknown game or relay.");
        var targets = catalog.UnclusteredServers.Where(s => state.BlockedClusterIds.Contains(s.Name)).ToArray();
        var before = (await InspectAsync()).Where(r => r.GameId == state.GameId).ToArray();
        try
        {
            await ReplaceAsync(definition.Id, definition.GameMode, targets, before);
        }
        catch
        {
            await RestoreGameAsync(state.GameId, before);
            throw;
        }
    }

    private static string Key(ServerModel server) => server.Name == "cluster" ? server.Description : server.Name;

    private static bool Matches(FirewallOwnershipRule rule, ServerModel server) =>
        rule.ServerKey == Key(server) &&
        rule.RemoteAddresses.ToHashSet().SetEquals(server.RelayModels.Select(r => r.IPv4).Where(ip => ip.Length > 0));

    private async Task ReplaceAsync(string gameId, string mode, ServerModel[] targets, FirewallOwnershipRule[] current)
    {
        var remove = current.Where(r => !targets.Any(s => Matches(r, s))).Select(r => r.RuleName).ToArray();
        var add = targets.Where(s => !current.Any(r => Matches(r, s))).ToArray();
        if (remove.Length > 0 && !(await firewall.RemoveRulesByNamesAsync(remove)).Succeeded)
            throw new IOException("Could not remove the old party rules.");
        if (add.Length > 0 && !(await firewall.BlockServersAsync(gameId, mode, add)).Succeeded)
            throw new IOException("Could not apply the party rules.");
        var actual = (await InspectAsync()).Where(r => r.GameId == gameId).ToArray();
        if (actual.Length != targets.Length || targets.Any(s => !actual.Any(r => Matches(r, s))))
            throw new IOException("Firewall verification failed. Check Settings > Recovery.");
    }

    private async Task RestoreGameAsync(string gameId, FirewallOwnershipRule[] saved)
    {
        var current = (await InspectAsync()).Where(r => r.GameId == gameId).ToArray();
        var targets = saved.Select(rule =>
        {
            var server = new ServerModel { Name = rule.ServerKey, Description = rule.ServerKey };
            foreach (var ip in rule.RemoteAddresses) server.RelayModels.Add(new RelayModel { IPv4 = ip });
            return server;
        }).ToArray();
        await ReplaceAsync(gameId, saved.FirstOrDefault()?.GameMode ?? gameId, targets, current);
    }

    public async Task RestoreAsync()
    {
        if (_snapshot == null) return;
        var games = _snapshot.Concat(await InspectAsync()).Select(r => r.GameId).Distinct().ToArray();
        foreach (string id in games)
            await RestoreGameAsync(id, _snapshot.Where(r => r.GameId == id).ToArray());
        _snapshot = null;
    }
}
