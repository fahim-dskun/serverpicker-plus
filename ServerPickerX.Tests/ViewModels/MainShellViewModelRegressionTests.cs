using Avalonia.Media;
using Moq;
using ServerPickerX.Helpers;
using ServerPickerX.Models;
using ServerPickerX.Services.Audio;
using ServerPickerX.Services.Games;
using ServerPickerX.Services.Lifecycle;
using ServerPickerX.Services.Localizations;
using ServerPickerX.Services.Loggers;
using ServerPickerX.Services.MessageBoxes;
using ServerPickerX.Services.Network;
using ServerPickerX.Services.Presets;
using ServerPickerX.Services.Processes;
using ServerPickerX.Services.Recovery;
using ServerPickerX.Services.Servers;
using ServerPickerX.Services.SystemFirewalls;
using ServerPickerX.Services.Themes;
using ServerPickerX.Services.Versions;
using ServerPickerX.Settings;
using ServerPickerX.ViewModels;
using ServerPickerX.Services.Party;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Net;
using System.Net.Http;
using Xunit;

namespace ServerPickerX.Tests.ViewModels
{
    [Collection("AppPaths")]
    public class MainShellViewModelRegressionTests : IDisposable
    {
        private readonly string _tempDir;

        public MainShellViewModelRegressionTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), $"spplus-shell-tests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(_tempDir);
            AppPaths.SetOverrideDataDirectory(_tempDir);
        }

        public void Dispose()
        {
            AppPaths.SetOverrideDataDirectory(null);
            try
            {
                if (Directory.Exists(_tempDir))
                {
                    Directory.Delete(_tempDir, recursive: true);
                }
            }
            catch
            {
            }
        }

        private sealed class FakePing : IPingProbeService
        {
            public Task<PingProbeResult> SendPingAsync(IPAddress address, TimeSpan timeout, CancellationToken cancellationToken = default)
                => Task.FromResult(new PingProbeResult(true, 18));
        }

        private (MainShellViewModel Vm, MockFirewallService Firewall, JsonSetting Settings, Mock<IAudioFeedbackService> Audio) CreateShell(
            bool rememberLastGame = false,
            bool restoreLastPreset = false, PartyWire? wire = null)
        {
            var logger = new Mock<ILoggerService>();
            var msgBox = new Mock<IMessageBoxService>();
            var loc = new Mock<ILocalizationService>();
            loc.Setup(l => l.SetLanguage(It.IsAny<string>())).Returns(Task.CompletedTask);
            var process = new Mock<IProcessService>();
            var audio = new Mock<IAudioFeedbackService>();

            var settings = new JsonSetting(msgBox.Object, logger.Object, Path.Combine(_tempDir, "settings.json"))
            {
                remember_last_game = rememberLastGame,
                restore_last_preset_on_startup = restoreLastPreset
            };

            var defsPath = Path.Combine(_tempDir, "ServerDefinitions.json");
            var defProvider = new ServerDefinitionProvider(logger.Object, defsPath);
            var catalog = new GameCatalogService(defProvider);
            var dataFactory = new ServerDataServiceFactory(defProvider, logger.Object, msgBox.Object, new HttpClient(), useMockData: true);
            var ownership = new FirewallOwnershipService();
            var firewall = new MockFirewallService(ownership);
            var ping = new FakePing();
            var presetSvc = new PresetManagementService(settings, defProvider);
            var diagSvc = new MockNetworkDiagnosticsService(firewall);
            var repairSvc = new MockNetworkRepairService(firewall);
            var resetSvc = new ApplicationResetService(firewall, settings, logger.Object, defsPath, AppPaths.GetLogsDirectory(), AppPaths.GetBackupsDirectory());
            var lifecycle = new AppLifecycleCoordinator(firewall, settings, logger.Object);
            var versionSvc = new Mock<IVersionService>();
            versionSvc.Setup(v => v.CheckForUpdatesAsync(false, default)).ReturnsAsync(new VersionCheckResult());

            var vm = new MainShellViewModel(
                settings,
                catalog,
                dataFactory,
                firewall,
                ownership,
                ping,
                presetSvc,
                audio.Object,
                diagSvc,
                repairSvc,
                resetSvc,
                lifecycle,
                versionSvc.Object,
                loc.Object,
                process.Object,
                logger.Object,
                defProvider);

            if (wire != null) vm.ConnectParty = (_, _) => wire;
            return (vm, firewall, settings, audio);
        }

        private sealed class PartyWire : IPartyConnection
        {
            public List<JsonObject> Sent { get; } = [];
            private readonly TaskCompletionSource _end = new();
            private Func<JsonElement, Task>? _receive;

            public Task RunAsync(string? code, Func<JsonElement, Task> receive, Action<string> status)
            {
                _receive = receive;
                return _end.Task;
            }

            public Task<bool> SendAsync(JsonObject message)
            {
                Sent.Add(message);
                return Task.FromResult(true);
            }

            public Task LeaveAsync() { _end.TrySetResult(); return Task.CompletedTask; }
            public void Remove() => _end.TrySetException(new IOException("The host removed you from the party."));
            public async Task Frame(object message)
            {
                Assert.NotNull(_receive);
                await _receive(JsonSerializer.SerializeToElement(message));
            }

            public async Task Open(bool host)
            {
                await Frame(new { type = "joined", id = "local", code = "ABC234" });
                await Frame(new
                {
                    type = "roster_update", hostId = host ? "local" : "other",
                    members = new[]
                    {
                        new { id = "local", displayName = "Me", isHost = host, syncPaused = false },
                        new { id = "other", displayName = "Someone", isHost = !host, syncPaused = false }
                    }
                });
                await Frame(new { type = "state_update", revision = 1, gameId = "cs2", blockedClusterIds = new[] { "lax" } });
                await Frame(new { type = "refresh_pings", gameId = "cs2", round = 7 });
                await Frame(new
                {
                    type = "party_pings_update", gameId = "cs2", round = 7,
                    pings = new { local = new { lax = 90, fra = 95 }, other = new { lax = 145, fra = 85 } }
                });
            }
        }

        [Fact]
        public async Task DisplayNameRequiredAndSettingsSearchDropsRemovedEntries()
        {
            var (vm, _, _, _) = CreateShell();
            await vm.InitializeAsync(initialGameId: "cs2");
            Assert.Equal(JsonSetting.DefaultPartyName, vm.PartyDisplayName);
            foreach (var blank in new[] { "", "    ", "\t", "a\rb", new string('x', 33) })
            {
                vm.PartyDisplayName = blank;
                Assert.False(vm.JoinPartyCommand.CanExecute(null));
                Assert.False(vm.CreatePartyCommand.CanExecute(null));
            }
            vm.PartyDisplayName = "  Dskun  ";
            Assert.True(vm.JoinPartyCommand.CanExecute(null));
            Assert.True(vm.CreatePartyCommand.CanExecute(null));
            foreach (var query in new[] { "party server", "upstream", "third-party dependencies" })
            {
                vm.SettingsSearchText = query;
                Assert.Equal("No matching setting section", vm.SettingsSearchHint);
            }
            vm.SettingsSearchText = "include beta updates";
            Assert.Equal("Jumped to General", vm.SettingsSearchHint);
            vm.SettingsSearchText = "updates on startup";
            Assert.Equal("Jumped to General", vm.SettingsSearchHint);
        }

        [Fact]
        public async Task DashboardSelectionAndContextMenuRespectCheckedRows()
        {
            var (vm, _, settings, _) = CreateShell();
            await vm.InitializeAsync(initialGameId: "cs2");
            var a = vm.AllServers[0];
            var b = vm.AllServers[1];
            var c = vm.AllServers[2];
            a.IsSelected = b.IsSelected = true;
            await vm.UseSelectedCommand.ExecuteAsync(null);
            Assert.Equal(2, vm.UnblockedServerCount);
            Assert.Equal(ServerFirewallState.Blocked, c.FirewallState);
            b.IsSelected = false;
            c.IsSelected = true;
            await vm.ToggleSelectedCommand.ExecuteAsync(null);
            Assert.Equal(ServerFirewallState.Unblocked, b.FirewallState);
            Assert.Equal(ServerFirewallState.Unblocked, c.FirewallState);
            Assert.Equal(ServerFirewallState.Blocked, a.FirewallState);
            await vm.UseOnlyThisServerCommand.ExecuteAsync(a);
            Assert.Equal(2, vm.UnblockedServerCount);
            Assert.Equal(ServerFirewallState.Blocked, b.FirewallState);
            await vm.UseOnlyThisServerCommand.ExecuteAsync(b);
            Assert.Equal(1, vm.UnblockedServerCount);
            Assert.True(b.IsSelected);
            Assert.False(c.IsSelected);
            vm.IncludeBetaUpdates = true;
            Assert.True(settings.IncludeBetaUpdates);
        }

        [Fact]
        public async Task HostCanApplyRecommendationsAndConfirmOrCancelKickAll()
        {
            var wire = new PartyWire();
            var (vm, rules, _, _) = CreateShell(wire: wire);
            await vm.InitializeAsync(initialGameId: "cs2");
            vm.CreatePartyCommand.Execute(null);
            await wire.Open(true);
            Assert.Contains(wire.Sent, s => s["type"]!.ToString() == "ping_update" && s["pings"]!["fra"]!.GetValue<int>() == 18);
            Assert.Equal("fra", vm.Recommendations[0].Server.Name);
            await vm.ApplyPartyServerCommand.ExecuteAsync(vm.Recommendations[0]);
            var published = wire.Sent.Last(s => s["type"]!.ToString() == "state_update");
            Assert.Equal(vm.AllServers.Count - 1, published["blockedClusterIds"]!.AsArray().Count);
            Assert.DoesNotContain(await rules.GetOwnedRulesAsync(), r => r.ServerKey == "fra");
            vm.Recommendations[0].Selected = vm.Recommendations[1].Selected = true;
            Assert.True(vm.HasPartyPicks);
            await vm.ApplyPartyPicksCommand.ExecuteAsync(null);
            var ids = wire.Sent.Last(s => s["type"]!.ToString() == "state_update")["blockedClusterIds"]!.AsArray();
            Assert.Equal(vm.AllServers.Count - 2, ids.Count);
            Assert.DoesNotContain(ids, x => x!.ToString() is "fra" or "lax");
            Assert.True(vm.CanKickAll);
            await vm.KickCommand.ExecuteAsync(vm.Members.Single(m => !m.IsHost));
            Assert.Equal("other", wire.Sent.Last(s => s["type"]!.ToString() == "kick")["targetMemberId"]!.ToString());
            vm.RequestKickAllCommand.Execute(null);
            Assert.True(vm.ShowKickAllPrompt);
            vm.CancelKickAllCommand.Execute(null);
            await vm.ConfirmKickAllCommand.ExecuteAsync(null);
            Assert.DoesNotContain(wire.Sent, m => m["type"]!.ToString() == "kick_all");
            vm.RequestKickAllCommand.Execute(null);
            await vm.ConfirmKickAllCommand.ExecuteAsync(null);
            Assert.Single(wire.Sent, m => m["type"]!.ToString() == "kick_all");
            await wire.Frame(new { type = "roster_update", hostId = "local", members = new[] {
                new { id = "local", displayName = "Me", isHost = true, syncPaused = false } } });
            Assert.False(vm.CanKickAll);
            Assert.False(vm.RequestKickAllCommand.CanExecute(null));
            await vm.LeavePartyCommand.ExecuteAsync(null);
            Assert.Empty(await rules.GetOwnedRulesAsync());
        }

        [Fact]
        public async Task KickedMemberRestoresRulesAndClearsReadOnlyPingRows()
        {
            var wire = new PartyWire();
            var (vm, rules, _, _) = CreateShell(wire: wire);
            await vm.InitializeAsync(initialGameId: "cs2");
            var fra = vm.AllServers.Single(s => s.Name == "fra");
            await rules.BlockServersAsync("cs2", "Counter Strike 2", [fra]);
            vm.InviteInput = "ABC234";
            vm.JoinPartyCommand.Execute(null);
            await wire.Open(false);
            Assert.False(vm.CanKickAll);
            Assert.Contains("Someone    85 ms", fra.PartyPingDetails);
            Assert.False(vm.ApplyPartyServerCommand.CanExecute(vm.Recommendations[0]));
            await vm.KickCommand.ExecuteAsync(vm.Members[0]);
            await vm.ConfirmKickAllCommand.ExecuteAsync(null);
            Assert.DoesNotContain(wire.Sent, m => m["type"]!.ToString() is "kick" or "kick_all");
            Assert.Equal("lax", Assert.Single(await rules.GetOwnedRulesAsync()).ServerKey);
            await wire.Frame(new { type = "party_pings_update", gameId = "cs2", round = 6, pings = new { } });
            Assert.Equal(2, vm.Recommendations.Count);
            wire.Remove();
            for (int i = 0; i < 100 && vm.PartyActive; i++) await Task.Delay(10);
            Assert.False(vm.PartyActive);
            Assert.Contains("host removed", vm.PartyStatus);
            Assert.Empty(vm.Recommendations);
            Assert.Empty(fra.PartyPingDetails);
            Assert.Equal("fra", Assert.Single(await rules.GetOwnedRulesAsync()).ServerKey);
        }

#if PARTY_LIVE
        [Fact]
        public async Task LiveParty_MirrorsAppliedChangesAndRestoresBothMachines()
        {
            var (host, _, _, _) = CreateShell();
            var (peer, peerRules, _, _) = CreateShell();
            await host.InitializeAsync(initialGameId: "cs2");
            await peer.InitializeAsync(initialGameId: "cs2");
            host.PartyDisplayName = "Test host";
            peer.PartyDisplayName = "Test member";
            var lax = host.AllServers.Single(s => s.Name == "lax");
            var fra = peer.AllServers.Single(s => s.Name == "fra");
            await peerRules.BlockServersAsync("cs2", "Counter Strike 2", [fra]);
            async Task WaitForAsync(Func<bool> condition)
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
                while (!condition())
                {
                    Assert.False(timeout.IsCancellationRequested, $"Host: {host.PartyStatus}, member: {peer.PartyStatus}");
                    await Task.Delay(100);
                }
            }

            try
            {
                host.CreatePartyCommand.Execute(null);
                await WaitForAsync(() => host.PartyHost && host.CanEditRules);
                lax.IsSelected = true;
                await host.ToggleSelectedCommand.ExecuteAsync(null);
                peer.InviteInput = host.InviteLink;
                peer.JoinPartyCommand.Execute(null);
                await WaitForAsync(() => peer.PartyActive && peer.BlockedServerCount == 1 && fra.FirewallState == ServerFirewallState.Unblocked);
                Assert.False(peer.CanEditRules);
                Assert.Equal("lax", Assert.Single(await peerRules.GetOwnedRulesAsync()).ServerKey);
                await peer.TogglePartyPauseCommand.ExecuteAsync(null);
                await host.UnblockAllCommand.ExecuteAsync(null);
                await WaitForAsync(() => host.Members.Any(m => m.SyncPaused));
                Assert.Single(await peerRules.GetOwnedRulesAsync());
                await peer.TogglePartyPauseCommand.ExecuteAsync(null);
                await WaitForAsync(() => peer.BlockedServerCount == 0);
                await WaitForAsync(() => host.Recommendations.Count > 0 && peer.Recommendations.Count > 0);
                await host.ApplyPartyServerCommand.ExecuteAsync(host.Recommendations[0]);
                await WaitForAsync(() => peer.BlockedServerCount == peer.AllServers.Count - 1);
                await host.KickCommand.ExecuteAsync(host.Members.Single(m => !m.IsHost));
                await WaitForAsync(() => !peer.PartyActive && host.Members.Count == 1);
                Assert.Contains("host removed", peer.PartyStatus);
                Assert.Equal("fra", Assert.Single(await peerRules.GetOwnedRulesAsync()).ServerKey);
                peer.JoinPartyCommand.Execute(null);
                await WaitForAsync(() => peer.PartyActive && host.CanKickAll);
                host.RequestKickAllCommand.Execute(null);
                await host.ConfirmKickAllCommand.ExecuteAsync(null);
                await WaitForAsync(() => !peer.PartyActive && host.Members.Count == 1);
                Assert.Contains("host removed", peer.PartyStatus);
                Assert.Equal("fra", Assert.Single(await peerRules.GetOwnedRulesAsync()).ServerKey);
                peer.JoinPartyCommand.Execute(null);
                await WaitForAsync(() => peer.PartyActive && host.CanKickAll);
                host.RequestTransferCommand.Execute(host.Members.Single(m => !m.IsHost));
                await host.ConfirmTransferCommand.ExecuteAsync(null);
                await WaitForAsync(() => peer.PartyHost && !host.PartyHost);
                await peer.LeavePartyCommand.ExecuteAsync(null);
                await WaitForAsync(() => host.PartyHost);
                Assert.Equal("fra", Assert.Single(await peerRules.GetOwnedRulesAsync()).ServerKey);
            }
            finally
            {
                await peer.LeavePartyCommand.ExecuteAsync(null);
                await host.LeavePartyCommand.ExecuteAsync(null);
            }
        }
#endif

        [Fact]
        public async Task SelectionCount_SynchronizesOnDirectPropertyChange_SelectAll_Clear_And_Filter()
        {
            var (vm, _, _, _) = CreateShell();
            await vm.InitializeAsync();
            await vm.SelectGameAsync(vm.PrimaryGames.First(g => g.Id == "cs2"));

            Assert.Equal(0, vm.SelectedServerCount);

            // Direct IsSelected toggle (simulates CheckBox or code update) must immediately sync SelectedServerCount
            vm.FilteredServers[0].IsSelected = true;
            Assert.Equal(1, vm.SelectedServerCount);
            Assert.True(vm.HasSelectedServers);

            vm.StatusFilter = "Selected";
            Assert.Single(vm.FilteredServers);

            vm.StatusFilter = "All";
            vm.SelectAllServersCommand.Execute(null);
            Assert.Equal(vm.TotalServerCount, vm.SelectedServerCount);

            vm.ClearServerSelectionCommand.Execute(null);
            Assert.Equal(0, vm.SelectedServerCount);
            Assert.False(vm.HasSelectedServers);
        }

        [Fact]
        public async Task FirewallCounts_AreMutuallyExclusive_AndDoNotConflatePartialOrUnknown()
        {
            var (vm, firewall, _, _) = CreateShell();
            var ownership = new FirewallOwnershipService();

            // 1 CS2 blocked rule (sto), 1 Deadlock blocked rule sharing IP with CS2/Marathon (lhr? use fra IP 155.133.226.68)
            firewall.SeedRule(new FirewallOwnershipRule
            {
                RuleName = ownership.BuildRuleName("cs2", "sto"),
                RuleGroup = ownership.BuildRuleGroup(),
                Description = ownership.BuildRuleDescription("cs2", "Counter Strike 2", "sto"),
                Origin = FirewallRuleOrigin.ServerPickerPlus,
                GameId = "cs2",
                ServerKey = "sto",
                RemoteAddresses = ["155.133.252.40"],
                IsEnabled = true
            });
            firewall.SeedRule(new FirewallOwnershipRule
            {
                RuleName = ownership.BuildRuleName("deadlock", "fra"),
                RuleGroup = ownership.BuildRuleGroup(),
                Description = ownership.BuildRuleDescription("deadlock", "Deadlock", "fra"),
                Origin = FirewallRuleOrigin.ServerPickerPlus,
                GameId = "deadlock",
                ServerKey = "fra",
                RemoteAddresses = ["155.133.226.68"],
                IsEnabled = true
            });
            firewall.SeedRule(new FirewallOwnershipRule
            {
                RuleName = "server_picker_x_Vienna(Austria)",
                Description = "Vienna (Austria)",
                Origin = FirewallRuleOrigin.LegacyServerPickerX,
                ServerKey = "Vienna (Austria)",
                RemoteAddresses = ["155.133.242.18"],
                IsEnabled = true,
                PlatformIdentifier = "LegacyVerified"
            });

            await vm.InitializeAsync();
            // Ownership counts must match 2 ServerPicker+ owned and 1 legacy rule
            Assert.Equal(2, vm.TotalOwnedRulesAcrossAllGames);
            Assert.Equal(1, vm.LegacyRulesAcrossSystem);

            await vm.SelectGameAsync(vm.PrimaryGames.First(g => g.Id == "cs2"));

            // sto = Blocked (1), fra = Partial (1), remaining 10 = Unblocked (10)
            Assert.Equal(12, vm.TotalServerCount);
            Assert.Equal(1, vm.BlockedServerCount);
            Assert.Equal(1, vm.PartiallyBlockedServerCount);
            Assert.Equal(10, vm.UnblockedServerCount);
            Assert.Equal(0, vm.UnknownFirewallCount);
            Assert.Equal(
                vm.TotalServerCount,
                vm.BlockedServerCount + vm.PartiallyBlockedServerCount + vm.UnblockedServerCount + vm.UnknownFirewallCount);
        }

        [Fact]
        public async Task RestoreLastPresetOnStartup_AppliesOnlyOnStartup_NeverOnMidSessionGameSwitch()
        {
            var (vm, firewall, settings, _) = CreateShell(rememberLastGame: true, restoreLastPreset: true);
            settings.game_mode = "Counter Strike 2";
            await settings.AddOrUpdatePresetAsync(new PresetModel
            {
                Name = "CS2 Startup Preset",
                GameMode = "Counter Strike 2",
                IsClustered = false,
                BlockedServerKeys = ["iad"]
            });
            settings.last_selected_preset_names["Counter Strike 2"] = "CS2 Startup Preset";

            await settings.AddOrUpdatePresetAsync(new PresetModel
            {
                Name = "Deadlock Preset",
                GameMode = "Deadlock",
                IsClustered = false,
                BlockedServerKeys = ["lax"]
            });
            settings.last_selected_preset_names["Deadlock"] = "Deadlock Preset";
            await settings.SaveSettingsAsync();

            // Startup should apply CS2's remembered preset
            await vm.InitializeAsync();
            IReadOnlyList<FirewallOwnershipRule> afterStartup = await firewall.GetOwnedRulesAsync(includeLegacy: false);
            Assert.Single(afterStartup);
            Assert.Equal("cs2", afterStartup[0].GameId);

            // Mid-session switch to Deadlock MUST NOT apply Deadlock's preset or touch firewall
            await vm.SelectGameAsync(vm.PrimaryGames.First(g => g.Id == "deadlock"));
            IReadOnlyList<FirewallOwnershipRule> afterSwitch = await firewall.GetOwnedRulesAsync(includeLegacy: false);
            Assert.Single(afterSwitch);
            Assert.Equal("cs2", afterSwitch[0].GameId);
            Assert.DoesNotContain(afterSwitch, r => r.GameId == "deadlock");
        }

        [Fact]
        public async Task FirstLaunchDontShowAgain_DefaultsFalse_AndCancelDialogsDoNotPersist()
        {
            var (vm, _, settings, _) = CreateShell();
            await vm.InitializeAsync();

            Assert.True(vm.ShowFirstLaunchNotice);
            Assert.False(vm.FirstLaunchDontShowAgain);

            // Dismissing without checking leaves has_seen_first_launch_notice false
            await vm.DismissFirstLaunchNoticeCommand.ExecuteAsync(null);
            Assert.False(settings.has_seen_first_launch_notice);

            // Cancelling Save Preset does not add presets
            await vm.SelectGameAsync(vm.PrimaryGames.First(g => g.Id == "cs2"));
            vm.OpenSavePresetDialogCommand.Execute(null);
            vm.CancelSavePresetCommand.Execute(null);
            Assert.Empty(settings.server_presets);
        }

        [Fact]
        public async Task PinningAndDensity_PersistAndTriggerSingleAudioTick()
        {
            var (vm, _, settings, audio) = CreateShell();
            await vm.InitializeAsync();
            await vm.SelectGameAsync(vm.PrimaryGames.First(g => g.Id == "cs2"));

            audio.Invocations.Clear();
            ServerModel target = vm.FilteredServers[2];
            await vm.TogglePinServerCommand.ExecuteAsync(target);
            Assert.True(target.IsPinned);
            Assert.True(settings.IsServerPinned("Counter Strike 2", target.Name));
            audio.Verify(a => a.Play(TactileSoundKind.SelectionTick), Times.Once);

            vm.ToggleListDensityCommand.Execute(null);
            Assert.True(vm.IsCompactDensity);
            Assert.Equal("Compact", settings.list_density);
        }

        [Fact]
        public async Task FirewallActionCommands_EnforceSelectionBusyAndDashboardReadyGuards()
        {
            var (vm, _, _, _) = CreateShell();
            await vm.InitializeAsync();
            await vm.SelectGameAsync(vm.PrimaryGames.First(g => g.Id == "cs2"));

            Assert.True(vm.ShowDashboardCounters);
            Assert.False(vm.CanUseSelected);
            Assert.False(vm.CanToggleSelected);
            Assert.True(vm.CanUnblockAll);
            Assert.False(vm.ToggleSelectedCommand.CanExecute(null));
            Assert.False(vm.UseSelectedCommand.CanExecute(null));
            Assert.True(vm.UnblockAllCommand.CanExecute(null));

            vm.FilteredServers[0].IsSelected = true;
            Assert.True(vm.CanUseSelected);
            Assert.True(vm.CanToggleSelected);
            Assert.True(vm.ToggleSelectedCommand.CanExecute(null));
            Assert.True(vm.UseSelectedCommand.CanExecute(null));

            vm.IsBusyOperation = true;
            Assert.False(vm.CanUseSelected);
            Assert.False(vm.CanToggleSelected);
            Assert.False(vm.CanUnblockAll);
            Assert.False(vm.ToggleSelectedCommand.CanExecute(null));

            vm.IsBusyOperation = false;
            vm.ServersLoadError = "Simulated fetch failure";
            Assert.False(vm.ShowDashboardCounters);
            Assert.False(vm.CanUseSelected);
            Assert.False(vm.CanUnblockAll);
        }

        [Fact]
        public async Task UnsavedPresetEdits_CancelPreservesSavedPreset_DiscardAndSaveBehaveCorrectly()
        {
            var (vm, _, settings, _) = CreateShell();
            await vm.InitializeAsync();
            await vm.SelectGameAsync(vm.PrimaryGames.First(g => g.Id == "cs2"));

            await settings.AddOrUpdatePresetAsync(new PresetModel
            {
                Name = "Preset One",
                GameMode = "Counter Strike 2",
                IsClustered = false,
                BlockedServerKeys = ["iad"]
            });
            await settings.AddOrUpdatePresetAsync(new PresetModel
            {
                Name = "Preset Two",
                GameMode = "Counter Strike 2",
                IsClustered = false,
                BlockedServerKeys = ["lax"]
            });

            await vm.NavigateToSectionCommand.ExecuteAsync(ShellSection.Presets);
            PresetModel p1 = vm.Presets.First(p => p.Name == "Preset One");
            PresetModel p2 = vm.Presets.First(p => p.Name == "Preset Two");

            vm.SelectedPresetItem = p1;
            Assert.False(vm.HasUnsavedPresetEdits);

            PresetServerModel stoEntry = vm.EditingPresetServers.First(s => s.Key == "sto");
            stoEntry.IsBlocked = true;
            Assert.True(vm.HasUnsavedPresetEdits);

            // Attempt switching preset -> triggers prompt and keeps p1 + unsaved edit
            vm.SelectedPresetItem = p2;
            Assert.True(vm.ShowUnsavedPresetDialog);
            Assert.Equal(p1, vm.SelectedPresetItem);

            // Cancel keeps edits unsaved and does not mutate stored Preset One
            vm.CancelUnsavedPresetDialogCommand.Execute(null);
            Assert.False(vm.ShowUnsavedPresetDialog);
            Assert.True(vm.HasUnsavedPresetEdits);
            Assert.DoesNotContain("sto", settings.GetPresetByGameMode("Counter Strike 2", "Preset One")!.BlockedServerKeys);

            // Switching again and discarding reverts sto and switches to p2
            vm.SelectedPresetItem = p2;
            Assert.True(vm.ShowUnsavedPresetDialog);
            vm.DiscardAndProceedUnsavedPresetCommand.Execute(null);
            Assert.Equal(p2, vm.SelectedPresetItem);
            Assert.False(vm.HasUnsavedPresetEdits);
            Assert.DoesNotContain("sto", settings.GetPresetByGameMode("Counter Strike 2", "Preset One")!.BlockedServerKeys);

            // Edit p2, switch back to p1, and Save & Continue
            vm.EditingPresetServers.First(s => s.Key == "sto").IsBlocked = true;
            vm.SelectedPresetItem = p1;
            Assert.True(vm.ShowUnsavedPresetDialog);
            await vm.SaveAndProceedUnsavedPresetCommand.ExecuteAsync(null);
            Assert.Equal(p1, vm.SelectedPresetItem);
            Assert.False(vm.HasUnsavedPresetEdits);
            Assert.Contains("sto", settings.GetPresetByGameMode("Counter Strike 2", "Preset Two")!.BlockedServerKeys);
        }

        [Fact]
        public void LowPingRecommendations_AndUnavailableDisplay_FilterStaleLossyAndJitteryServers()
        {
            DateTime now = DateTime.UtcNow;

            var emptyServer = new ServerModel { Name = "empty", Ping = string.Empty, PacketLoss = string.Empty };
            Assert.Equal("—", emptyServer.PingDisplay);
            Assert.Equal("—", emptyServer.PacketLossDisplay);

            var staleFast = new ServerModel
            {
                Name = "stale",
                Reachability = ServerReachability.Reachable,
                LastRttMs = 10,
                LastPingTimestampUtc = now - TimeSpan.FromMinutes(25),
                LastLossPercent = 0,
                PingHistory = [10, 11, 10]
            };

            var lossyFast = new ServerModel
            {
                Name = "lossy",
                Reachability = ServerReachability.Reachable,
                LastRttMs = 12,
                LastPingTimestampUtc = now,
                LastLossPercent = 25,
                PingHistory = [12, 12, 12]
            };

            var jittery = new ServerModel
            {
                Name = "jitter",
                Reachability = ServerReachability.Reachable,
                LastRttMs = 20,
                LastPingTimestampUtc = now,
                LastLossPercent = 0,
                PingHistory = [20, 180, 20, 160]
            };

            var steadyGood = new ServerModel
            {
                Name = "steady",
                Reachability = ServerReachability.Reachable,
                LastRttMs = 28,
                LastPingTimestampUtc = now,
                LastLossPercent = 0,
                PingHistory = [27, 28, 29, 28]
            };

            IReadOnlyList<ServerModel> top = MainShellViewModel.ComputeRecommendedLowPingServers(
                [staleFast, lossyFast, jittery, steadyGood, emptyServer],
                now,
                maxCount: 2);

            Assert.Equal(2, top.Count);
            Assert.DoesNotContain(staleFast, top);
            Assert.DoesNotContain(lossyFast, top);
            Assert.DoesNotContain(emptyServer, top);
            Assert.Equal(steadyGood, top[0]);
            Assert.Equal(jittery, top[1]);
        }

        [Fact]
        public async Task InteractionAudio_CoversGameSelectNavigationTogglesAndBulkActions_WithoutStartupOrSliderChatter()
        {
            var (vm, _, settings, audio) = CreateShell(rememberLastGame: true, restoreLastPreset: false);
            settings.game_mode = "Counter Strike 2";
            await settings.SaveSettingsAsync();
            audio.Setup(a => a.IsAudioAvailable).Returns(true);
            audio.Setup(a => a.LastDiagnosticMessage).Returns(string.Empty);
            audio.Setup(a => a.PlayPreviewAsync()).ReturnsAsync(new AudioPlaybackResult(AudioPlaybackStatus.Played));

            // Startup auto-load suppresses audio chimes
            await vm.InitializeAsync();
            audio.Verify(a => a.Play(It.IsAny<TactileSoundKind>()), Times.Never);

            // Interactive game selection plays GameSelect once
            await vm.SelectGameAsync(vm.PrimaryGames.First(g => g.Id == "deadlock"));
            audio.Verify(a => a.Play(TactileSoundKind.GameSelect), Times.Once);

            // Bulk select triggers single SelectionTick (not once per server)
            audio.Invocations.Clear();
            vm.SelectAllServersCommand.Execute(null);
            audio.Verify(a => a.Play(TactileSoundKind.SelectionTick), Times.Once);

            // Section navigation plays Navigation
            audio.Invocations.Clear();
            await vm.NavigateToSectionCommand.ExecuteAsync(ShellSection.Settings);
            audio.Verify(a => a.Play(TactileSoundKind.Navigation), Times.Once);

            // Volume slider change must not generate playback spam
            audio.Invocations.Clear();
            vm.AudioVolume = 0.45;
            vm.AudioVolume = 0.50;
            vm.AudioVolume = 0.55;
            audio.Verify(a => a.Play(It.IsAny<TactileSoundKind>()), Times.Never);

            // Disabling audio immediately calls Stop()
            vm.AudioFeedbackEnabled = false;
            audio.Verify(a => a.Stop(), Times.Once);

            // Re-enabling plays Toggle once
            audio.Invocations.Clear();
            vm.AudioFeedbackEnabled = true;
            audio.Verify(a => a.Play(TactileSoundKind.Toggle), Times.Once);

            // Unavailable preview surfaces warning toast & diagnostic status instead of false success
            audio.Setup(a => a.PlayPreviewAsync())
                .ReturnsAsync(new AudioPlaybackResult(AudioPlaybackStatus.Unavailable, "No output device"));
            await vm.PreviewAudioCommand.ExecuteAsync(null);
            Assert.Equal("No output device", vm.AudioStatusMessage);
            Assert.Contains(vm.Toasts, t => t.Title == "Audio Unavailable");
        }

        [Fact]
        public async Task FailedFirewallInspection_MarksServersUnknownInsteadOfUnblocked_AndDisabledRulesAreNotBlocked()
        {
            var (vm, firewall, _, _) = CreateShell();
            await vm.InitializeAsync();
            await vm.SelectGameAsync(vm.PrimaryGames.First(g => g.Id == "cs2"));

            // Disabled owned rule must not display as Blocked
            var ownership = new FirewallOwnershipService();
            ServerModel firstServer = vm.AllServers[0];
            firewall.SeedRule(new FirewallOwnershipRule
            {
                RuleName = ownership.BuildRuleName("cs2", firstServer.Name),
                RuleGroup = ownership.BuildRuleGroup(),
                Description = ownership.BuildRuleDescription("cs2", "Counter Strike 2", firstServer.Name),
                Origin = FirewallRuleOrigin.ServerPickerPlus,
                GameId = "cs2",
                ServerKey = firstServer.Name,
                RemoteAddresses = [firstServer.RelayModels[0].IPv4],
                IsEnabled = false
            });

            await vm.RefreshServerFirewallStatesAsync();
            Assert.Equal(ServerFirewallState.Unblocked, firstServer.FirewallState);
            Assert.Equal(0, vm.BlockedServerCount);

            // Failed firewall inspection must mark servers Unknown, never Unblocked
            firewall.IsAvailable = false;
            await vm.RefreshServerFirewallStatesAsync();
            Assert.All(vm.AllServers, s => Assert.Equal(ServerFirewallState.Unknown, s.FirewallState));
            Assert.Equal(0, vm.UnblockedServerCount);
            Assert.Equal(vm.TotalServerCount, vm.UnknownFirewallCount);
        }

        [Fact]
        public async Task ApplyPresetAsync_ReportsFailureWhenFirewallRejectsRule_InsteadOfClaimingSuccess()
        {
            var (vm, firewall, _, audio) = CreateShell();
            await vm.InitializeAsync();
            await vm.SelectGameAsync(vm.PrimaryGames.First(g => g.Id == "cs2"));

            ServerModel target = vm.AllServers[0];
            firewall.FailingServerKeys.Add(target.Name);

            var preset = new PresetModel
            {
                Name = "Fail Test Preset",
                GameMode = "Counter Strike 2",
                IsClustered = false,
                BlockedServerKeys = [target.Name]
            };

            vm.Toasts.Clear();
            await vm.ApplyPresetAsync(preset);

            Assert.Contains(vm.Toasts, t => t.Title == "Preset Apply Failed" && t.Severity == ToastSeverity.Error);
            Assert.DoesNotContain(vm.Toasts, t => t.Title == "Preset Applied");
            audio.Verify(a => a.Play(TactileSoundKind.Error), Times.Once);
        }

        [Fact]
        public async Task BlockAllCommand_OpensConfirmDialog_AndBlocksAllServersOnConfirm()
        {
            var (vm, _, _, _) = CreateShell();
            await vm.InitializeAsync();
            await vm.SelectGameAsync(vm.PrimaryGames.First(g => g.Id == "cs2"));

            Assert.True(vm.CanBlockAll);
            Assert.True(vm.BlockAllCommand.CanExecute(null));

            vm.BlockAllCommand.Execute(null);
            Assert.True(vm.ShowBlockAllConfirmDialog);
            Assert.Equal(0, vm.BlockedServerCount);

            await vm.ConfirmBlockAllCommand.ExecuteAsync(null);

            Assert.False(vm.ShowBlockAllConfirmDialog);
            Assert.Equal(vm.TotalServerCount, vm.BlockedServerCount);
            Assert.Equal(0, vm.UnblockedServerCount);
        }

        [Fact]
        public async Task UseOnlyThisServerCommand_UnblocksTarget_AndBlocksAllOtherServers()
        {
            var (vm, _, settings, audio) = CreateShell();
            await vm.InitializeAsync();
            await vm.SelectGameAsync(vm.PrimaryGames.First(g => g.Id == "cs2"));

            ServerModel target = vm.AllServers[0];
            target.IsSelected = true;
            await vm.ToggleSelectedCommand.ExecuteAsync(null);
            Assert.Equal(ServerFirewallState.Blocked, target.FirewallState);

            vm.ActivePresetName = "Some Previous Preset";
            audio.Invocations.Clear();

            await vm.UseOnlyThisServerCommand.ExecuteAsync(target);

            Assert.Equal(ServerFirewallState.Unblocked, target.FirewallState);
            Assert.All(vm.AllServers.Where(s => !ReferenceEquals(s, target)),
                other => Assert.Equal(ServerFirewallState.Blocked, other.FirewallState));
            Assert.Equal(1, vm.UnblockedServerCount);
            Assert.Equal(vm.TotalServerCount - 1, vm.BlockedServerCount);
            Assert.Equal("None", vm.ActivePresetName);
            Assert.True(string.IsNullOrEmpty(settings.GetLastSelectedPresetNameByGameMode()));
            audio.Verify(a => a.Play(TactileSoundKind.Confirm), Times.Once);
        }

        [Fact]
        public async Task DismissFirstLaunchNotice_TriggersTutorialPrompt_AndPersistsCompletion()
        {
            var (vm, _, settings, _) = CreateShell();
            await vm.InitializeAsync();

            Assert.True(vm.ShowFirstLaunchNotice);
            Assert.False(vm.ShowTutorialDialog);

            // Closing the admin/first-launch notice offers Skip Tutorial or Continue
            await vm.DismissFirstLaunchNoticeCommand.ExecuteAsync(null);

            Assert.False(vm.ShowFirstLaunchNotice);
            Assert.True(vm.ShowTutorialDialog);
            Assert.True(vm.IsTutorialWelcomeStep);
            Assert.Equal(0, vm.TutorialStepIndex);

            // Continuing walks through steps 1..4 and finishes
            vm.StartTutorialCommand.Execute(null);
            Assert.True(vm.IsTutorialGuidedStep);
            Assert.Equal(1, vm.TutorialStepIndex);

            await vm.NextTutorialStepCommand.ExecuteAsync(null);
            Assert.Equal(2, vm.TutorialStepIndex);

            vm.PreviousTutorialStepCommand.Execute(null);
            Assert.Equal(1, vm.TutorialStepIndex);

            await vm.SkipTutorialCommand.ExecuteAsync(null);
            Assert.False(vm.ShowTutorialDialog);
            Assert.True(settings.has_seen_tutorial);

            // Re-dismissing notice afterwards no longer auto-opens tutorial
            vm.ShowFirstLaunchNotice = true;
            await vm.DismissFirstLaunchNoticeCommand.ExecuteAsync(null);
            Assert.False(vm.ShowTutorialDialog);

            // Can still be replayed manually from Settings
            vm.OpenTutorialPromptCommand.Execute(null);
            Assert.True(vm.ShowTutorialDialog);
            Assert.True(vm.IsTutorialWelcomeStep);
        }

        [Fact]
        public async Task SelectThemeCommand_SwitchesThemesUpdatesSpotlightAndPersists()
        {
            var (vm, _, settings, audio) = CreateShell();
            await vm.InitializeAsync();

            Assert.Equal("OledBlack", vm.SelectedThemeOption.Id);
            Assert.Equal(Colors.White, vm.ActiveGameSpotlightColor);

            AppThemeOption? lightTheme = vm.AvailableThemes.FirstOrDefault(t => t.Id == "CrispLight");
            AppThemeOption? purpleTheme = vm.AvailableThemes.FirstOrDefault(t => t.Id == "RoyalPurple");
            Assert.NotNull(lightTheme);
            Assert.NotNull(purpleTheme);

            vm.SelectThemeCommand.Execute(lightTheme);

            Assert.Equal("CrispLight", vm.SelectedThemeOption.Id);
            Assert.Equal("CrispLight", settings.appearance_theme);
            Assert.True(lightTheme!.IsSelectedTheme);
            Assert.DoesNotContain(vm.AvailableThemes.Where(t => t.Id != "CrispLight"), t => t.IsSelectedTheme);
            Assert.Equal(Color.Parse(lightTheme.SpotlightHex), vm.ActiveGameSpotlightColor);
            audio.Verify(a => a.Play(TactileSoundKind.Toggle), Times.Once);

            vm.SelectThemeCommand.Execute(purpleTheme);
            Assert.Equal("RoyalPurple", vm.SelectedThemeOption.Id);
            Assert.Equal("RoyalPurple", settings.appearance_theme);
            Assert.True(purpleTheme!.IsSelectedTheme);
        }

        [Fact]
        public async Task ApplyPresetFromDashboardCommand_AppliesSavedPresetFromDropdown()
        {
            var (vm, _, _, _) = CreateShell();
            await vm.InitializeAsync();
            await vm.SelectGameAsync(vm.PrimaryGames.First(g => g.Id == "cs2"));

            ServerModel allowedServer = vm.AllServers[0];
            allowedServer.IsSelected = true;
            vm.NewPresetNameInput = "Solo EU Dropdown";
            vm.SavePresetSelectionAsAllowed = true;
            await vm.SavePresetOnlyCommand.ExecuteAsync(null);

            Assert.True(vm.HasSavedPresets);
            Assert.Single(vm.Presets);
            Assert.Equal("None", vm.ActivePresetName);

            await vm.ApplyPresetFromDashboardCommand.ExecuteAsync(vm.Presets[0]);

            Assert.Equal("Solo EU Dropdown", vm.ActivePresetName);
            Assert.Equal(ServerFirewallState.Unblocked, allowedServer.FirewallState);
            Assert.Equal(vm.TotalServerCount - 1, vm.BlockedServerCount);
        }
    }
}
