using Moq;
using ServerPickerX.Models;
using ServerPickerX.Services.Localizations;
using ServerPickerX.Services.Loggers;
using ServerPickerX.Services.MessageBoxes;
using ServerPickerX.Services.SystemFirewalls;
using Xunit;

namespace ServerPickerX.Tests.Services.SystemFirewalls
{
    public class FirewallOwnershipTests
    {
        private sealed class FakeWindowsFirewallPolicyAdapter : IWindowsFirewallPolicyAdapter
        {
            public Dictionary<string, WindowsFirewallRuleEntry> Rules { get; } = new(StringComparer.OrdinalIgnoreCase);
            public bool Available { get; set; } = true;
            public HashSet<string> ThrowOnAddRuleNames { get; } = new(StringComparer.OrdinalIgnoreCase);

            public bool IsFirewallAvailable() => Available;

            public IReadOnlyList<WindowsFirewallRuleEntry> GetAllRules()
                => Rules.Values.ToList();

            public void AddOrReplaceOutboundBlockRule(WindowsFirewallRuleEntry rule)
            {
                if (ThrowOnAddRuleNames.Contains(rule.Name))
                {
                    throw new InvalidOperationException("Simulated COM error");
                }

                Rules[rule.Name] = rule;
            }

            public bool RemoveRuleByName(string ruleName)
                => Rules.Remove(ruleName);
        }

        private static WindowsFirewallService CreateWindowsService(
            FakeWindowsFirewallPolicyAdapter adapter,
            out FirewallOwnershipService ownership)
        {
            ownership = new FirewallOwnershipService();
            return new WindowsFirewallService(
                new Mock<ILoggerService>().Object,
                new Mock<ILocalizationService>().Object,
                new Mock<IMessageBoxService>().Object,
                adapter,
                ownership);
        }

        [Fact]
        public void ValidateAndNormalizeIpv4Addresses_FiltersInvalidAndNormalizesCidr()
        {
            var ownership = new FirewallOwnershipService();
            IReadOnlyList<string> normalized = ownership.ValidateAndNormalizeIpv4Addresses([
                "162.254.196.65/255.255.255.255",
                "162.254.196.66/32",
                "10.20.0.0/16",
                "not-an-ip",
                "2001:db8::1",
                "162.254.196.65"
            ]);

            Assert.Equal(["10.20.0.0/16", "162.254.196.65", "162.254.196.66"], normalized);
        }

        [Fact]
        public async Task RemoveAllOwnedRulesAsync_PreservesThirdPartyRulesAndAmbiguousLegacyRules()
        {
            var adapter = new FakeWindowsFirewallPolicyAdapter();
            WindowsFirewallService service = CreateWindowsService(adapter, out var ownership);

            // Unrelated system / third-party rule (even sharing an IP!)
            adapter.Rules["Corporate_VPN_Policy"] = new WindowsFirewallRuleEntry
            {
                Name = "Corporate_VPN_Policy",
                Grouping = "EnterpriseVPN",
                Description = "Allow VPN gateway",
                RemoteAddresses = "162.254.196.65",
                Enabled = true,
                IsOutboundBlock = true
            };

            // Verified legacy Server Picker X rule
            adapter.Rules["server_picker_x_Frankfurt(Germany)"] = new WindowsFirewallRuleEntry
            {
                Name = "server_picker_x_Frankfurt(Germany)",
                Description = "Frankfurt (Germany)",
                RemoteAddresses = "155.133.226.10",
                Enabled = true,
                IsOutboundBlock = true
            };

            // Ambiguous legacy-prefixed rule (description doesn't match)
            adapter.Rules["server_picker_x_CustomUserRule"] = new WindowsFirewallRuleEntry
            {
                Name = "server_picker_x_CustomUserRule",
                Description = "Manually edited rule",
                RemoteAddresses = "155.133.226.11",
                Enabled = true,
                IsOutboundBlock = true
            };

            // Block two servers under CS2
            await service.BlockServersAsync("cs2", "Counter Strike 2", [
                new ServerModel
                {
                    Name = "fra",
                    Description = "Frankfurt (Germany)",
                    RelayModels = [new RelayModel { IPv4 = "162.254.196.65" }]
                }
            ]);

            // Cleanup without legacy flag: removes only ServerPickerPlus rule, preserves third-party and both legacy rules
            FirewallCleanupResult cleanupOwnedOnly = await service.RemoveAllOwnedRulesAsync(includeLegacy: false);
            Assert.True(cleanupOwnedOnly.Succeeded);
            Assert.Equal(1, cleanupOwnedOnly.RemovedCount);
            Assert.True(adapter.Rules.ContainsKey("Corporate_VPN_Policy"));
            Assert.True(adapter.Rules.ContainsKey("server_picker_x_Frankfurt(Germany)"));
            Assert.True(adapter.Rules.ContainsKey("server_picker_x_CustomUserRule"));
            Assert.Equal(2, cleanupOwnedOnly.AmbiguousLegacyRules.Count);

            // Cleanup with includeLegacy=true: removes verified legacy rule, still preserves ambiguous legacy & third-party rule
            FirewallCleanupResult cleanupWithLegacy = await service.RemoveAllOwnedRulesAsync(includeLegacy: true);
            Assert.True(cleanupWithLegacy.Succeeded);
            Assert.Equal(1, cleanupWithLegacy.RemovedCount);
            Assert.True(adapter.Rules.ContainsKey("Corporate_VPN_Policy"));
            Assert.False(adapter.Rules.ContainsKey("server_picker_x_Frankfurt(Germany)"));
            Assert.True(adapter.Rules.ContainsKey("server_picker_x_CustomUserRule"));
            Assert.Single(cleanupWithLegacy.AmbiguousLegacyRules);
        }

        [Fact]
        public async Task BlockServersAsync_PartialFailure_ReportsFailedItemsAndContinues()
        {
            var adapter = new FakeWindowsFirewallPolicyAdapter();
            WindowsFirewallService service = CreateWindowsService(adapter, out var ownership);

            string badRuleName = ownership.BuildRuleName("deadlock", "bad");
            adapter.ThrowOnAddRuleNames.Add(badRuleName);

            FirewallOperationResult result = await service.BlockServersAsync("deadlock", "Deadlock", [
                new ServerModel { Name = "good", Description = "Good", RelayModels = [new RelayModel { IPv4 = "192.0.2.10" }] },
                new ServerModel { Name = "bad", Description = "Bad", RelayModels = [new RelayModel { IPv4 = "192.0.2.11" }] },
                new ServerModel { Name = "noip", Description = "NoIP", RelayModels = [] }
            ]);

            Assert.False(result.Succeeded);
            Assert.Equal(3, result.AttemptedCount);
            Assert.Equal(1, result.SucceededCount);
            Assert.Equal(2, result.FailedItems.Count);
            Assert.Contains(result.FailedItems, f => f.ItemKey == "bad");
            Assert.Contains(result.FailedItems, f => f.ItemKey == "noip");
        }

        [Fact]
        public async Task RemoveAllOwnedRulesAsync_WorksOfflineAcrossAllGames()
        {
            var adapter = new FakeWindowsFirewallPolicyAdapter();
            WindowsFirewallService service = CreateWindowsService(adapter, out _);

            await service.BlockServersAsync("cs2", "Counter Strike 2", [
                new ServerModel { Name = "fra", Description = "Frankfurt", RelayModels = [new RelayModel { IPv4 = "192.0.2.1" }] }
            ]);
            await service.BlockServersAsync("the_finals", "THE FINALS", [
                new ServerModel { Name = "sto", Description = "Stockholm", RelayModels = [new RelayModel { IPv4 = "192.0.2.2" }] }
            ]);

            IReadOnlyList<FirewallOwnershipRule> owned = await service.GetOwnedRulesAsync();
            Assert.Equal(2, owned.Count);

            FirewallCleanupResult cleanup = await service.RemoveAllOwnedRulesAsync();
            Assert.True(cleanup.Succeeded);
            Assert.Equal(2, cleanup.RemovedCount);
            Assert.Empty(await service.GetOwnedRulesAsync());
        }
    }
}
