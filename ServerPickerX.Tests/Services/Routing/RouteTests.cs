using ServerPickerX.Services.Routing;
using ServerPickerX.Services.Versions;
using Xunit;

namespace ServerPickerX.Tests.Services.Routing;

public class RouteTests
{
#if ROUTE_LIVE
    [Fact]
    public async Task NativeRouteSmoke()
    {
        if (OperatingSystem.IsWindows())
        {
            using var end = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            await Task.Run(() => KernelNetwork.Listen(new RelayMonitor("cs2", []), end.Token))
                .WaitAsync(TimeSpan.FromSeconds(10));
            Assert.True(end.IsCancellationRequested);
            return;
        }
        // CI only, under unshare --net. No external network or physical adapter.
        Assert.Equal("lo", Path.GetFileName(Assert.Single(Directory.GetDirectories("/sys/class/net"))));
        var key = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        var peer = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        var profile = WireProfile.Parse("Test", $"[Interface]\nAddress=10.11.12.13/24\nPrivateKey={key}\n[Peer]\nPublicKey={peer}\nEndpoint=127.0.0.1:51820\nAllowedIPs=0.0.0.0/0");
        var backend = new SplitRoutes();
        try
        {
            await backend.Connect(profile, 0, [A]);
            var routes = await RouteTools.Run("/usr/sbin/ip", ["-4", "route", "show"]);
            Assert.Contains(A.Addresses[0], routes);
            Assert.DoesNotContain("default", routes);
            Assert.Contains(A.Addresses[0] + "/32", await RouteTools.Run("/usr/bin/wg", ["show", "sppwg0", "allowed-ips"]));
            await new SplitRoutes().Clear(true);
            Assert.False(Directory.Exists("/sys/class/net/sppwg0"));
        }
        finally { await backend.Clear(); }
    }
#endif
    private static readonly Pop A = new("sea", "Seattle", "", ["155.133.230.1"]);
    private static readonly Pop B = new("fra", "Frankfurt", "", ["155.133.231.1"]);
    private static readonly Pop C = new("ams", "Amsterdam", "", ["155.133.232.1"]);

    [Fact]
    public async Task EtwUsesRemoteAddressAndPayloadPidOnlyForSelectedGame()
    {
        var m = new RelayMonitor("deadlock", [A]);
        byte[] data = new byte[20];
        data[0] = 44;
        System.Net.IPAddress.Parse(A.Addresses[0]).GetAddressBytes().CopyTo(data, 8);
        Assert.Equal(A.Addresses[0], RelayMonitor.Remote(42, data));
        Assert.Equal("0.0.0.0", RelayMonitor.Remote(43, data));
        Assert.Null(RelayMonitor.Remote(58, data));
        Assert.Null(RelayMonitor.Remote(42, []));
        if (!OperatingSystem.IsWindows()) return;
        for (int i = 0; i < 6; i++) m.Observe(42, data, _ => "cs2.exe");
        Assert.Null(await m.ReadAsync(default));
        for (int i = 0; i < 6; i++) m.Observe(42, data, pid => pid == 44 ? @"C:\game\bin\win64\project8.exe" : null);
        Assert.Equal(A, await m.ReadAsync(default));
    }

    [Fact]
    public void ConntrackRejectsStaleTcpAndUnansweredFlows()
    {
        var m = new RelayMonitor("cs2", [A]);
        var line = "ipv4 2 udp 17 100 src=192.168.0.1 dst=155.133.230.1 sport=2222 dport=27015 [ASSURED]";
        Assert.Null(m.Conntrack([line]));
        Assert.Null(m.Conntrack([line.Replace("100", "99")]));
        Assert.Equal(A, m.Conntrack([line]));
        Assert.Null(m.Conntrack([line.Replace("udp", "tcp"), line.Replace("ASSURED", "UNREPLIED")]));
    }

    [Fact]
    public void ConsoleDetailsNeverIncludeChatOrRawLines()
    {
        Assert.Equal("server pop fra · backup relay ams · front 18ms · back 9ms",
            RelayMonitor.ParseLog("server pop: fra, backup relay=ams, front 18ms back 9ms"));
        Assert.Null(RelayMonitor.ParseLog("some chat message"));
    }

    [Fact]
    public void GuardNeedsTwoDistinctAlternativesAndContinuousDegradation()
    {
        var ok = new Quality(55, 0);
        Assert.False(FailoverGuard.Safe(A, [(A, ok), (B, ok), (B, ok), (C, new(90, 1))]));
        Assert.True(FailoverGuard.Safe(A, [(B, ok), (C, ok)]));
        var guard = new FailoverGuard();
        Assert.False(guard.Sustained(ok, 0));
        Assert.False(guard.Sustained(new(81, 0), 1000));
        Assert.False(guard.Sustained(ok, 10000));
        Assert.False(guard.Sustained(new(55, 3), 11000));
        Assert.False(guard.Sustained(new(55, 3), 20999));
        Assert.True(guard.Sustained(new(55, 3), 21000));
    }

    [Fact]
    public async Task FiveSecondTimeoutRemovesOnlyTemporaryBlock()
    {
        int removed = 0;
        var start = Environment.TickCount64;
        await FailoverGuard.Hold(A, _ => Task.CompletedTask, () => { removed++; return Task.CompletedTask; },
            new TaskCompletionSource<Pop>().Task, default);
        Assert.InRange(Environment.TickCount64 - start, 4900L, 9000L);
        Assert.Equal(1, removed);
    }

    [Fact]
    public async Task ConfirmedSwitchIsCleanedWhenMonitoringStops()
    {
        bool blocked = false;
        using var stop = new CancellationTokenSource();
        var hold = FailoverGuard.Hold(A, _ => { blocked = true; return Task.CompletedTask; },
            () => { blocked = false; return Task.CompletedTask; }, Task.FromResult(B), stop.Token);
        Assert.True(blocked);
        stop.Cancel();
        await hold;
        Assert.False(blocked);
    }

    [Fact]
    public void ProfileIsRebuiltFromAnAllowlist()
    {
        var key = Convert.ToBase64String(Enumerable.Repeat((byte)7, 32).ToArray());
        var profile = WireProfile.Parse("Home", $"""
            [Interface]
            Address=10.1.1.2/24,fd00::2/64
            PrivateKey={key}
            PostUp=anything
            DNS=1.1.1.1
            [Peer]
            PublicKey={key}
            AllowedIPs=0.0.0.0/0, ::/0, 10.1.0.0/16
            Endpoint=vpn.example.org:51820
            """);
        var config = profile.Configuration(A.Addresses);
        Assert.Contains("AllowedIPs = 155.133.230.1/32", config);
        foreach (var forbidden in new[] { "0.0.0.0/0", "::/0", "DNS", "PostUp", "10.1.0.0" })
            Assert.DoesNotContain(forbidden, config);
        Assert.Throws<InvalidDataException>(() => profile.Configuration(["0.0.0.0/0"]));
        Assert.Throws<InvalidDataException>(() => profile.Configuration(["192.168.1.1"]));
        Assert.Throws<InvalidDataException>(() => profile.Configuration([]));
    }

    [Theory]
    [InlineData(92, 2, true)]
    [InlineData(93, 2, false)]
    [InlineData(100, 1, true)]
    [InlineData(101, 0, false)]
    [InlineData(42, 3, false)]
    [InlineData(-1, 100, false)]
    public void NeverChooseSlowerOrLossierPath(int ms, int loss, bool wins) =>
        Assert.Equal(wins, new Quality(ms, loss).Beats(new(100, 2), 8));

    [Fact]
    public void VelopackBuildsFreshSourcesForEachChannel()
    {
        var stable = WindowsUpdater.Source(false);
        var beta = WindowsUpdater.Source(true);
        Assert.False(stable.Prerelease);
        Assert.True(beta.Prerelease);
        Assert.False(WindowsUpdater.Source(false).Prerelease);
        Assert.Equal("https://github.com/fahim-dskun/serverpicker-plus", beta.RepoUri.AbsoluteUri.TrimEnd('/'));
    }
}
