using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ServerPickerX.Models;
using ServerPickerX.Services.Party;

namespace ServerPickerX.ViewModels;

public sealed record PartyMember(string Id, string DisplayName, bool IsHost, bool SyncPaused, bool CanTransfer);

public partial class MainShellViewModel
{
    private PartySession _session = new();
    internal Func<string, string, IPartyConnection> ConnectParty { get; set; } = (name, version) => new PartyConnection(name, version);
    private IPartyConnection? _connection;
    private PartyFirewall? _partyRules;
    private Task? _partyLifetime;
    private readonly SemaphoreSlim _syncGate = new(1, 1);
    private bool _leaving;
    private bool _creating;
    private long _published;
    private PartyMember? _transferTarget;

    public bool IsPartyTabVisible => CurrentSection == ShellSection.Party;
    public ObservableCollection<PartyMember> Members { get; } = [];
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreatePartyCommand), nameof(JoinPartyCommand))]
    [NotifyPropertyChangedFor(nameof(HasValidPartyName))]
    private string partyDisplayName = "";
    [ObservableProperty] private string inviteInput = "";
    [ObservableProperty] private string partyCode = "";
    [ObservableProperty] private string inviteLink = "";
    [ObservableProperty] private string partySummary = "";
    [ObservableProperty] private string partyStatus = "";
    [ObservableProperty] private string transferPrompt = "";
    [ObservableProperty] private bool showTransferPrompt;
    [ObservableProperty] private bool partyActive;
    [ObservableProperty] private bool showOptimal;
    [RelayCommand] private void ShowOverview() => ShowOptimal = false;
    [RelayCommand] private void ShowRecommendations() => ShowOptimal = true;
    [ObservableProperty] private bool partyConnecting;
    [ObservableProperty] private bool partyHost;
    [ObservableProperty] private string pauseLabel = "Pause Sync";
    [ObservableProperty] private bool canEditRules = true;
    [ObservableProperty] private bool restorePending;
    public event Action<string>? CopyPartyText;

    partial void OnPartyDisplayNameChanged(string value) => PersistSetting(s => s.party_display_name = value);

    partial void OnCanEditRulesChanged(bool value)
    {
        NotifyFirewallActionCommandStates();
        UseOnlyThisServerCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(UseHint));
        OnPropertyChanged(nameof(ToggleHint));
        ApplyPartyServerCommand.NotifyCanExecuteChanged();
        BlockSingleServerCommand.NotifyCanExecuteChanged();
        UnblockSingleServerCommand.NotifyCanExecuteChanged();
        ApplyPresetFromDashboardCommand.NotifyCanExecuteChanged();
        ApplySelectedPresetCommand.NotifyCanExecuteChanged();
        SaveAndApplyPresetCommand.NotifyCanExecuteChanged();
    }

    public void OpenInvite(string code)
    {
        if (PartyProtocol.Normalize(code) is not { } valid) return;
        InviteInput = valid;
        _ = NavigateToSectionAsync(ShellSection.Party);
        PartyStatus = PartyActive ? "Leave this party before joining another." : "Review the invite and click Join Party to sync.";
    }

    [RelayCommand] private void CopyInvite() => CopyPartyText?.Invoke(InviteLink);
    [RelayCommand] private void CopyCode() => CopyPartyText?.Invoke(PartyCode);
    public bool HasValidPartyName => PartyProtocol.ValidName(PartyDisplayName);

    [RelayCommand(CanExecute = nameof(HasValidPartyName))] private void CreateParty() => StartParty(null);

    [RelayCommand(CanExecute = nameof(HasValidPartyName))]
    private void JoinParty()
    {
        if (PartyProtocol.Normalize(InviteInput) is not { } code)
        {
            PartyStatus = "Check the six characters or paste the full invite link.";
            return;
        }
        StartParty(code);
    }

    private void StartParty(string? code)
    {
        if (RestorePending || PartyActive || PartyConnecting || IsBusyOperation || IsResettingApp || _leaving) return;
        if (!HasValidPartyName)
        {
            PartyStatus = "Enter a display name up to 32 characters.";
            return;
        }
        string name = PartyDisplayName.Trim();
        _creating = code == null;
        _session = new PartySession();
        _published = 0;
        _partyRules ??= new PartyFirewall(_firewallService);
        _connection = ConnectParty(name, AppVersion);
        _partyLifetime = RunPartyAsync(code, _connection);
    }

    private async Task RunPartyAsync(string? code, IPartyConnection connection)
    {
        AppLog.Info("Party", code == null ? "Creating room." : "Joining room.");
        PartyConnecting = true;
        CanEditRules = false;
        PartyStatus = "Connecting…";
        string reason = "Left the party.";
        try
        {
            await _partyRules!.CaptureAsync();
            AppLog.Info("Party", "Captured pre-party firewall snapshot.");
            await connection.RunAsync(code, ReceivePartyAsync, message =>
            {
                CanEditRules = false;
                ResetPartyPings();
                PartyStatus = message;
                RecordActivity("Party", message, ToastSeverity.Warning);
            });
        }
        catch (Exception ex)
        {
            if (!_leaving)
            {
                reason = ex is IOException or ArgumentException ? ex.Message : "Party connection failed.";
                await _logger.LogWarningAsync($"Party ended ({ex.GetType().Name}).");
            }
        }
        finally
        {
            _connection = null;
            ResetPartyPings();
            ShowOptimal = ShowKickAllPrompt = CanKickAll = false;
            _leaving = true;
            CanEditRules = false;
            await RestorePartyAsync(reason);
            Members.Clear();
            PartyCode = InviteLink = PartySummary = "";
            PartyHost = PartyActive = PartyConnecting = ShowTransferPrompt = false;
            _leaving = false;
            CanEditRules = !_partyRules!.HasSnapshot;
        }
    }

    private async Task RestorePartyAsync(string reason)
    {
        await _syncGate.WaitAsync();
        try
        {
            while (IsBusyOperation) await Task.Delay(50);
            await DisconnectRoutes(false);
            if (_partyRules?.HasSnapshot == true)
            {
                await _partyRules.RestoreAsync();
                AppLog.Info("Party", "Restored pre-party rules.");
                reason += " Restored your previous rules.";
                await RefreshServerFirewallStatesAsync();
                await RefreshGlobalOwnershipCountsAsync();
            }
            RestorePending = false;
            PartyStatus = reason;
            AppLog.Info("Party", "Disconnected.");
            RecordActivity("Party", reason, ToastSeverity.Info);
            AddToast("Party", reason, ToastSeverity.Info);
        }
        catch (Exception ex)
        {
            RestorePending = true;
            PartyStatus = reason + " Couldn't restore your rules. Check firewall access and retry.";
            RecordActivity("Party", PartyStatus, ToastSeverity.Error);
            AddToast("Party", PartyStatus, ToastSeverity.Error);
            AppLog.Error("Party", $"Restoring firewall snapshot failed ({ex.GetType().Name}).");
        }
        finally { _syncGate.Release(); }
    }

    [RelayCommand]
    private async Task LeavePartyAsync()
    {
        if (_connection != null && !_leaving)
        {
            _leaving = true;
            CanEditRules = false;
            AppLog.Info("Party", "Leaving room.");
            await _connection.LeaveAsync();
        }
        if (_partyLifetime != null) await _partyLifetime;
        if (_partyRules?.HasSnapshot == true)
        {
            await RestorePartyAsync("Left the party.");
            CanEditRules = !_partyRules.HasSnapshot;
        }
    }

    private async Task ReceivePartyAsync(JsonElement msg)
    {
        if (_leaving || _connection == null) return;
        switch (msg.GetProperty("type").GetString())
        {
            case "joined":
                AppLog.Info("Party", "Connected.");
                _session.Id = msg.GetProperty("id").GetString()!;
                string code = PartyProtocol.Normalize(msg.GetProperty("code").GetString())!;
                PartyCode = code.Insert(3, "-");
                InviteLink = PartyProtocol.LinkPrefix + code;
                PartyStatus = "Connected.";
                RecordActivity("Party", PartyStatus, ToastSeverity.Info);
                if (_session.Paused) await SendPauseAsync();
                break;
            case "roster_update":
                bool changed = _session.SetHost(msg.GetProperty("hostId").GetString()!);
                bool first = !PartyActive;
                PartyHost = _session.IsHost;
                PartyActive = true;
                PartyConnecting = false;
                Members.Clear();
                foreach (var m in msg.GetProperty("members").EnumerateArray())
                {
                    bool host = m.GetProperty("isHost").GetBoolean();
                    Members.Add(new(m.GetProperty("id").GetString()!, m.GetProperty("displayName").GetString()!,
                        host, m.GetProperty("syncPaused").GetBoolean(), PartyHost && !host));
                }
                CanKickAll = PartyHost && Members.Any(m => !m.IsHost);
                // A changed roster needs a fresh confirmation.
                ShowKickAllPrompt = false;
                if (_transferTarget != null && !Members.Contains(_transferTarget)) ShowTransferPrompt = false;
                UpdatePartyPings();
                string hostName = Members.FirstOrDefault(m => m.IsHost)?.DisplayName ?? "Reconnecting…";
                PartySummary = $"{PartyCode}   ·   {Members.Count}/12   ·   Host: {hostName}";
                if (changed)
                {
                    ShowTransferPrompt = false;
                    AppLog.Info("Party", $"Host changed, local host={PartyHost}.");
                    RecordActivity("Party", $"Host changed to {hostName}.", ToastSeverity.Info);
                    if (!first && _session.Latest != null) await SyncLatestAsync();
                }
                UpdateRuleAccess();
                if (first && _creating && PartyHost) await PublishPartyAsync();
                break;
            case "state_update":
                var state = PartyProtocol.ParseState(msg);
                if (state == null || _definitionProvider.GetServerDefinitionById(state.GameId)?.Id != state.GameId)
                {
                    AppLog.Warn("Party", "Skipped invalid state_update.");
                    WarnParty("Ignored an invalid party selection or unknown game.");
                    return;
                }
                if (_session.Latest?.GameId != state.GameId && state.Revision > (_session.Latest?.Revision ?? 0)) ResetPartyPings();
                if (_session.Receive(state)) await SyncLatestAsync();
                else AppLog.Info("Party", $"Skipped state_update {state.Revision}, paused={_session.Paused}.");
                break;
            case "refresh_pings":
                BeginPartyRefresh(msg);
                break;
            case "party_pings_update":
                ReadPartyPings(msg);
                break;
            case "error":
                WarnParty(msg.TryGetProperty("message", out var reason) && reason.GetString() is { Length: > 0 and <= 100 } text
                    ? text : "Party request rejected. Check who is hosting.");
                break;
        }
    }

    private void UpdateRuleAccess()
    {
        PauseLabel = _session.Paused ? "Resume Sync" : "Pause Sync";
        CanEditRules = !_leaving && (PartyHost || _session.Paused);
    }

    private void WarnParty(string message)
    {
        AppLog.Warn("Party", "Sync warning.");
        PartyStatus = message;
        RecordActivity("Party", message, ToastSeverity.Warning);
        AddToast("Party", message, ToastSeverity.Warning);
    }

    private async Task SyncLatestAsync()
    {
        await _syncGate.WaitAsync();
        try
        {
            while (IsBusyOperation && !_leaving) await Task.Delay(50);
            if (_leaving || _session.Paused || _session.Latest is not { } state) return;
            var game = _gameCatalog.GetGameById(state.GameId);
            var definition = _definitionProvider.GetServerDefinitionById(state.GameId);
            if (game == null || definition == null) throw new InvalidDataException();
            CanEditRules = false;
            if (SelectedGame?.Id != game.Id || AllServers.Count == 0 || IsLoadingServers)
                await SelectGameInternalAsync(game, false, true);
            if (_leaving || _session.Paused) return;
            if (SelectedGame?.Id != state.GameId || AllServers.Count == 0 || _activeServerDataService == null)
                throw new InvalidDataException();
            var catalog = _activeServerDataService.GetServerData();
            await _partyRules!.ApplyAsync(state, definition, catalog);
            AppLog.Info("Party", $"Applied state_update {state.Revision}, blocked={state.BlockedClusterIds.Length}.");
            await SyncRoutes();
            await RefreshServerFirewallStatesAsync();
            PartyStatus = $"Synced {game.DisplayName} · {state.BlockedClusterIds.Length} blocked.";
            RecordActivity("Party", PartyStatus, ToastSeverity.Success);
        }
        catch (InvalidDataException) { WarnParty("Ignored unknown game or relay IDs. Refresh the server list and resume sync."); }
        catch (Exception ex)
        {
            WarnParty("Sync failed. Check firewall access and resume sync.");
            AppLog.Failure("Party", ex);
        }
        finally
        {
            UpdateRuleAccess();
            _syncGate.Release();
        }
    }

    private Task<FirewallOperationResult> UnblockDashboardAsync(IReadOnlyList<ServerModel> targets)
    {
        var game = SelectedGame!;
        if (PartyActive && _partyRules != null && _activeServerDataService != null &&
            _definitionProvider.GetServerDefinitionById(game.Id) is { } definition)
            return _partyRules.UnblockAsync(definition, _activeServerDataService.GetServerData(), targets);

        return _firewallService.UnblockServersAsync(game.Id, game.GameMode, targets);
    }

    private async Task FinishFirewallOperationAsync()
    {
        try { await SyncRoutes(); await PublishPartyAsync(); }
        finally { IsBusyOperation = false; }
    }

    private async Task PublishPartyAsync()
    {
        if (!PartyHost || _connection == null || _leaving || SelectedGame == null ||
            _activeServerDataService == null || AllServers.Count == 0) return;
        try
        {
            string game = SelectedGame.Id;
            string[] ids = await _partyRules!.ReadBlockedAsync(game, _activeServerDataService.GetServerData());
            var clusters = new JsonArray();
            foreach (var server in PartyClusters(_activeServerDataService.GetServerData().UnclusteredServers))
                clusters.Add((JsonNode?)JsonValue.Create(server.Name));
            var blocked = new JsonArray();
            foreach (string id in ids) blocked.Add((JsonNode?)JsonValue.Create(id));
            if (_connection != null && await _connection.SendAsync(new JsonObject
            {
                ["type"] = "state_update", ["gameId"] = game, ["revision"] = ++_published, ["blockedClusterIds"] = blocked, ["clusterIds"] = clusters
            }))
                RecordActivity("Party", $"Shared {game} rules with the party.", ToastSeverity.Info);
            else WarnParty("Could not share the current selection.");
        }
        catch (IOException ex) { WarnParty(ex.Message); }
    }

    private Task<bool> SendPauseAsync() => _connection!.SendAsync(new JsonObject
        { ["type"] = "pause_status", ["syncPaused"] = _session.Paused });

    [RelayCommand]
    private async Task TogglePartyPauseAsync()
    {
        if (PartyHost || _connection == null || _leaving || IsBusyOperation) return;
        _session.Paused = !_session.Paused;
        AppLog.Info("Party", $"Pause Sync={_session.Paused}.");
        CanEditRules = false;
        await SendPauseAsync();
        if (!_session.Paused) await SyncLatestAsync();
        else
        {
            await _syncGate.WaitAsync();
            _syncGate.Release();
            PartyStatus = "Sync paused. You can edit your rules until you resume.";
            RecordActivity("Party", PartyStatus, ToastSeverity.Info);
        }
        UpdateRuleAccess();
    }

    [RelayCommand]
    private void RequestTransfer(PartyMember member)
    {
        if (!PartyHost || !member.CanTransfer || !Members.Contains(member)) return;
        ShowKickAllPrompt = false;
        _transferTarget = member;
        TransferPrompt = $"Make {member.DisplayName} host? Their changes will sync to everyone.";
        ShowTransferPrompt = true;
    }

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(RequestKickAllCommand))] private bool canKickAll;
    [ObservableProperty] private bool showKickAllPrompt;

    [RelayCommand]
    private async Task KickAsync(PartyMember member)
    {
        if (!PartyHost || _connection == null || _leaving || !member.CanTransfer || !Members.Contains(member)) return;
        ShowTransferPrompt = false;
        await _connection.SendAsync(new JsonObject { ["type"] = "kick", ["targetMemberId"] = member.Id });
    }

    [RelayCommand(CanExecute = nameof(CanKickAll))]
    private void RequestKickAll()
    {
        if (!CanKickAll || !PartyHost) return;
        ShowTransferPrompt = false;
        ShowKickAllPrompt = true;
    }

    [RelayCommand] private void CancelKickAll() => ShowKickAllPrompt = false;

    [RelayCommand]
    private async Task ConfirmKickAllAsync()
    {
        if (!ShowKickAllPrompt || !CanKickAll || !PartyHost || _connection == null || _leaving) return;
        ShowKickAllPrompt = false;
        await _connection.SendAsync(new JsonObject { ["type"] = "kick_all" });
    }

    [RelayCommand] private void CancelTransfer() => ShowTransferPrompt = false;

    [RelayCommand]
    private async Task ConfirmTransferAsync()
    {
        ShowTransferPrompt = false;
        if (!PartyHost || _connection == null || _transferTarget == null || IsBusyOperation) return;
        await _connection.SendAsync(new JsonObject { ["type"] = "transfer_host", ["targetMemberId"] = _transferTarget.Id });
    }
}
