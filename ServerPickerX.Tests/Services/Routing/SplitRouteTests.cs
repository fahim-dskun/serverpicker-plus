using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ServerPickerX.Services.Routing;
using Xunit;

namespace ServerPickerX.Tests.Services.Routing;

public class SplitRouteTests
{
    private static string Key => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    private static readonly Pop Frankfurt = new("fra", "Frankfurt", "", ["155.133.226.68", "155.133.226.70"]);
    private static WireProfile Profile() => WireProfile.Parse("VPS", $"""
        [Interface]
        PrivateKey = {Key}
        Address = 10.8.0.2/24, fd00::1/64
        DNS = 1.1.1.1
        PreUp = bad
        PostUp = bad
        PreDown = bad
        PostDown = bad
        [Peer]
        PublicKey = {Key}
        PresharedKey = {Key}
        Endpoint = example.org:51820
        AllowedIPs = 0.0.0.0/0,::/0,1.2.3.4/32
        """);

    [Fact]
    public void WindowsServiceReceivesOnlyExactTargetsAndSafeFields()
    {
        var p = Profile();
        var c = p.Configuration([.. Frankfurt.Addresses, Frankfurt.Addresses[0]], true);
        Assert.Contains("Address = 10.8.0.2/32", c);
        Assert.Contains("PersistentKeepalive = 25", c);
        Assert.Contains("PresharedKey = ", c);
        Assert.EndsWith("AllowedIPs = 155.133.226.68/32, 155.133.226.70/32\n", c);
        foreach (var bad in new[] { "0.0.0.0/0", "::/0", "DNS", "bad", "1.2.3.4", "PreUp", "PostUp", "PreDown", "PostDown" })
            Assert.DoesNotContain(bad, c);
        Assert.Throws<InvalidDataException>(() => p.Configuration(["155.133.226.68\nPostUp=bad"], true));
        Assert.Throws<InvalidDataException>(() => WireProfile.Parse("bad", p.ProfileText() + "\rPreUp=bad"));
        Assert.Throws<InvalidDataException>(() => WireProfile.Parse("bad", p.ProfileText() + "\n[Peer]"));
        Assert.Throws<ArgumentOutOfRangeException>(() => WindowsWireGuardTunnelService.Name(6));
    }

    [Fact]
    public void RequireExactWireGuardPeerAndDestinations()
    {
        if (!OperatingSystem.IsWindows()) return;
        string peer = Key;
        var routes = $"{peer}\t155.133.226.70/32 155.133.226.68/32\n";
        Assert.True(WindowsTunnelHost.ExactPeerRoutes(routes, peer, Frankfurt.Addresses));
        Assert.False(WindowsTunnelHost.ExactPeerRoutes(routes, Key, Frankfurt.Addresses));
        Assert.False(WindowsTunnelHost.ExactPeerRoutes(routes + "0.0.0.0/0", peer, Frankfurt.Addresses));
        Assert.False(WindowsTunnelHost.ExactPeerRoutes(routes, peer, [Frankfurt.Addresses[0]]));
    }

    [Fact]
    public void DpapiRoundTripProtectsProfileAndRejectsTampering()
    {
        if (!OperatingSystem.IsWindows()) return;
        var p = Profile();
        byte[] data = WindowsSecurity.Protect(p);
        Assert.DoesNotContain("PrivateKey", Encoding.UTF8.GetString(data));
        Assert.Equal(p.ProfileText(), WindowsSecurity.Unprotect(data).ProfileText());
        data[^1] ^= 1;
        Assert.ThrowsAny<CryptographicException>(() => { if (OperatingSystem.IsWindows()) WindowsSecurity.Unprotect(data); });
    }

    private sealed class Registration(HttpStatusCode status, string json) : HttpMessageHandler
    {
        public string? Request;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Assert.Equal("api.cloudflareclient.com", request.RequestUri!.Host);
            Request = await request.Content!.ReadAsStringAsync(token);
            return new HttpResponseMessage(status) { Content = new StringContent(json) };
        }
    }

    [Fact]
    public async Task WarpSendsOnlyPublicKeyAndPinsEndpointAndMtu()
    {
        string peer = Key;
        var handler = new Registration(HttpStatusCode.OK, JsonSerializer.Serialize(new
        {
            config = new { peers = new[] { new { public_key = peer, endpoint = "wrong.example.org" } },
                @interface = new { addresses = new { v4 = "172.16.0.2" } } }
        }));
        using var http = new HttpClient(handler);
        var warp = new WarpProfileGenerator(http);
        await Assert.ThrowsAsync<RouteError>(() => warp.RegisterAsync(false));
        Assert.Null(handler.Request);
        var p = await warp.RegisterAsync(true);
        Assert.Equal("engage.cloudflareclient.com:2408", p.Endpoint);
        Assert.Equal(1280, p.Mtu);
        Assert.Equal(peer, p.PublicKey);
        string secret = p.ProfileText().Split('\n')[1]["PrivateKey = ".Length..];
        Assert.DoesNotContain(secret, handler.Request!);
        using var request = JsonDocument.Parse(handler.Request!);
        var pub = new byte[32];
        Org.BouncyCastle.Math.EC.Rfc7748.X25519.GeneratePublicKey(Convert.FromBase64String(secret), 0, pub, 0);
        Assert.Equal(Convert.ToBase64String(pub), request.RootElement.GetProperty("key").GetString());
    }

    [Theory]
    [InlineData(429, "{}")]
    [InlineData(503, "offline")]
    [InlineData(200, "{")]
    [InlineData(200, """{"config":{"peers":[]}}""")]
    [InlineData(200, """{"config":{"peers":[{"public_key":"bad"}],"interface":{"addresses":{"v4":"172.16.0.2"}}}}""")]
    public async Task WarpErrorsOfferImport(int code, string json)
    {
        using var client = new HttpClient(new Registration((HttpStatusCode)code, json));
        var ex = await Assert.ThrowsAsync<RouteError>(() => new WarpProfileGenerator(client).RegisterAsync(true));
        Assert.Contains("import", ex.Message.ToLowerInvariant());
    }

    private sealed class Host : IWindowsTunnelHost
    {
        public HashSet<string> Services = [], Configs = [];
        public int Starts, Stops;
        public bool Handshake = true;
        public bool OwnedService(string name) => Services.Contains(name);
        public bool HasConfig(string name) => Configs.Contains(name);
        public void DeleteConfig(string name) => Configs.Remove(name);
        public int? Adapter(string name) => Services.Contains(name) ? 10 : null;
        public bool Removed(int index) => true;
        public Task Install(string name, WireProfile profile, string[] ips, CancellationToken token)
        {
            Starts++;
            Services.Add(name);
            Configs.Add(name);
            return Task.CompletedTask;
        }
        public Task Uninstall(string name)
        {
            Stops++;
            Services.Remove(name);
            return Task.CompletedTask;
        }
        public Task<bool> Ready(string name, string key, string[] ips, CancellationToken token)
            => Task.FromResult(Handshake);
    }

    [Fact]
    public async Task StaleRecoveryRespectsOwnershipAndDeletesOnlyKnownSlots()
    {
        var host = new Host { Services = ["spplus-route", "personal"], Configs = ["spplus-route-2", "personal"] };
        var service = new WindowsWireGuardTunnelService(host);
        Assert.True(service.Leftovers());
        await service.DisconnectAsync(true);
        Assert.False(service.Leftovers());
        Assert.Equal("personal", Assert.Single(host.Services));
        Assert.Equal("personal", Assert.Single(host.Configs));
    }

    [Fact]
    public async Task CancellationDuringHandshakeRemovesServiceAndProfile()
    {
        var host = new Host { Handshake = false };
        var service = new WindowsWireGuardTunnelService(host);
        using var cancel = new CancellationTokenSource();
        Task connect = service.ConnectAsync(Profile(), 0, [Frankfurt], cancel.Token);
        Assert.True(service.Leftovers());
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => connect);
        Assert.False(service.Leftovers());
        Assert.Equal(1, host.Stops);
    }

    [Fact]
    public async Task WinnersNarrowTheAppliedRoutesAndAllDirectDisconnects()
    {
        var host = new Host();
        var routes = new SplitRoutes(new WindowsWireGuardTunnelService(host));
        var profile = Profile();
        Assert.False(SplitRoutes.MayCompare(true, false, false));
        Assert.True(SplitRoutes.MayCompare(false, false, false));
        var picks = new Dictionary<Pop, (WireProfile, Quality)> { [Frankfurt] = (profile, new(30, 0)) };
        await routes.ApplyAsync(picks, ["fra"], [profile], default);
        await routes.ApplyAsync(picks, ["fra"], [profile], default);
        Assert.Equal(1, host.Starts);
        Assert.Equal("spplus-route", Assert.Single(host.Services));
        Assert.Empty(host.Configs);
        await routes.ApplyAsync(picks, [], [profile], default);
        Assert.Empty(host.Services);
        await routes.ApplyAsync(picks, ["fra"], [profile], default);
        await routes.ApplyAsync([], ["fra"], [profile], default);
        Assert.Empty(host.Services);
        Assert.Empty(routes.Active);
    }
}
