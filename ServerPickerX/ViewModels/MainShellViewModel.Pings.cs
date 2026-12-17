using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ServerPickerX.Models;
using ServerPickerX.Services.Party;

namespace ServerPickerX.ViewModels;

public sealed record PartyLatency(string Name, string Value, bool Outlier);
public sealed partial class PartyCard(int rank, ServerModel server, string reason, bool warning, IReadOnlyList<PartyLatency> players) : ObservableObject
{
    public int Rank => rank;
    public ServerModel Server => server;
    public string Reason => reason;
    public bool Warning => warning;
    public IReadOnlyList<PartyLatency> Players => players;
    [ObservableProperty] private bool selected;
}

public partial class MainShellViewModel
{
    private CancellationTokenSource? _pingRound;
    private long _round;
    private string _pingGame = "";
    private ServerModel[] _clusters = [];
    private Dictionary<string, Dictionary<string, int?>> _reports = [];
    private Dictionary<string, HashSet<string>> _routed = [];
    private bool _timedOut;
    [ObservableProperty] private IReadOnlyList<PartyCard> recommendations = [];
    [ObservableProperty] private string pingProgress = "Waiting for the host to select a game.";
    [ObservableProperty] private bool refreshingPings;

    private static ServerModel[] PartyClusters(IEnumerable<ServerModel> servers) => servers
        .Where(s => PartyProtocol.ValidId(s.Name) && s.Name.Length <= 12 && s.Name != "constructor")
        .DistinctBy(s => s.Name).Take(96).ToArray();

    [RelayCommand]
    private async Task RefreshPartyPingsAsync()
    {
        if (!PartyActive || _leaving || _connection == null) return;
        if (!await _connection.SendAsync(new JsonObject { ["type"] = "refresh_pings" }))
            WarnParty("Could not refresh pings. Check your connection.");
    }

    [RelayCommand(CanExecute = nameof(CanEditRules))]
    private Task ApplyPartyServerAsync(PartyCard? card)
    {
        if (!PartyHost || _connection == null || _leaving || !CanEditRules || card == null ||
            !Recommendations.Contains(card) || SelectedGame?.Id != _pingGame || _activeServerDataService == null)
            return Task.CompletedTask;
        return ApplySelectionAsync([card.Server]);
    }

    public bool HasPartyPicks => Recommendations.Any(c => c.Selected);
    public string PartyPickLabel => $"Use {Recommendations.Count(c => c.Selected)} Selected (Block Others)";

    private void PicksChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs? args)
    {
        OnPropertyChanged(nameof(PartyPickLabel));
        OnPropertyChanged(nameof(HasPartyPicks));
    }

    partial void OnRecommendationsChanged(IReadOnlyList<PartyCard>? oldValue, IReadOnlyList<PartyCard> newValue)
    {
        foreach (var card in oldValue ?? []) card.PropertyChanged -= PicksChanged;
        foreach (var card in newValue)
        {
            card.Selected = PartyHost && oldValue?.Any(c => c.Selected && c.Server == card.Server) == true;
            card.PropertyChanged += PicksChanged;
        }
        PicksChanged(null, null);
    }

    [RelayCommand]
    private Task ApplyPartyPicksAsync() =>
        PartyHost && _connection != null && !_leaving && SelectedGame?.Id == _pingGame
            ? ApplySelectionAsync(Recommendations.Where(c => c.Selected).Select(c => c.Server).ToArray())
            : Task.CompletedTask;

    private static void ClearPartyRow(ServerModel server) =>
        server.PartyPingSummary = server.PartyPingDetails = server.PartyPeak = "";

    private void ResetPartyPings()
    {
        _pingRound?.Cancel();
        _pingRound?.Dispose();
        _pingRound = null;
        _round = 0;
        _pingGame = "";
        _reports.Clear();
        _routed.Clear();
        _clusters = [];
        _timedOut = RefreshingPings = false;
        Recommendations = [];
        PingProgress = "Waiting for the host to select a game.";
        foreach (var server in AllServers) ClearPartyRow(server);
    }

    private void BeginPartyRefresh(JsonElement msg)
    {
        string? gameId = msg.GetProperty("gameId").GetString();
        long round = msg.GetProperty("round").GetInt64();
        if (gameId == null || gameId != _session.Latest?.GameId || round <= _round ||
            _gameCatalog.GetGameById(gameId) is not { } game || _connection == null) return;
        ResetPartyPings();
        _round = round;
        _pingGame = gameId;
        _pingRound = new CancellationTokenSource();
        UpdatePartyPings();
        _ = FinishRoundAsync(_pingRound.Token);
        _ = MeasurePartyAsync(_connection, game, round, _pingRound.Token);
    }

    private async Task FinishRoundAsync(CancellationToken token)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(12), token);
            if (token.IsCancellationRequested || !RefreshingPings) return;
            _timedOut = true;
            UpdatePartyPings();
        }
        catch (OperationCanceledException) { }
    }

    private async Task MeasurePartyAsync(IPartyConnection connection, GameCardModel game, long round, CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            // Paused players may be browsing another game. Do not change their selection or firewall.
            var service = SelectedGame?.Id == game.Id && !IsLoadingServers ? _activeServerDataService : null;
            if (service == null)
            {
                service = _serverDataFactory.CreateForGameMode(game.GameMode);
                if (!await service.LoadServersAsync().WaitAsync(deadline.Token)) return;
            }
            if (token.IsCancellationRequested) return;
            _clusters = PartyClusters(service.GetServerData().UnclusteredServers);
            var servers = _clusters;
            UpdatePartyPings();
            var samples = await Task.WhenAll(servers.Select(s => ProbeClusterAsync(s, deadline.Token)));
            if (token.IsCancellationRequested) return;
            var pings = new JsonObject();
            for (int i = 0; i < servers.Length; i++)
                pings[servers[i].Name] = samples[i] is int value ? JsonValue.Create(value) : null;
            var routed = new JsonArray();
            if (game.Id == _routeGame && !Benchmarking)
                foreach (var server in servers.Where(s => _routes.Active.ContainsKey(s.Name))) routed.Add((JsonNode?)JsonValue.Create(server.Name));
            await connection.SendAsync(new JsonObject
            {
                ["type"] = "ping_update", ["gameId"] = game.Id, ["round"] = round, ["pings"] = pings, ["routed"] = routed
            });
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (!token.IsCancellationRequested)
                await _logger.LogWarningAsync($"Party measurement failed ({ex.GetType().Name}).");
        }
    }

    // Probe local relays only. Keep party refreshes independent of the dashboard's packet-loss pass.
    private async Task<int?> ProbeClusterAsync(ServerModel server, CancellationToken token)
    {
        int? best = null;
        foreach (var relay in server.RelayModels)
        {
            if (token.IsCancellationRequested) break;
            if (!IPAddress.TryParse(relay.IPv4, out var address)) continue;
            try
            {
                var sample = await _pingProbeService.SendPingAsync(address, TimeSpan.FromMilliseconds(800), token);
                if (sample.Success && sample.RoundtripTimeMs is >= 0 and <= 5000)
                    best = Math.Min(best ?? int.MaxValue, (int)sample.RoundtripTimeMs);
            }
            catch (OperationCanceledException) { break; }
        }
        return best;
    }

    private void ReadPartyPings(JsonElement msg)
    {
        if (_pingRound == null || msg.GetProperty("gameId").GetString() != _pingGame ||
            msg.GetProperty("round").GetInt64() != _round) return;
        var reports = new Dictionary<string, Dictionary<string, int?>>();
        foreach (var row in msg.GetProperty("pings").EnumerateObject())
        {
            if (!Members.Any(m => m.Id == row.Name)) continue;
            var values = reports[row.Name] = [];
            foreach (var pair in row.Value.EnumerateObject())
                values[pair.Name] = pair.Value.ValueKind == JsonValueKind.Number &&
                    pair.Value.TryGetInt32(out int ms) && ms is >= 0 and <= 5000 ? ms : null;
        }
        _routed.Clear();
        if (msg.TryGetProperty("routed", out var paths) && paths.ValueKind == JsonValueKind.Object)
            foreach (var path in paths.EnumerateObject())
                if (reports.ContainsKey(path.Name) && path.Value.ValueKind == JsonValueKind.Array)
                    _routed[path.Name] = path.Value.EnumerateArray().Where(v => v.ValueKind == JsonValueKind.String)
                        .Select(v => v.GetString()!).ToHashSet();
        _reports = reports;
        UpdatePartyPings();
    }

    private void UpdatePartyPings()
    {
        if (_pingRound == null) return;
        var reporting = Members.Where(m => _reports.ContainsKey(m.Id)).ToArray();
        int count = reporting.Length;
        RefreshingPings = !_timedOut && count < Members.Count;
        string coverage = $"{count}/{Members.Count} reported";
        string game = _gameCatalog.GetGameById(_pingGame)?.DisplayName ?? _pingGame;
        PingProgress = RefreshingPings ? $"Refreshing party pings…  {coverage}" :
            $"{game}  ·  {coverage}" + (count < Members.Count ? "  ·  Partial results" : "");

        PartyLatency Latency(PartyMember member, string[] ids)
        {
            if (!_reports.TryGetValue(member.Id, out var report))
                return new(member.DisplayName, _timedOut ? "No report" : "Waiting", false);
            int? ms = ids.Select(id => report.GetValueOrDefault(id)).Min();
            bool via = ids.Any(id => report.GetValueOrDefault(id) == ms && _routed.GetValueOrDefault(member.Id)?.Contains(id) == true);
            return new(member.DisplayName, ms.HasValue ? $"{ms} ms · {(via ? "Routed" : "Direct")}" : "Timeout", ms > 185);
        }

        foreach (var server in AllServers)
        {
            if (SelectedGame?.Id != _pingGame || Members.Count <= 1)
            {
                ClearPartyRow(server);
                continue;
            }
            string[] ids = server.Name == "cluster"
                ? _clusters.Where(s => s.RelayModels.Any(r => server.RelayModels.Any(relay => relay.IPv4 == r.IPv4))).Select(s => s.Name).ToArray()
                : [server.Name];
            var samples = reporting.Select(m => ids.Select(id => _reports[m.Id].GetValueOrDefault(id)).Min()).ToArray();
            int? peak = samples.Max();
            server.PartyPeak = peak == null || samples.Any(p => p == null) ? "" : $"{peak} ms";
            server.PartyPingSummary = samples.Any(p => p == null) ? "Party · timeout" :
                peak == null ? "Party · waiting" : $"Party · {server.PartyPeak} max" + (count < Members.Count ? $" ({count}/{Members.Count})" : "");
            server.PartyPingDetails = string.Join(Environment.NewLine, Members.Select(m => Latency(m, ids))
                .Select(p => $"{p.Name}    {p.Value}"));
        }

        var rows = _clusters.ToDictionary(s => s.Name,
            s => reporting.Select(m => _reports[m.Id].GetValueOrDefault(s.Name)).ToArray());
        Recommendations = RefreshingPings ? [] : PartyOptimalServerService.Rank(count, rows)
            .Select((pick, i) => new PartyCard(i + 1, _clusters.First(s => s.Name == pick.Id),
                pick.Label(count), pick.Max > 185, Members.Select(m => Latency(m, [pick.Id])).ToArray())).ToList();
        if (!RefreshingPings) AppLog.Info("Party", $"Optimal Server: {count} reports, {Recommendations.Count} picks.");
        if (!RefreshingPings && Recommendations.Count == 0)
            PingProgress += "  ·  No shared reachable server. Try refreshing.";
    }
}
