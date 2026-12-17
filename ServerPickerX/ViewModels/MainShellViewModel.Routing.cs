using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ServerPickerX.Models;
using ServerPickerX.Services.Routing;

namespace ServerPickerX.ViewModels;

public sealed record RouteResult(string Pop, string Server, string Path, string Direct, string Routed, string Delta, string Active)
{
    public string Comparison => $"{Server} · Direct {Direct} → {Path} {Routed} · {Delta}";
}

public partial class MainShellViewModel
{
    private readonly SplitRoutes _routes = new();
    private readonly List<WireProfile> _profiles = [];
    private readonly Dictionary<Pop, (WireProfile Profile, Quality Sample)> _winners = [];
    private CancellationTokenSource? _watch, _hold, _trial;
    private Task _monitorTask = Task.CompletedTask, _ruleTask = Task.CompletedTask, _trialTask = Task.CompletedTask;
    private TaskCompletionSource<Pop>? _changed;
    private Pop? _current;
    private readonly SemaphoreSlim _routeGate = new(1);
    private long _lastAttempt;
    private string _routeGame = "";
    [ObservableProperty] private string ingress = "Waiting for game traffic";
    [ObservableProperty] private string routeFlag = "";
    [ObservableProperty] private string liveQuality = "Start monitoring before joining a match.";
    [ObservableProperty] private string matchDetail = "";
    [ObservableProperty] private string routeStatus = "Direct · No tunnel active";
    [ObservableProperty] private string relayStatus = "Two healthy alternatives required. Temporary blocks clear when you leave Routing.";
    [ObservableProperty] private bool autoReroute;
    [ObservableProperty] private bool monitoring;
    [ObservableProperty] private bool benchmarking;
    [ObservableProperty] private bool hasRelay;
    [ObservableProperty] private int improvementMs = 8;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasRouteResults))] private IReadOnlyList<RouteResult> routeResults = [];
    public bool HasRouteResults => RouteResults.Count > 0;
    public bool IsRoutingTabVisible => CurrentSection == ShellSection.Routing;


    partial void OnRouteStatusChanged(string value)
    {
        if (value.StartsWith("Measuring ", StringComparison.Ordinal)) return;
        int detail = value.IndexOf(" Could not connect to ", StringComparison.Ordinal);
        AppLog.Info("Routing", detail < 0 ? value : value[..detail]);
    }
    partial void OnRelayStatusChanged(string value) => AppLog.Info("Relay", value);

    private Pop[] Catalog() => SelectedGame != null && _activeServerDataService != null
        ? Pop.From(_activeServerDataService.GetServerData(), SelectedGame.Id) : [];

    partial void OnCurrentSectionChanged(ShellSection value)
    {
        if (value != ShellSection.Routing) CancelMonitor();
    }

    private void CancelMonitor()
    {
        AutoReroute = false;
        _watch?.Cancel();
        _hold?.Cancel();
        _trial?.Cancel();
    }

    [RelayCommand]
    private async Task ToggleMonitorAsync()
    {
        if (Monitoring)
        {
            CancelMonitor();
            await _monitorTask;
            LiveQuality = "Monitoring stopped.";
            return;
        }
        var pops = Catalog();
        if (pops.Length == 0) { LiveQuality = "Refresh the official Valve server list first."; return; }
        _watch = new CancellationTokenSource();
        Monitoring = true;
        AppLog.Info("Routing", OperatingSystem.IsWindows() ? "Starting ETW monitor." : "Starting conntrack monitor.");
        _monitorTask = MonitorAsync(pops, _watch.Token);
    }

    private async Task MonitorAsync(Pop[] pops, CancellationToken token)
    {
        var monitor = new RelayMonitor(SelectedGame!.Id, pops);
        var listener = OperatingSystem.IsWindows() ? Task.Run(() => KernelNetwork.Listen(monitor, token)) : null;
        var guard = new FailoverGuard();
        var samples = new Queue<int>();
        long last = 0;
        LiveQuality = "Listening for sustained UDP traffic to Valve relays…";
        try
        {
            while (!token.IsCancellationRequested)
            {
                await Task.Delay(1000, token);
                if (listener?.IsCompleted == true)
                {
                    await listener;
                    break;
                }
                var pop = await monitor.ReadAsync(token);
                long now = Environment.TickCount64;
                if (pop == null)
                {
                    if (now - last >= 5000)
                    {
                        _hold?.Cancel();
                        ResetIngress();
                        LiveQuality = "Listening for game traffic…";
                    }
                    continue;
                }
                last = now;
                if (pop != _current)
                {
                    guard = new();
                    samples.Clear();
                    _current = pop;
                    AppLog.Info("Routing", $"Ingress changed to {pop.Id}.");
                    _changed?.TrySetResult(pop);
                }
                Ingress = $"{pop.Name} · {pop.Id} · {(_routes.Active.ContainsKey(pop.Id) ? "Routed" : "Direct")}";
                RouteFlag = pop.Flag;
                HasRelay = true;
                MatchDetail = monitor.Details ?? "";
                var probe = await Probe(pop, 1, token);
                samples.Enqueue(probe.Ms);
                if (samples.Count > 20) samples.Dequeue();
                var live = Summarize(samples);
                LiveQuality = $"ICMP · {live} · {live.Jitter} ms jitter · {samples.Count} samples";
                if (AutoReroute && samples.Count >= 5 && guard.Sustained(live, now) &&
                    now - _lastAttempt > 60000 && RerouteCommand.CanExecute(null))
                {
                    AppLog.Info("Routing", "Automatic reroute triggered.");
                    RerouteCommand.Execute(null);
                }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) { AppLog.Failure("Routing", ex); LiveQuality = "Monitor unavailable. Check ETW access or install conntrack and check permissions."; }
        finally
        {
            CancelMonitor();
            if (listener != null) try { await listener; } catch (Exception) { }
            await _ruleTask;
            ResetIngress();
            _watch?.Dispose();
            _watch = null;
            Monitoring = false;
            AppLog.Info("Routing", "Monitor stopped.");
        }
    }

    private void ResetIngress()
    {
        if (_current != null) AppLog.Info("Routing", "Ingress flow ended.");
        _current = null;
        HasRelay = false;
        Ingress = "Waiting for game traffic";
        RouteFlag = MatchDetail = "";
    }

    private static Quality Summarize(IEnumerable<int> source)
    {
        var all = source.ToArray();
        var ok = all.Where(m => m >= 0).ToArray();
        int jitter = (int)ok.Zip(ok.Skip(1), (a, b) => Math.Abs(a - b)).DefaultIfEmpty().Average();
        return new Quality(ok.Length > 0 ? (int)Math.Round(ok.Average()) : -1, 100d * (all.Length - ok.Length) / all.Length, jitter);
    }

    private async Task<Quality> Probe(Pop pop, int count, CancellationToken token)
    {
        List<int> samples = [];
        for (int i = 0; i < count; i++)
        {
            token.ThrowIfCancellationRequested();
            var result = await _pingProbeService.SendPingAsync(IPAddress.Parse(pop.Addresses[0]), TimeSpan.FromMilliseconds(650), token);
            samples.Add(result.Success ? (int)result.RoundtripTimeMs : -1);
            if (i + 1 < count) await Task.Delay(125, token);
        }
        return Summarize(samples);
    }

    private async Task<Pop[]> OpenPops()
    {
        var result = await _firewallService.InspectOwnedRulesAsync(includeLegacy: true);
        if (!result.Succeeded || !result.IsFirewallAvailable) throw new IOException();
        var ips = result.Rules.Where(r => r.IsEnabled).SelectMany(r => r.RemoteAddresses).ToHashSet();
        return Catalog().Where(p => !p.Addresses.Any(ips.Contains)).ToArray();
    }

    [RelayCommand]
    private async Task RerouteAsync()
    {
        if (_current is not { } active || _watch == null || _watch.IsCancellationRequested || !_ruleTask.IsCompleted || Benchmarking || IsBusyOperation) return;
        var token = _watch.Token;
        _lastAttempt = Environment.TickCount64;
        try
        {
            AppLog.Info("Routing", $"Reroute requested for {active.Id}.");
            RelayStatus = "Checking alternative relays…";
            var available = (await OpenPops()).Where(p => p.Id != active.Id).ToArray();
            var checks = await Task.WhenAll(available.Select(async p => (Pop: p, Sample: await Probe(p, 3, token))));
            var open = (await OpenPops()).Select(p => p.Id).ToHashSet();
            token.ThrowIfCancellationRequested();
            if (_current != active || !open.Contains(active.Id) || IsBusyOperation ||
                !FailoverGuard.Safe(active, checks.Where(c => open.Contains(c.Pop.Id))))
            {
                RelayStatus = "Kept the current route. Need two other open relays with clean replies.";
                return;
            }
            _hold = CancellationTokenSource.CreateLinkedTokenSource(token);
            _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _ruleTask = TrackRule(active, _hold.Token);
        }
        catch (OperationCanceledException) { }
        catch (Exception) { RelayStatus = "Could not verify open relays. Check firewall access."; }
    }

    private async Task TrackRule(Pop active, CancellationToken token)
    {
        try
        {
            RelayStatus = $"Avoiding {active.Id} · watching for a new route";
            await FailoverGuard.Hold(active, RouteTools.Block, RouteTools.ClearBlock, _changed!.Task, token);
            RelayStatus = "Temporary block removed.";
        }
        catch (Exception) { RelayStatus = "Could not verify cleanup. Use Settings → Recovery."; }
        finally { _hold?.Dispose(); _hold = null; _changed = null; }
    }

    public async Task ImportProfilesAsync(IEnumerable<string> paths)
    {
        try
        {
            if (Benchmarking || AddingWarp) return;
            foreach (string path in paths)
            {
                if (_profiles.Count >= 6 || new FileInfo(path).Length > 32768 || !path.EndsWith(".conf", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException();
                string name = Path.GetFileNameWithoutExtension(path);
                if (name == WarpProfileGenerator.Name || _profiles.Any(p => p.Name == name))
                    throw new RouteError("Choose a different filename for each profile.");
                _profiles.Add(WireProfile.Parse(name, await File.ReadAllTextAsync(path)));
                UpdateProfiles();
                RouteStatus = "Profile ready. Compare paths between matches.";
            }
        }
        catch (RouteError ex) { RouteStatus = ex.Message; }
        catch (Exception) { RouteStatus = "Use up to six single-peer .conf files with an IPv4 address and endpoint."; }
    }

    [RelayCommand]
    private async Task CompareRoutesAsync()
    {
        if (!TunnelAvailable || _profiles.Count == 0 || Benchmarking || AddingWarp || IsPreviewMode) return;
        if (!SplitRoutes.MayCompare(_current != null, IsBusyOperation, !_ruleTask.IsCompleted))
        {
            RouteStatus = "Finish the match or current firewall change before comparing paths.";
            return;
        }
        Benchmarking = true;
        CancelMonitor();
        await _monitorTask;
        _trial = new();
        _trialTask = Compare(_trial.Token);
        await _trialTask;
        Benchmarking = false;
        _trial.Dispose();
        _trial = null;
    }

    private async Task<bool> DetectMatchAsync(CancellationToken token)
    {
        if (!OperatingSystem.IsWindows()) return false;
        var pops = Catalog();
        if (pops.Length == 0 || SelectedGame == null) throw new RouteError("Refresh the official Valve catalog first.");
        RouteStatus = "Checking for match traffic…";
        using var check = CancellationTokenSource.CreateLinkedTokenSource(token);
        var monitor = new RelayMonitor(SelectedGame.Id, pops);
        var listener = Task.Run(() => KernelNetwork.Listen(monitor, check.Token));
        try
        {
            await Task.Delay(2300, token);
            if (listener.IsCompleted) throw new RouteError("Could not check for match traffic. Check ETW permissions.");
            return await monitor.ReadAsync(token) != null;
        }
        finally
        {
            check.Cancel();
            try { await listener; }
            catch (Exception) { RouteStatus = "ETW was unavailable. Your routes are unchanged."; }
        }
    }

    private async Task Compare(CancellationToken token)
    {
        await _routeGate.WaitAsync();
        try
        {
            try
            {
                if (await DetectMatchAsync(token))
                {
                    RouteStatus = "Match traffic detected. Compare paths after your match.";
                    return;
                }
            }
            catch (RouteError error) { RouteStatus = error.Message; return; }
            catch (OperationCanceledException) { RouteStatus = "Comparison canceled."; return; }
            await _routes.Clear(recover: OperatingSystem.IsWindows());
            _winners.Clear();
            foreach (var server in AllServers) server.RouteSummary = "";
            RouteResults = [];
            _routeGame = SelectedGame?.Id ?? "";
            var pops = await OpenPops();
            if (pops.Length == 0) throw new IOException();
            async Task<Quality[]> Measure() => await Task.WhenAll(pops.Select(p => Probe(p, 10, token)));
            RouteStatus = "Measuring direct paths…";
            AppLog.Info("Routing", $"Comparing {pops.Length} POPs with {_profiles.Count} profiles.");
            var direct = await Measure();
            var rows = new List<RouteResult>();
            var skipped = new List<string>();
            foreach (var profile in _profiles.ToArray())
            {
                token.ThrowIfCancellationRequested();
                RouteStatus = $"Measuring {profile.Name}…";
                try { await _routes.Connect(profile, _profiles.IndexOf(profile), pops, token); }
                catch (IOException) when (_profiles.Count > 1 && !token.IsCancellationRequested)
                {
                    // Never try the next profile until teardown is confirmed.
                    await _routes.Clear(recover: OperatingSystem.IsWindows());
                    skipped.Add(profile.Name);
                    continue;
                }
                await Probe(pops[0], 1, token);
                var routed = await Measure();
                await _routes.Clear();
                for (int i = 0; i < pops.Length; i++)
                {
                    var pop = pops[i];
                    var sample = routed[i];
                    if (sample.Beats(direct[i], ImprovementMs) && (!_winners.TryGetValue(pop, out var best) ||
                        sample.Ms < best.Sample.Ms || sample.Ms == best.Sample.Ms && sample.Loss < best.Sample.Loss))
                        _winners[pop] = (profile, sample);
                    var delta = sample.Ms < 0 || direct[i].Ms < 0 ? "—" : $"{sample.Ms - direct[i].Ms:+0;-0;0} ms";
                    rows.Add(new(pop.Id, pop.Name, profile.Name, direct[i].ToString(), sample.ToString(), delta, "Direct"));
                }
            }
            token.ThrowIfCancellationRequested();
            if (rows.Count == 0) throw new RouteError("No profile connected. Check the endpoints or import another .conf.");
            RouteResults = rows;
            await ActivateWinners(token);
            AppLog.Info("Routing", $"Benchmark complete: {_routes.Active.Count} routed, {pops.Length - _routes.Active.Count} direct, {skipped.Count} failed profiles.");
            if (skipped.Count > 0) RouteStatus += $" Could not connect to {string.Join(", ", skipped)}.";
            if (PartyActive) await RefreshPartyPingsAsync();
        }
        catch (Exception error)
        {
            _winners.Clear();
            try
            {
                await _routes.Clear();
                RouteStatus = error switch
                {
                    RouteError e => e.Message,
                    OperationCanceledException => "Comparison stopped. No tunnel active.",
                    _ => "Comparison stopped. Check WireGuard, administrator access and profile settings."
                };
            }
            catch (Exception) { RouteStatus = "Check Settings → Recovery to clear routes."; }
        }
        finally { UpdateProfiles(); _routeGate.Release(); }
    }

    private async Task ActivateWinners(CancellationToken token = default)
    {
        var open = (await OpenPops()).Select(p => p.Id).ToHashSet();
        await _routes.ApplyAsync(_winners, open, _profiles, token);
        UpdateProfiles();
        RouteStatus = _routes.Active.Count > 0 ? $"{_routes.Active.Count} POPs routed · Direct for all others" :
            "No open POP met the improvement threshold. Staying direct.";
        RouteResults = RouteResults.Select(row => row with
        {
            Active = _routes.Active.GetValueOrDefault(row.Pop)?.Name ?? "Direct"
        }).ToArray();
        foreach (var row in AllServers)
        {
            var ids = _winners.Keys.Where(p => row.RelayModels.Any(r => p.Addresses.Contains(r.IPv4))).Select(p => p.Id);
            var result = RouteResults.FirstOrDefault(r => ids.Contains(r.Pop) && r.Path == r.Active);
            row.RouteSummary = result != null ? $"{result.Delta} · {result.Path}" : RouteResults.Count == 0 ? "" : "Direct";
            row.RouteDetail = result?.Comparison ?? row.RouteSummary;
        }
    }

    private async Task SyncRoutes()
    {
        if (_winners.Count == 0 || SelectedGame?.Id != _routeGame) return;
        await _routeGate.WaitAsync();
        try { await ActivateWinners(); }
        catch (Exception)
        {
            RouteStatus = "Route update failed. Check Settings → Recovery.";
            try { await _routes.Clear(); } catch (Exception) { }
        }
        finally { _routeGate.Release(); }
    }

    [RelayCommand]
    private Task ResetRoutingAsync() => DisconnectRoutes(true);

    [RelayCommand]
    private Task DisconnectRoutingAsync() => DisconnectRoutes(false);

    private async Task DisconnectRoutes(bool recover)
    {
        CancelMonitor();
        await Task.WhenAll(_monitorTask, _trialTask, _ruleTask);
        await _routeGate.WaitAsync();
        try
        {
            _winners.Clear();
            _routeGame = "";
            RouteResults = [];
            foreach (var row in AllServers) row.RouteSummary = "";
            AppLog.Info("Recovery", $"Clearing routes, reset={recover}.");
            await _routes.Clear(recover);
            if (recover)
            {
                await RouteTools.ClearBlock();
                RecoveryHint = "No ServerPicker+ split-route tunnels remain.";
            }
            UpdateProfiles();
            RouteStatus = "Direct · No tunnel active";
            if (recover) AddToast("Routing reset", "Removed ServerPicker+ temporary routes.", ToastSeverity.Success);
        }
        catch (Exception)
        {
            AppLog.Error("Recovery", "Split-route reset failed.");
            RouteStatus = "Reset failed. Check adapter and firewall permissions.";
            AddToast("Check routing", RouteStatus, ToastSeverity.Error);
        }
        finally { _routeGate.Release(); }
    }
}
