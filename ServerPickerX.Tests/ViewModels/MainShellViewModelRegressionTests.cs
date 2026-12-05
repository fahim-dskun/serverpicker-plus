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
using ServerPickerX.Services.Versions;
using ServerPickerX.Settings;
using ServerPickerX.ViewModels;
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
            bool restoreLastPreset = false)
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
            versionSvc.Setup(v => v.CheckVersionAsync()).Returns(Task.CompletedTask);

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

            return (vm, firewall, settings, audio);
        }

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
    }
}
