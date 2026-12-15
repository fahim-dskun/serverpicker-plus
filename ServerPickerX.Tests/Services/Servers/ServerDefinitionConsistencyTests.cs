using Moq;
using ServerPickerX.Helpers;
using ServerPickerX.Services.Loggers;
using ServerPickerX.Services.Servers;
using System.Text.Json;
using Xunit;

namespace ServerPickerX.Tests.Services.Servers
{
    public class ServerDefinitionConsistencyTests
    {
        private static readonly string[] ExpectedGameIds =
        [
            "cs2",
            "cs2_perfect_world",
            "deadlock",
            "marathon",
            "the_finals"
        ];

        [Fact]
        public void EmbeddedAndFallbackDefaults_ContainAllFiveConfigurations()
        {
            List<ServerDefinition> fallback = ServerDefinitionProvider.CreateDefaultServerDefinitions();
            List<ServerDefinition>? embedded = ServerDefinitionProvider.LoadEmbeddedDefaults();

            Assert.NotNull(embedded);
            foreach (string id in ExpectedGameIds)
            {
                Assert.Contains(fallback, d => d.Id == id);
                Assert.Contains(embedded!, d => d.Id == id);
            }
        }

        [Fact]
        public void PackagedServerDefinitionsJson_MatchesFallbackIdsAndAppIds()
        {
            string tempPath = Path.Combine(Path.GetTempPath(), $"spplus-defs-{Guid.NewGuid():N}.json");
            try
            {
                // When definitions file doesn't exist yet, provider writes defaults cleanly
                var provider = new ServerDefinitionProvider(new Mock<ILoggerService>().Object, tempPath);
                IReadOnlyList<ServerDefinition> defs = provider.GetDefinitions();

                foreach (string id in ExpectedGameIds)
                {
                    Assert.Contains(defs, d => d.Id == id);
                }

                // Verify output directory copy of ServerDefinitions.json exists alongside test bin
                string outputDefs = Path.Combine(AppContext.BaseDirectory, "ServerDefinitions.json");
                Assert.True(File.Exists(outputDefs), $"Expected ServerDefinitions.json at {outputDefs}");

                var diskDefs = JsonSerializer.Deserialize<List<ServerDefinition>>(
                    File.ReadAllText(outputDefs),
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                Assert.NotNull(diskDefs);
                foreach (string id in ExpectedGameIds)
                {
                    Assert.Contains(diskDefs!, d => d.Id == id);
                }
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
        }

        [Fact]
        public void ResourceUriHelper_ResolvesFromUiAssemblyEvenInsideTestHost()
        {
            Uri csUri = ResourceHelper.CreateResourceUriFromPath("/Assets/games/cs.png");
            Assert.Equal("avares", csUri.Scheme);
            Assert.Equal("serverpickerplus", csUri.Host, StringComparer.OrdinalIgnoreCase);
            Assert.Equal("/Assets/games/cs.png", csUri.AbsolutePath);
        }

        [Fact]
        public void DatapacketRelays_ResolveToExpectedCountryFlags()
        {
            Assert.Equal("/Assets/flags/Frankfurt (Germany) (fra).png", ServerFlagResolver.ResolveFlagPath("dfra", "Datapacket Frankfurt (Germany)"));
            Assert.Equal("/Assets/flags/Dubai (United Arab Emirates) (dxb).png", ServerFlagResolver.ResolveFlagPath("dfjr", "Datapacket Fujairah (UAE)"));
            Assert.Equal("/Assets/flags/London (England) (lhr).png", ServerFlagResolver.ResolveFlagPath("dlhr", "Datapacket London (England)"));
            Assert.Equal("/Assets/flags/Vienna (Austria) (vie).png", ServerFlagResolver.ResolveFlagPath("dvie", "Datapacket Vienna (Austria)"));
        }

        [Fact]
        public void AllDefinedClustersMockServersAndBundledPops_ResolveToExistingFlagFiles()
        {
            string flagsDir = Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory,
                "..", "..", "..", "..", "ServerPickerX", "Assets", "flags"));
            Assert.True(Directory.Exists(flagsDir), $"Expected flags folder at {flagsDir}");

            var diskFiles = Directory.GetFiles(flagsDir, "*.png")
                .Select(Path.GetFileName)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (string knownFile in ServerFlagResolver.KnownFlagFiles)
            {
                Assert.Contains(knownFile, diskFiles);
            }

            List<ServerDefinition>? defs = ServerDefinitionProvider.LoadEmbeddedDefaults();
            Assert.NotNull(defs);

            foreach (ServerDefinition def in defs!)
            {
                foreach (string clusterKeyword in def.ClusterKeywords)
                {
                    string clusterFlag = ServerFlagResolver.ResolveClusterFlagPath(clusterKeyword);
                    Assert.False(string.IsNullOrWhiteSpace(clusterFlag), $"Cluster '{clusterKeyword}' in '{def.Id}' has no flag.");
                    Assert.Contains(Path.GetFileName(clusterFlag), diskFiles);
                }

                var mockSvc = new MockServerDataService(def);
                foreach (var server in mockSvc.GetServerData().UnclusteredServers)
                {
                    Assert.False(string.IsNullOrWhiteSpace(server.Flag), $"Mock server '{server.Name}' in '{def.Id}' has no flag.");
                    Assert.Contains(Path.GetFileName(server.Flag), diskFiles);
                }
            }

            (string Code, string Desc)[] knownValvePops =
            [
                ("ams", "Amsterdam (Netherlands)"),
                ("ams4", "Multiplay Amsterdam (Netherlands)"),
                ("atl", "Atlanta (Georgia)"),
                ("bom2", "Mumbai (India)"),
                ("canm", "Perfect World Guangdong 2 - Mobile (China)"),
                ("cant", "Perfect World Guangdong 2 - Telecom (China)"),
                ("canu", "Perfect World Guangdong 2 - Unicom (China)"),
                ("ctum", "Alibaba Cloud Chengdu - Mobile (China)"),
                ("ctut", "Alibaba Cloud Chengdu - Telecom (China)"),
                ("ctuu", "Alibaba Cloud Chengdu - Unicom (China)"),
                ("dfjr", "Datapacket Fujairah (UAE)"),
                ("dfra", "Datapacket Frankfurt (Germany)"),
                ("dfw", "Dallas (Texas)"),
                ("dfw2", "Multiplay Dallas (Texas)"),
                ("dlhr", "Datapacket London (England)"),
                ("dvie", "Datapacket Vienna (Austria)"),
                ("dxb", "Dubai (United Arab Emirates)"),
                ("eze", "Buenos Aires (Argentina)"),
                ("fra", "Frankfurt (Germany)"),
                ("gru", "Sao Paulo (Brazil)"),
                ("gum", "Guam"),
                ("hel", "Helsinki (Finland)"),
                ("hkg", "Hong Kong"),
                ("hkg4", "Multiplay Hong Kong"),
                ("iad", "Sterling (Virginia)"),
                ("jfk", "New York"),
                ("jnb", "Johannesburg (South Africa)"),
                ("lax", "Los Angeles (California)"),
                ("lhr", "London (England)"),
                ("lim", "Lima (Peru)"),
                ("maa2", "Chennai - Ambattur (India)"),
                ("mad", "Madrid (Spain)"),
                ("ord", "Chicago (Illinois)"),
                ("par", "Paris (France)"),
                ("pekm", "Alibaba Cloud Beijing - Mobile (China)"),
                ("pekt", "Alibaba Cloud Beijing - Telecom (China)"),
                ("peku", "Alibaba Cloud Beijing - Unicom (China)"),
                ("pvgm", "Alibaba Cloud Shanghai - Mobile (China)"),
                ("pvgt", "Alibaba Cloud Shanghai - Telecom (China)"),
                ("pvgu", "Alibaba Cloud Shanghai - Unicom (China)"),
                ("pwg", "Perfect World Guangdong 1 (China)"),
                ("pwj", "Perfect World Tianjin (China)"),
                ("pwu", "Perfect World Hebei (China)"),
                ("pww", "Perfect World Wuhan (China)"),
                ("pwz", "Perfect World Zhejiang (China)"),
                ("scl", "Santiago (Chile)"),
                ("sea", "Seattle (Washington)"),
                ("seo", "Seoul (South Korea)"),
                ("sgp", "Singapore"),
                ("sham", "Perfect World Shanghai - Mobile (China)"),
                ("shat", "Perfect World Shanghai - Telecom (China)"),
                ("shau", "Perfect World Shanghai - Unicom (China)"),
                ("shb", "Perfect World (sha-4) Backbone (Shanghai, China)"),
                ("sto", "Stockholm - Kista (Sweden)"),
                ("sto2", "Stockholm - Bromma (Sweden)"),
                ("syd", "Sydney (Australia)"),
                ("tgdm", "Tencent Guangzhou - Mobile (China)"),
                ("tgdt", "Tencent Guangzhou - Telecom (China)"),
                ("tgdu", "Tencent Guangzhou - Unicom (China)"),
                ("tsnm", "Perfect World Tianjin - Mobile (China)"),
                ("tsnt", "Perfect World Tianjin - Telecom (China)"),
                ("tsnu", "Perfect World Tianjin - Unicom (China)"),
                ("tyo", "Tokyo Koto City (Japan)"),
                ("vie", "Vienna (Austria)"),
                ("waw", "Warsaw (Poland)")
            ];

            foreach ((string code, string desc) in knownValvePops)
            {
                string resolved = ServerFlagResolver.ResolveFlagPath(code, desc);
                Assert.False(string.IsNullOrWhiteSpace(resolved), $"Failed to resolve flag for {code} ({desc}).");
                Assert.Contains(Path.GetFileName(resolved), diskFiles);
            }
        }
    }
}
