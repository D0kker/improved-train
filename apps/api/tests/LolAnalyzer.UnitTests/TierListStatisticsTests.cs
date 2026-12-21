using LolAnalyzer.Application.Builds;
using LolAnalyzer.Application.Champions;
using Xunit;

namespace LolAnalyzer.UnitTests;

public sealed class TierListStatisticsTests
{
    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(0, 1, 0)]
    [InlineData(1, 1, 20.6549)]
    [InlineData(2, 2, 34.238)]
    [InlineData(1, 2, 9.4531)]
    [InlineData(5, 7, 35.8934)]
    [InlineData(500000, 1000000, 49.902)]
    public void WilsonMatchesReference(int wins, int games, double expected)
    {
        var (lower, upper) = BuildStatisticsEngine.Wilson(wins, games);
        Assert.InRange(lower * 100, expected - .002, expected + .002);
        Assert.InRange(lower, 0, 1); Assert.InRange(upper, lower, 1);
    }
    [Theory]
    [InlineData(54, "S+")]
    [InlineData(53.9999, "S")]
    [InlineData(52, "S")]
    [InlineData(51.9999, "A")]
    [InlineData(50, "A")]
    [InlineData(49.9999, "B")]
    [InlineData(48, "B")]
    [InlineData(47.9999, "C")]
    [InlineData(46, "C")]
    [InlineData(45.9999, "D")]
    public void TiersUseUnroundedWilson(double lower, string tier) => Assert.Equal(tier, TierListStatistics.Tier(lower));

    [Fact]
    public void HiddenZerosRemainInSummaryAndDoNotAlterRates()
    {
        var data = Data([new(1, "One", "TOP", 7, 5), new(2, "Two", "TOP", 1, 0), new(3, "Three", "TOP", 30, 15)]);
        var result = TierListStatistics.Calculate(data, new(), DateTimeOffset.UnixEpoch);
        Assert.Equal(3, result.Summary.TotalChampionRoleEntries); Assert.Equal(2, result.Summary.VisibleEntries);
        Assert.Equal(1, result.Summary.HiddenZeroWinEntries);
        Assert.Equal(1, result.Summary.HiddenBelowWilsonCutEntries);
        Assert.Equal(7, result.Summary.DistinctMatches);
        Assert.Equal(500d / 7, result.Champions[0].WinRate, 10);
        Assert.Equal(2, TierListStatistics.Calculate(data, new(IncludeZeroWins: true), DateTimeOffset.UnixEpoch).Champions.Count);
    }

    [Theory]
    [InlineData(24.999999, false)]
    [InlineData(25.0, true)]
    [InlineData(25.000001, true)]
    public void WilsonCutUsesUnroundedInclusiveValue(double lower, bool expected) =>
        Assert.Equal(expected, TierListStatistics.IsVisible(new(1, "Test", "TOP", 20, 10, 10, 50, lower, 70, "D")));

    [Fact]
    public void WilsonCutSummaryAndRankingAgreeAndPreserveContextMatches()
    {
        var data = Data([new(1, "Below", "TOP", 1, 1), new(2, "At", "TOP", 40, 20), new(3, "Above", "TOP", 100, 60)]);
        var result = TierListStatistics.Calculate(data, new(IncludeZeroWins: true), DateTimeOffset.UnixEpoch);
        Assert.Equal(3, result.Summary.TotalChampionRoleEntries);
        Assert.Equal(2, result.Summary.VisibleEntries);
        Assert.Equal(1, result.Summary.HiddenBelowWilsonCutEntries);
        Assert.Equal(0, result.Summary.HiddenZeroWinEntries);
        Assert.Equal(7, result.Summary.DistinctMatches);
        Assert.Equal([3, 2], result.Champions.Select(x => x.ChampionId));
    }
    [Fact]
    public void StableOrderingAcrossChampionAndRole()
    {
        var result = TierListStatistics.Calculate(Data([new(3, "C", "ALL", 10, 6), new(2, "B", "ALL", 100, 60), new(1, "A", "ALL", 100, 60)]), new(), DateTimeOffset.UnixEpoch);
        Assert.Equal([1, 2, 3], result.Champions.Select(x => x.ChampionId));
        Assert.Empty(TierListStatistics.Calculate(Data([]), new(), DateTimeOffset.UnixEpoch).Champions);
    }
    [Theory]
    [InlineData("support", "UTILITY")]
    [InlineData(" MID ", "MIDDLE")]
    [InlineData("adc", "BOTTOM")]
    [InlineData(null, "ALL")]
    public void RolesNormalize(string? input, string expected) => Assert.Equal(expected, TierListStatistics.NormalizeRole(input));
    [Theory]
    [InlineData(1, 1, 20.6549, "D")]
    [InlineData(2, 2, 34.238, "D")]
    [InlineData(4, 4, 51.0109, "A")]
    [InlineData(5, 5, 56.5518, "S+")]
    [InlineData(55, 100, 45.2446, "D")]
    [InlineData(550, 1000, 51.9023, "A")]
    public void OfficialWilsonCasesHaveNoSampleMinimum(int wins, int games, double lower, string tier)
    {
        var champion = TierListStatistics.CalculateChampion(new(1, "One", "TOP", games, wins));
        Assert.Equal(tier, champion.Tier);
        Assert.InRange(champion.WilsonLower95, lower - .003, lower + .003);
        Assert.Equal(100d * wins / games, champion.WinRate, 10);
    }
    [Fact]
    public void WilsonOrdersBeforeObservedWinRateAndRoleBreaksTies()
    {
        var result = TierListStatistics.Calculate(Data([new(1, "Tiny", "TOP", 1, 1), new(2, "Large", "TOP", 100, 55), new(2, "Large", "JUNGLE", 100, 55)]), new(), DateTimeOffset.UnixEpoch);
        Assert.Equal([2, 2], result.Champions.Select(x => x.ChampionId));
        Assert.Equal(["JUNGLE", "TOP"], result.Champions.Select(x => x.Role));
        Assert.All(result.Champions, x => Assert.Equal("D", x.Tier));
        var zeros = TierListStatistics.Calculate(Data([new(1, "Zero", "UNKNOWN", 1, 0)]), new(IncludeZeroWins: true), DateTimeOffset.UnixEpoch);
        Assert.Empty(zeros.Champions);
    }
    [Fact]
    public async Task CancellationReachesPostgreSqlConnection()
    {
        await using var pool = Npgsql.NpgsqlDataSource.Create("Host=127.0.0.1;Port=1;Username=fixture;Database=fixture");
        var source = new LolAnalyzer.Infrastructure.Champions.PostgreSqlTierListDataSource(pool);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => source.ReadAsync(new(), cancellation.Token));
    }
    private static TierListData Data(ChampionAggregate[] entries) => new(entries, 7, "16.24", 420, "la1", ["16.24"], [420], ["la1"]);
}
