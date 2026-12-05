using Moq;
using ServerPickerX.Helpers;
using ServerPickerX.Models;
using ServerPickerX.Services.Audio;
using ServerPickerX.Services.Lifecycle;
using ServerPickerX.Services.Loggers;
using ServerPickerX.Services.Network;
using ServerPickerX.Services.Recovery;
using ServerPickerX.Services.SystemFirewalls;
using ServerPickerX.Settings;
using Xunit;

namespace ServerPickerX.Tests.Services.Lifecycle
{
    [Collection("AppPaths")]
    public class LifecycleAudioAndRecoveryTests : IDisposable
    {
        private readonly string _tempDir;

        public LifecycleAudioAndRecoveryTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), $"spplus-lifecycle-tests-{Guid.NewGuid():N}");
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

        [Fact]
        public async Task LifecycleCoordinator_MinimizeToTray_PreservesFirewallRules()
        {
            var fw = new MockFirewallService();
            await fw.BlockServersAsync("cs2", "Counter Strike 2", [
                new ServerModel { Name = "fra", Description = "Frankfurt", RelayModels = [new RelayModel { IPv4 = "192.0.2.10" }] }
            ]);

            var settings = new JsonSetting(Path.Combine(_tempDir, "settings.json"))
            {
                close_behavior = "MinimizeToTray"
            };
            var coordinator = new AppLifecycleCoordinator(fw, settings, new Mock<ILoggerService>().Object);

            ShutdownResult res = await coordinator.RequestCloseAsync(
                forceExit: false,
                _ => Task.FromResult(new ExitPromptOutcome(ExitPromptChoice.UnblockAndExit, false)));

            Assert.Equal(ShutdownDecision.MinimizeToTray, res.Decision);
            Assert.Single(await fw.GetOwnedRulesAsync());
        }

        [Fact]
        public async Task LifecycleCoordinator_ExitWithBlocks_RespectsPromptChoiceAndDoNotShowAgain()
        {
            var fw = new MockFirewallService();
            await fw.BlockServersAsync("deadlock", "Deadlock", [
                new ServerModel { Name = "ams", Description = "Amsterdam", RelayModels = [new RelayModel { IPv4 = "192.0.2.20" }] }
            ]);

            var settings = new JsonSetting(Path.Combine(_tempDir, "settings.json"))
            {
                close_behavior = "Exit",
                warn_before_exit_with_blocked_servers = true,
                unblock_on_exit = true
            };
            var coordinator = new AppLifecycleCoordinator(fw, settings, new Mock<ILoggerService>().Object);

            ShutdownResult res = await coordinator.RequestCloseAsync(
                forceExit: false,
                _ => Task.FromResult(new ExitPromptOutcome(ExitPromptChoice.KeepBlocksAndExit, DoNotShowAgain: true)));

            Assert.Equal(ShutdownDecision.ExitedWithRemainingRules, res.Decision);
            Assert.False(settings.warn_before_exit_with_blocked_servers);
            Assert.False(settings.unblock_on_exit);
            Assert.Single(await fw.GetOwnedRulesAsync());
        }

        [Fact]
        public async Task LifecycleCoordinator_CleanupFailure_ReportsFailureWithoutFalseSuccess()
        {
            var fwMock = new Mock<ISystemFirewallService>();
            fwMock.Setup(f => f.GetOwnedRulesAsync(false, It.IsAny<CancellationToken>()))
                  .ReturnsAsync([new FirewallOwnershipRule { RuleName = "ServerPickerPlus_cs2_fra_1234", Origin = FirewallRuleOrigin.ServerPickerPlus }]);
            fwMock.Setup(f => f.RemoveAllOwnedRulesAsync(false, It.IsAny<CancellationToken>()))
                  .ReturnsAsync(new FirewallCleanupResult
                  {
                      Succeeded = false,
                      FailedCount = 1,
                      Errors = [new FirewallItemError("ServerPickerPlus_cs2_fra_1234", "Access denied")]
                  });

            var settings = new JsonSetting(Path.Combine(_tempDir, "settings.json"))
            {
                warn_before_exit_with_blocked_servers = false,
                unblock_on_exit = true
            };
            var coordinator = new AppLifecycleCoordinator(fwMock.Object, settings, new Mock<ILoggerService>().Object);

            ShutdownResult res = await coordinator.RequestCloseAsync(
                forceExit: false,
                _ => Task.FromResult(new ExitPromptOutcome(ExitPromptChoice.Cancel, false)));

            Assert.Equal(ShutdownDecision.CleanupFailed, res.Decision);
            Assert.Contains("Access denied", res.Message);
        }

        [Fact]
        public async Task ApplicationResetService_PreservesPresetsByDefaultAndIsIdempotent()
        {
            var fw = new MockFirewallService();
            await fw.BlockServersAsync("marathon", "Marathon", [
                new ServerModel { Name = "lhr", Description = "London", RelayModels = [new RelayModel { IPv4 = "192.0.2.30" }] }
            ]);

            string settingsPath = Path.Combine(_tempDir, "settings.json");
            var settings = new JsonSetting(settingsPath);
            settings.server_revisions["3065800"] = "123";
            settings.server_presets.Add(new PresetModel { Name = "KeepMe", GameMode = "Marathon", BlockedServerKeys = ["lhr"] });
            await settings.SaveSettingsAsync();

            var resetSvc = new ApplicationResetService(
                fw,
                settings,
                new Mock<ILoggerService>().Object,
                Path.Combine(_tempDir, "ServerDefinitions.json"),
                AppPaths.GetLogsDirectory(),
                AppPaths.GetBackupsDirectory());

            ResetImpactPreview preview = await resetSvc.PreviewResetImpactAsync();
            Assert.Equal(1, preview.OwnedFirewallRuleCount);
            Assert.Equal(1, preview.CustomPresetCount);

            ApplicationResetResult first = await resetSvc.ExecuteResetAsync(new ApplicationResetOptions());
            Assert.True(first.Succeeded);
            Assert.True(first.RequiresGamePickerRedirect);
            Assert.Empty(await fw.GetOwnedRulesAsync());
            Assert.Single(settings.server_presets); // Preserved by default!
            Assert.Empty(settings.server_revisions);

            // Second run is idempotent -> AlreadyAbsent for firewall rules
            ApplicationResetResult second = await resetSvc.ExecuteResetAsync(new ApplicationResetOptions());
            Assert.True(second.Succeeded);
            Assert.Contains(second.Outcomes, o => o.CategoryName == "Application-Owned Firewall Rules" && o.Status == CleanupCategoryStatus.AlreadyAbsent);
        }

        [Fact]
        public void AudioFeedbackService_SynthesizesValidWavHeader()
        {
            byte[] wav = AudioFeedbackService.SynthesizeWav(TactileSoundKind.Confirm, 0.18);
            Assert.True(wav.Length > 44);
            Assert.Equal((byte)'R', wav[0]);
            Assert.Equal((byte)'I', wav[1]);
            Assert.Equal((byte)'F', wav[2]);
            Assert.Equal((byte)'F', wav[3]);
            Assert.Equal((byte)'W', wav[8]);
            Assert.Equal((byte)'A', wav[9]);
            Assert.Equal((byte)'V', wav[10]);
            Assert.Equal((byte)'E', wav[11]);
        }

        [Fact]
        public async Task MockDiagnosticsAndRepair_ProduceReportWithoutMutatingHost()
        {
            var fw = new MockFirewallService();
            var diag = new MockNetworkDiagnosticsService(fw);
            var repair = new MockNetworkRepairService(fw);

            NetworkDiagnosticsReport report = await diag.RunDiagnosticsAsync();
            string formatted = diag.FormatReportText(report);
            NetworkRepairActionResult dnsRes = await repair.FlushDnsCacheAsync();

            Assert.True(report.IsPreviewSimulated);
            Assert.Contains("ServerPicker+ Network Diagnostics Report", formatted);
            Assert.True(dnsRes.Succeeded);
        }
    }
}
