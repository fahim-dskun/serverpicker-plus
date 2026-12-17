using System.Net;
using System.Text.Json.Nodes;
using ServerPickerX.Services.Loggers;
using ServerPickerX.Services.Network;
using ServerPickerX.Services.Routing;
using Xunit;

namespace ServerPickerX.Tests.Services;

public sealed class RuntimeTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory("SPPlusTests-");
    private string PathToLog => Path.Combine(_dir.FullName, "app.log");
    public void Dispose() => _dir.Delete(true);

    [Fact]
    public async Task LogWritesAreImmediatelyReadableAndSerialized()
    {
        var logger = new FileLoggerService(PathToLog, 65536);
        await logger.LogInfoAsync("[Party] Connected.");
        Assert.Matches(@"^\[\d{4}-\d{2}-\d{2} \d\d:\d\d:\d\d\] \[INFO\] \[Party\] Connected\.", File.ReadAllText(PathToLog));
        await Task.WhenAll(Enumerable.Range(0, 32).Select(i => Task.Run(() =>
            new FileLoggerService(PathToLog, 65536).LogWarningAsync($"item={i}\nnext"))));
        Assert.Equal(33, File.ReadLines(PathToLog).Distinct().Count());
    }

    [Fact]
    public async Task RotationKeepsFiveBoundedFilesIncludingCurrent()
    {
        var logger = new FileLoggerService(PathToLog, 128);
        for (int i = 0; i < 32; i++) await logger.LogInfoAsync($"Event {i} recorded");
        Assert.Contains("Event 31", File.ReadAllText(PathToLog));
        var files = _dir.GetFiles();
        Assert.Equal(5, files.Length);
        Assert.All(files, file => Assert.InRange(file.Length, 1, 128));
    }

    [Theory]
    [InlineData("PrivateKey = ")]
    [InlineData("pReSharedKey = ")]
    [InlineData("Authorization: Bearer ")]
    [InlineData("host_secret: ")]
    [InlineData("hostToken=")]
    [InlineData("serverpickerplus://join/")]
    public async Task SensitiveRecordsNeverReachTheFile(string prefix)
    {
        var log = new FileLoggerService(PathToLog, 2048);
        await log.LogErrorAsync("Failed", prefix + "test-material");
        await log.LogInfoAsync(Convert.ToBase64String(new byte[32]));
        Assert.All(File.ReadAllLines(PathToLog), line => Assert.EndsWith("[redacted]", line));
        Assert.DoesNotContain("test-material", File.ReadAllText(PathToLog));
    }

    [Theory]
    [InlineData("Ethernet 4-NordVPN light-weight firwall module.-0000")]
    [InlineData("vEthernet (Default Switch)-NordVPN light-weight firewall module.-0000")]
    [InlineData("ZeroTier One [abc]-NordVPN light-weight firwall module.-0000")]
    [InlineData("Intel Ethernet NordVPN")]
    [InlineData("Realtek Wi-Fi VPN")]
    [InlineData("Killer Network WireGuard")]
    [InlineData("vEthernet (Proton VPN)")]
    [InlineData("NordVPN WFP Native MAC")]
    [InlineData("NordVPN WFP 802.3")]
    [InlineData("NordVPN Filter Driver")]
    [InlineData("NordVPN QoS Packet Scheduler")]
    [InlineData("NordVPN Npcap Packet Driver")]
    public void IgnoreBindingsAndHardware(string name)
    {
        var scan = new ConflictScan();
        scan.Adapter(name, "NordVPN", true, true, true, true);
        Assert.Empty(scan.Warnings);
        Assert.Empty(scan.Notes);
    }

    [Theory]
    [InlineData("ZeroTier One [a]", "ZeroTier")]
    [InlineData("Tailscale", "Tailscale")]
    [InlineData("Radmin VPN", "Radmin")]
    [InlineData("LogMeIn Hamachi", "Hamachi")]
    public void DistinguishMeshFromExitNode(string name, string label)
    {
        var scan = new ConflictScan();
        scan.Adapter(name, "Virtual LAN", true, true, false, false);
        Assert.Contains(label, Assert.Single(scan.Notes));
        Assert.Empty(scan.Warnings);
        scan.Adapter(name, "", true, true, true, false);
        Assert.Contains("Exit route", Assert.Single(scan.Warnings));
        Assert.Empty(scan.Notes);
    }

    [Theory]
    [InlineData("spplus-route")]
    [InlineData("WireGuardTunnel$spplus-route")]
    [InlineData("spplus-route-6")]
    [InlineData("sppwg2")]
    public void OwnDeviceNeverWarns(string name)
    {
        var scan = new ConflictScan();
        scan.Adapter(name, "WireGuard Tunnel", true, true, false, true);
        Assert.Empty(scan.Warnings);
        Assert.Contains("ServerPicker+", Assert.Single(scan.Notes));
    }

    [Theory]
    [InlineData("NordLynx", "NordVPN")]
    [InlineData("CloudflareWARP", "Cloudflare WARP")]
    [InlineData("Proton VPN", "Proton VPN")]
    [InlineData("Mullvad", "Mullvad")]
    [InlineData("wg0", "WireGuard")]
    [InlineData("TAP-Windows Adapter", "OpenVPN")]
    public void RequireActivePathAndPreferProviderToDriver(string name, string label)
    {
        var scan = new ConflictScan();
        scan.Adapter(name, "WireGuard", false, true, true, true);
        scan.Adapter(name, "WireGuard", true, false, false, false);
        Assert.Empty(scan.Notes);
        scan.Adapter(name, "WireGuard", true, true, false, false);
        Assert.Empty(scan.Warnings);
        scan.Adapter(name, "WireGuard", true, true, false, true);
        Assert.Contains(label, Assert.Single(scan.Warnings));
    }

    [Theory]
    [InlineData("ExitLag.exe", "ExitLagService")]
    [InlineData("gubooster", "GearUP Booster")]
    [InlineData("NoPing", "NoPingService")]
    [InlineData("mudrun", "mudflow")]
    [InlineData("UU.exe", "uubooster")]
    [InlineData("LagoFast", "LagoFast.exe")]
    [InlineData("Proxifier.exe", "ProxifierService")]
    public void DeduplicateProcessesAndServices(string app, string service)
    {
        var scan = new ConflictScan();
        scan.Running("NordVPNService");
        scan.Running("notexitlag.exe");
        Assert.Empty(scan.Warnings);
        scan.Running(app);
        Assert.Single(scan.Warnings);
        scan.Running(service);
        Assert.Single(scan.Warnings);
    }

    [Fact]
    public async Task ReadOnlyPlatformProbe()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var result = await NetworkPolicyProbe.Scan(["155.133.226.68"], timeout.Token);
        Assert.DoesNotContain(result.Warnings, w => w.StartsWith("ServerPicker+", StringComparison.Ordinal));
        if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true" && OperatingSystem.IsWindows())
        {
            foreach (var required in new[] { "Running apps", "Services", "Drivers", "Hardware interfaces", "Windows Firewall policy", "IPv4 routes" })
                Assert.DoesNotContain(result.Notes, note => note.StartsWith(required + " ·", StringComparison.Ordinal));
        }
        Console.WriteLine($"Warnings={result.Warnings.Length}, notes={result.Notes.Length}, complete={result.Complete}");
        foreach (string line in result.Notes.Where(l => l.Contains("Could not verify"))) Console.WriteLine(line);
    }

    private sealed class Transport(int status, bool wrapped, bool fallback) : HttpMessageHandler
    {
        public int Calls;
        public readonly string Peer = Convert.ToBase64String(Enumerable.Repeat((byte)7, 32).ToArray());
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Calls++;
            Assert.Equal("a-6.38.9-5641", request.Headers.GetValues("CF-Client-Version").Single());
            Assert.Contains("6.38.9-5641", request.Headers.UserAgent.ToString());
            Assert.Equal("application/json", request.Headers.Accept.Single().MediaType);
            Assert.Equal("UTF-8", request.Content!.Headers.ContentType!.CharSet);
            var payload = JsonNode.Parse(await request.Content.ReadAsStringAsync(token))!;
            if (Calls == 1)
            {
                Assert.Equal(HttpMethod.Post, request.Method);
                Assert.Null(request.Headers.Authorization);
                Assert.Matches(@"T\d\d:\d\d:\d\d\.\d{3}\+00:00$", payload["tos"]!.ToString());
                Assert.Equal(32, Convert.FromBase64String(payload["key"]!.ToString()).Length);
            }
            else
            {
                Assert.Equal(HttpMethod.Patch, request.Method);
                Assert.EndsWith("/reg/abc", request.RequestUri!.AbsolutePath);
                Assert.Equal("Bearer hidden-auth", request.Headers.Authorization!.ToString());
                Assert.True(payload["warp_enabled"]!.GetValue<bool>());
            }
            var endpoint = fallback ? new { v4 = "162.159.192.1:0", host = "" } :
                new { v4 = "", host = "engage.cloudflareclient.com:2408" };
            var device = new { id = "abc", token = "hidden-auth", warp_enabled = false,
                config = new { @interface = new { addresses = new { v4 = "172.16.0.2" } },
                    peers = new[] { new { public_key = Peer, endpoint } } } };
            var response = new HttpResponseMessage((HttpStatusCode)status)
            {
                Content = new StringContent(status != 200
                    ? """{"errors":[{"code":1000,"message":"Invalid registration request"}],"token":"hidden-auth"}"""
                    : Calls == 2 ? """{"warp_enabled":true}""" :
                    System.Text.Json.JsonSerializer.Serialize<object>(wrapped ? new { result = device } : device))
            };
            response.Headers.Add("CF-Ray", "abc123-ORD");
            return response;
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task RegistrationEnablesDeviceAndUsesOnePort(bool wrapped, bool fallback)
    {
        var handler = new Transport(200, wrapped, fallback);
        using var http = new HttpClient(handler);
        var p = await new WarpProfileGenerator(http, new FileLoggerService(PathToLog, 4096)).RegisterAsync(true);
        Assert.Equal(2, handler.Calls);
        Assert.Equal(fallback ? "162.159.192.1:2408" : "engage.cloudflareclient.com:2408", p.Endpoint);
        string log = File.ReadAllText(PathToLog);
        Assert.Contains("Activation HTTP 200", log);
        Assert.DoesNotContain("hidden-auth", log);
        Assert.DoesNotContain(handler.Peer, log);
    }

    [Theory]
    [InlineData(400)]
    [InlineData(403)]
    [InlineData(429)]
    public async Task RegistrationFailureIncludesStatusAndSafeTrace(int status)
    {
        var handler = new Transport(status, false, false);
        using var http = new HttpClient(handler);
        var error = await Assert.ThrowsAsync<RouteError>(() =>
            new WarpProfileGenerator(http, new FileLoggerService(PathToLog, 4096)).RegisterAsync(true));
        Assert.Contains($"HTTP {status}", error.Message);
        Assert.Equal(1, handler.Calls);
        string log = File.ReadAllText(PathToLog);
        Assert.Contains($"HTTP {status}", log);
        Assert.Contains("abc123-ORD", log);
        Assert.Contains("code 1000", log);
        Assert.DoesNotContain("hidden-auth", log);
    }
}
