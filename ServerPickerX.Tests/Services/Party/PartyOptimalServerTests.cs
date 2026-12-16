using ServerPickerX.Services.Party;

namespace ServerPickerX.Tests.Services.Party;

public class PartyOptimalServerTests
{
    private static IReadOnlyList<PartyRecommendation> Rank(int n, params (string Id, int?[] Pings)[] servers)
        => PartyOptimalServerService.Rank(n, servers.ToDictionary(s => s.Id, s => s.Pings));

    [Fact]
    public void JapanIsTheMiddleGroundForUsAndBangladesh()
    {
        var picks = Rank(2, ("lax", [10, 181]), ("tyo", [120, 118]), ("sin", [190, 30]));
        Assert.Equal(["tyo", "lax", "sin"], picks.Select(p => p.Id));
        Assert.Equal(PartyPick.MiddleGround, picks[0].Kind);
        Assert.Equal(PartyPick.LastResort, picks[2].Kind);
    }

    [Fact]
    public void LondonBeatsJapanAndWinsTheDistinctMajoritySlot()
    {
        var picks = Rank(3, ("lhr", [95, 8, 180]), ("tyo", [120, 200, 110]), ("fra", [105, 40, 155]), ("ams", [99, 60, 160]));
        Assert.Equal(["fra", "lhr", "ams", "tyo"], picks.Select(p => p.Id));
        Assert.Equal(PartyPick.Majority, picks[1].Kind);
        Assert.Equal(95, picks[1].Majority);
    }

    [Fact]
    public void EvenGroupsRequireAStrictMajority()
    {
        var picks = Rank(4, ("a", [100, 100, 100, 100]), ("b", [5, 6, 170, 180]), ("c", [30, 40, 90, 185]));
        Assert.Equal("c", picks[1].Id);
        Assert.Equal(90, picks[1].Majority);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    public void OnlyOneOutlierCanPromoteALowLatencySquad(int n)
    {
        int?[] Values(int low, int peak) => [.. Enumerable.Repeat<int?>(low, n - 1), peak];
        var two = Values(20, 188);
        two[^2] = 186;
        var picks = Rank(n, ("balanced", Values(100, 120)), ("second", Values(105, 130)),
            ("squad", Values(65, 200)), ("two", two), ("bad", Values(8, 201)), ("slow", Values(111, 190)));
        Assert.Equal(["balanced", "squad", "second", "two", "slow"], picks.Select(p => p.Id));
        Assert.Equal(PartyPick.Squad, Assert.Single(picks, p => p.Id == "squad").Kind);
        Assert.All(picks.Skip(3), p => Assert.Equal(PartyPick.LastResort, p.Kind));
    }

    [Fact]
    public void NoExceptionForFourPlayersOrWhenTheMajorityAlreadyHasBetterPing()
    {
        Assert.Equal(PartyPick.LastResort, Assert.Single(Rank(4, ("a", [1, 2, 3, 186]))).Kind);
        var picks = Rank(5, ("a", [5, 5, 5, 5, 80]), ("b", [50, 60, 70, 80, 186]), ("c", [50, 60, 70, 80, 100]));
        Assert.Equal("c", picks[1].Id);
    }

    [Fact]
    public void NeverFillWithHighPingOrMissingSamples()
    {
        var picks = Rank(2, ("a", [185, 30]), ("b", [null, 10]), ("c", [10]), ("d", [201, 5]), ("e", [2, 200]));
        Assert.Equal(["a", "e"], picks.Select(p => p.Id));
        Assert.Empty(Rank(2, ("a", [null, 1]), ("b", [1, -1])));
        Assert.Empty(Rank(0, ("empty", [])));
    }

    [Fact]
    public void OnlyTheLeastBadReachableFallbackGetsAWarning()
    {
        var fallback = Assert.Single(Rank(2, ("a", [201, 175]), ("b", [210, 5]), ("c", [null, 1])));
        Assert.Equal("a", fallback.Id);
        Assert.Equal(PartyPick.HighPing, fallback.Kind);
        Assert.Contains(">200", fallback.Label(2));
    }

    [Fact]
    public void TiesUseMeanThenSpreadThenOrdinalIdWithFiveDistinctResults()
    {
        var picks = Rank(3, ("f", [100, 100, 100]), ("a", [80, 80, 100]), ("d", [60, 100, 100]),
            ("b", [80, 80, 100]), ("c", [75, 85, 100]), ("e", [90, 90, 100]));
        Assert.Equal(["a", "b", "c", "d", "e"], picks.Select(p => p.Id));
        Assert.Equal("x", Rank(2, ("y", [55, 95]), ("x", [45, 95]))[0].Id);
    }
}
