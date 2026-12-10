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
    public void TiersUseUnroundedRate(double rate, string tier) => Assert.Equal(tier, TierListStatistics.Tier(rate));

    [Fact]
    public void HiddenZerosRemainInSummaryAndDoNotAlterRates()
    {
        var data = Data([new(1, "One", "TOP", 7, 5), new(2, "Two", "TOP", 1, 0), new(3, "Three", "TOP", 30, 15)]);
        var result = TierListStatistics.Calculate(data, new(), DateTimeOffset.UnixEpoch);
        Assert.Equal(3, result.Summary.TotalChampionRoleEntries); Assert.Equal(2, result.Summary.VisibleEntries);
        Assert.Equal(1, result.Summary.HiddenZeroWinEntries); Assert.Equal(1, result.Summary.EligibleEntries);
        Assert.Equal(2, result.Summary.ProvisionalEntries); Assert.Equal(7, result.Summary.DistinctMatches);
        Assert.Equal(500d / 7, result.Champions[0].WinRate, 10);
        Assert.Equal(3, TierListStatistics.Calculate(data, new(IncludeZeroWins: true), DateTimeOffset.UnixEpoch).Champions.Count);
    }
    [Fact]
    public void StableOrderingAndConfigurableSampleThreshold()
    {
        var result = TierListStatistics.Calculate(Data([new(3, "C", "ALL", 10, 6), new(2, "B", "ALL", 100, 60), new(1, "A", "ALL", 100, 60)]), new(MinimumGames: 101), DateTimeOffset.UnixEpoch);
        Assert.Equal([1, 2, 3], result.Champions.Select(x => x.ChampionId));
        Assert.All(result.Champions, x => Assert.Equal("PROVISIONAL", x.SampleStatus));
        Assert.Empty(TierListStatistics.Calculate(Data([]), new(), DateTimeOffset.UnixEpoch).Champions);
    }
    [Theory]
    [InlineData("support", "UTILITY")]
    [InlineData(" MID ", "MIDDLE")]
    [InlineData("adc", "BOTTOM")]
    [InlineData(null, "ALL")]
    public void RolesNormalize(string? input, string expected) => Assert.Equal(expected, TierListStatistics.NormalizeRole(input));
    [Fact]
    public void WinRateSortDoesNotChangeTierOrWilson()
    {
        var data = Data([new(1, "Tiny", "ALL", 1, 1), new(2, "Large", "ALL", 100, 60)]);
        var conservative = TierListStatistics.Calculate(data, new(), DateTimeOffset.UnixEpoch);
        var observed = TierListStatistics.Calculate(data, new(SortBy: "winRate"), DateTimeOffset.UnixEpoch);
        Assert.Equal(2, conservative.Champions[0].ChampionId);
        Assert.Equal(1, observed.Champions[0].ChampionId);
        Assert.All(observed.Champions, x => Assert.Equal("S+", x.Tier));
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
