#if WG_SMOKE
using System.Security.Cryptography;
using ServerPickerX.Services.Routing;
using Org.BouncyCastle.Math.EC.Rfc7748;
using Xunit;

namespace ServerPickerX.Tests.Services.Routing;

// Runs only on a disposable GitHub-hosted Windows VM. All handshake traffic stays on loopback.
public class WindowsServiceSmokeTests
{
    private static string Public(byte[] secret)
    {
        var key = new byte[32];
        X25519.GeneratePublicKey(secret, 0, key, 0);
        return Convert.ToBase64String(key);
    }

    private static WireProfile Profile(byte[] secret, byte[] peer, string address, int port) =>
        WireProfile.Parse("Test", $"""
            [Interface]
            Address = {address}/32
            PrivateKey = {Convert.ToBase64String(secret)}
            [Peer]
            PublicKey = {Public(peer)}
            Endpoint = 127.0.0.1:{port}
            """);

    [Fact]
    public async Task WindowsServiceSmoke()
    {
        Assert.True(OperatingSystem.IsWindows());
        if (!OperatingSystem.IsWindows()) return;
        Assert.Equal("true", Environment.GetEnvironmentVariable("GITHUB_ACTIONS"));
        var tools = WindowsTunnelHost.Find();
        Assert.NotNull(tools);
        var host = new WindowsTunnelHost();
        var service = new WindowsWireGuardTunnelService(host);
        Assert.False(service.Leftovers());
        var a = RandomNumberGenerator.GetBytes(32);
        var b = RandomNumberGenerator.GetBytes(32);
        const string peerName = "spplus-route-2";
        var peer = Profile(b, a, "10.77.43.2", 51829);
        var pop = new Pop("fra", "Frankfurt", "", ["155.133.226.68"]);
        try
        {
            WindowsSecurity.Write(WindowsSecurity.Saved, WindowsSecurity.Protect(peer));
            Assert.Equal(peer.ProfileText(), WindowsSecurity.Load()!.ProfileText());
            await host.Install(peerName, peer.Configuration(["155.133.226.70"], true), default);
            WindowsSecurity.CheckPrivate(new FileInfo(Path.Combine(WindowsSecurity.Root, peerName + ".conf")));
            for (int i = 0; i < 40 && host.Adapter(peerName) == null; i++) await Task.Delay(200);
            Assert.True(host.OwnedService(peerName));
            Assert.NotNull(host.Adapter(peerName));
            var port = int.Parse((await RouteTools.Run(tools.Wg, ["show", peerName, "listen-port"])).Trim());
            Assert.InRange(port, 1, 65535);
            var client = Profile(a, b, "10.77.43.1", port);
            await service.ConnectAsync(client, 0, [pop], default);
            Assert.True(host.OwnedService("spplus-route"));
            Assert.False(host.HasConfig("spplus-route"));
            Assert.True(WindowsTunnelHost.Covers(host.Adapter("spplus-route")!.Value, pop.Addresses));
            await service.DisconnectAsync(false);
            Assert.False(host.OwnedService("spplus-route"));
            Assert.True(host.OwnedService(peerName));
        }
        finally
        {
            WindowsSecurity.Delete(WindowsSecurity.Saved);
            await new WindowsWireGuardTunnelService(host).DisconnectAsync(true);
        }
        Assert.False(service.Leftovers());
        Assert.Null(host.Adapter(peerName));
    }
}
#endif
