using System.Text.Json;
using Moq;
using ServerPickerX.Models;
using ServerPickerX.Services.Lifecycle;
using ServerPickerX.Services.Loggers;
using ServerPickerX.Services.Party;
using ServerPickerX.Services.Servers;
using ServerPickerX.Services.SystemFirewalls;
using ServerPickerX.Settings;

namespace ServerPickerX.Tests.Services.Party;

public class PartyTests
{
    private readonly ServerDefinitionProvider _definitions = new(Mock.Of<ILoggerService>());

    [Theory]
    [InlineData("abc-234")]
    [InlineData("ABC234")]
    [InlineData("serverpickerplus://join/ABC-234")]
    [InlineData("SERVERPICKERPLUS://JOIN/abc234")]
    public void NormalizesInvites(string input) => Assert.Equal("ABC234", PartyProtocol.Normalize(input));

    [Theory]
    [InlineData("serverpickerplus://join/ABC-123")]
    [InlineData("ABCOIL")]
    [InlineData("abc-230")]
    [InlineData("ABC234\n")]
    [InlineData("ABC234; echo test")]
    [InlineData("serverpickerplus://join@evil.com/ABC234")]
    [InlineData("serverpickerplus://join/ABC234?server=evil")]
    [InlineData("serverpickerplus://join/../ABC234")]
    [InlineData("serverpickerplus://join/%41BC234")]
    [InlineData("serverpickerplus://join/ABC234\" --other")]
    [InlineData("a-bc234")]
    public void RejectsAmbiguousOrMalformedInvites(string input) => Assert.Null(PartyProtocol.Normalize(input));

    [Fact]
    public void EndpointsRequireTlsExceptLocalDevelopment()
    {
        Assert.Equal("ws://localhost:8787/create", PartyProtocol.Endpoint("ws://localhost:8787", null).AbsoluteUri);
        Assert.Throws<ArgumentException>(() => PartyProtocol.Endpoint("ws://example.org", "ABC234"));
        Assert.Throws<ArgumentException>(() => PartyProtocol.Endpoint("wss://example.org", "../create"));
    }

    [Fact]
    public void RejectsAdditionalInstructionsAndAddresses()
    {
        using var extra = JsonDocument.Parse("""{"type":"state_update","revision":1,"gameId":"cs2","blockedClusterIds":[],"command":"reset"}""");
        using var ip = JsonDocument.Parse("""{"type":"state_update","revision":2,"gameId":"cs2","blockedClusterIds":["192.0.2.2"]}""");
        Assert.Null(PartyProtocol.ParseState(extra.RootElement));
        Assert.Null(PartyProtocol.ParseState(ip.RootElement));
    }

    [Fact]
    public async Task LateJoinPauseResumeAndRestoreUseOnlyLocalRules()
    {
        var definition = _definitions.GetServerDefinitionById("cs2")!;
        var data = new MockServerDataService(definition).GetServerData();
        var host = new MockFirewallService();
        var member = new MockFirewallService();
        var publisher = new PartyFirewall(host);
        var mirror = new PartyFirewall(member);
        var session = new PartySession { Id = "member" };
        var fra = data.UnclusteredServers.Single(s => s.Name == "fra");
        var lax = data.UnclusteredServers.Single(s => s.Name == "lax");
        await member.BlockServersAsync("cs2", definition.GameMode, [fra]);
        await member.BlockServersAsync("deadlock", "Deadlock", [lax]);
        await host.BlockServersAsync("cs2", definition.GameMode, [lax]);
        await mirror.CaptureAsync();
        var first = new PartyState(1, "cs2", await publisher.ReadBlockedAsync("cs2", data));
        Assert.True(session.Receive(first));
        await mirror.ApplyAsync(first, definition, data);
        Assert.Equal(["lax"], await mirror.ReadBlockedAsync("cs2", data));

        session.Paused = true;
        await host.UnblockServersAsync("cs2", definition.GameMode, [lax]);
        Assert.False(session.Receive(new PartyState(2, "cs2", await publisher.ReadBlockedAsync("cs2", data))));
        Assert.False(session.Receive(first));
        Assert.Equal(["lax"], await mirror.ReadBlockedAsync("cs2", data));
        session.Paused = false;
        await mirror.ApplyAsync(session.Latest!, definition, data);
        Assert.Empty(await mirror.ReadBlockedAsync("cs2", data));
        await mirror.RestoreAsync();
        Assert.Equal(["fra"], await mirror.ReadBlockedAsync("cs2", data));
        Assert.Equal(["lax"], await mirror.ReadBlockedAsync("deadlock", data));
    }

    [Fact]
    public async Task UnknownIdsAndFailedWritesPreserveTheCurrentSelection()
    {
        var definition = _definitions.GetServerDefinitionById("cs2")!;
        var data = new MockServerDataService(definition).GetServerData();
        var fw = new MockFirewallService();
        var rules = new PartyFirewall(fw);
        await fw.BlockServersAsync("cs2", definition.GameMode, [data.UnclusteredServers.First()]);
        await rules.CaptureAsync();
        Assert.False(PartyFirewall.IsKnown(new(1, "unknown", []), _definitions.GetServerDefinitionById("unknown"), data));
        await Assert.ThrowsAsync<InvalidDataException>(() => rules.ApplyAsync(new(2, "cs2", ["lax", "fake"]), definition, data));
        fw.FailingServerKeys.Add("lax");
        await Assert.ThrowsAsync<IOException>(() => rules.ApplyAsync(new(3, "cs2", ["lax"]), definition, data));
        Assert.Equal(["fra"], await rules.ReadBlockedAsync("cs2", data));
    }

    [Fact]
    public async Task NewHostCanUnblockAGroupAfterReceivingIndividualRules()
    {
        var definition = _definitions.GetServerDefinitionById("cs2")!;
        var data = new MockServerDataService(definition).GetServerData();
        var mirror = new PartyFirewall(new MockFirewallService());
        await mirror.CaptureAsync();
        await mirror.ApplyAsync(new(1, "cs2", ["lax", "fra", "ams"]), definition, data);
        var group = new ServerModel { Name = "cluster", Description = "Europe" };
        group.RelayModels.AddRange(data.UnclusteredServers.Where(s => s.Name is "fra" or "ams")
            .SelectMany(s => s.RelayModels));
        Assert.True((await mirror.UnblockAsync(definition, data, [group])).Succeeded);
        Assert.Equal(["lax"], await mirror.ReadBlockedAsync("cs2", data));
    }

    [Fact]
    public void TransferAndFailoverClearPauseAndPreventEchoes()
    {
        var session = new PartySession { Id = "next", Paused = true };
        Assert.False(session.SetHost("original"));
        Assert.True(session.SetHost("next"));
        Assert.True(session.IsHost);
        Assert.False(session.Paused);
        Assert.False(session.Receive(new(1, "cs2", ["lax"])));
        Assert.True(session.SetHost("original"));
        Assert.False(session.IsHost);
        Assert.True(session.Receive(new(2, "cs2", [])));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ActivationForwardsOnlyTheNormalizedCode()
    {
        var logger = new Mock<ILoggerService>();
        logger.Setup(l => l.LogWarningAsync(It.IsAny<string>())).Callback<string>(Console.WriteLine).Returns(Task.CompletedTask);
        using var listener = new AppLifecycleCoordinator(new MockFirewallService(), new JsonSetting(), logger.Object)
        {
            PipeName = $"PartyTest_{Guid.NewGuid():N}"
        };
        var result = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        listener.StartActivationListener(code => result.TrySetResult(code));
        listener.SignalPrimaryInstanceToActivate("serverpickerplus://join/abc-234");
        Assert.Equal("ABC234", await result.Task.WaitAsync(TimeSpan.FromSeconds(5)));
    }
}
