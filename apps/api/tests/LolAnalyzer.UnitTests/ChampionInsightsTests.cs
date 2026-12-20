using LolAnalyzer.Application.Champions;
using Xunit;

namespace LolAnalyzer.UnitTests;

public sealed class ChampionInsightsTests
{
    [Fact]
    public void SummaryExactlyReusesTierListIncludingZerosAndSmallSamples()
    {
        foreach (var (wins, games) in new[] { (0, 0), (0, 1), (1, 1), (5, 5), (550, 1000) })
        {
            var data = Data() with { Games = games, Wins = wins };
            var report = ChampionInsightsStatistics.Calculate(data, DateTimeOffset.UnixEpoch);
            Assert.Equal(TierListStatistics.CalculateChampion(new(data.ChampionId, data.ChampionName, data.Role, games, wins)), report.Summary);
            Assert.True(double.IsFinite(report.Summary.WinRate));
            Assert.InRange(report.Summary.WilsonLower95, 0, 100);
        }
    }
    [Fact]
    public void RunesAndItemsUseConservativeOrderingWithDeterministicTiesAndLimits()
    {
        var config = new RuneConfiguration(8000, 8100, 8005, [8005, 9111], [5008, 5001]);
        var data = Data() with
        {
            Runes = [new(config, 1, 1), new(config with { Keystone = 8008 }, 100, 60)],
            Items = Enumerable.Range(1, 10).Reverse().Select(id => new ItemAggregate(id, "completed", 10, 6)).ToArray()
        };
        var report = ChampionInsightsStatistics.Calculate(data, DateTimeOffset.UnixEpoch);
        Assert.Equal(8008, report.Runes.Entries[0].Configuration.Keystone);
        Assert.Equal([1, 2, 3, 4, 5], report.Items.Entries.Select(x => x.ItemId));
        Assert.Equal(10, report.Items.Coverage.Groups);
        Assert.NotEqual(ChampionInsightsStatistics.RuneKey(config), ChampionInsightsStatistics.RuneKey(config with { StatShards = [5001, 5008] }));
    }
    [Fact]
    public void DifficultMatchupsRankByUpperBoundAndNeverCreateMissingOpponents()
    {
        var data = Data() with { Matchups = [new(2, "Isolated loss", "JUNGLE", 1, 0), new(3, "More evidence", "JUNGLE", 10, 2), new(4, "Neutral", "JUNGLE", 10, 5), new(5, "Favorable", "JUNGLE", 10, 8)] };
        var report = ChampionInsightsStatistics.Calculate(data, DateTimeOffset.UnixEpoch);
        Assert.Equal([3, 2], report.Matchups.Entries.Select(x => x.ChampionId));
        Assert.Equal(80, report.Matchups.Entries[0].LossRate);
        Assert.Empty(ChampionInsightsStatistics.Calculate(Data(), DateTimeOffset.UnixEpoch).Matchups.Entries);
        Assert.Equal("empty", ChampionInsightsStatistics.Calculate(Data(), DateTimeOffset.UnixEpoch).Runes.Status);
    }
    [Fact]
    public void CoverageDoesNotPretendSubgroupSamplesEqualChampionSample()
    {
        var data = Data() with { Games = 10, Wins = 5, RuneObservations = 2, ItemObservations = 3, MatchupObservations = 1 };
        var report = ChampionInsightsStatistics.Calculate(data, DateTimeOffset.UnixEpoch);
        Assert.Equal(10, report.Runes.Coverage.TotalObservations); Assert.Equal(2, report.Runes.Coverage.Observations);
        Assert.False(report.Runes.Coverage.Complete); Assert.Equal(3, report.Items.Coverage.Observations);
    }
    [Fact]
    public void GeneralMetricsAndSpellRatesUseTheirExplicitObservationDenominators()
    {
        var data = Data() with
        {
            Games = 6,
            DistinctMatches = 5,
            EligibleMatches = 20,
            ChampionValidRoleAppearances = 12,
            AverageKda = 4.25,
            MedianDurationSeconds = 1458,
            ValidSpellObservations = 8,
            SummonerSpells = [new(4, 7, 2, 1), new(4, 6, 2, 2), new(3, 4, 2, 1), new(1, 2, 2, 1)]
        };
        var report = ChampionInsightsStatistics.Calculate(data, DateTimeOffset.UnixEpoch);
        Assert.Equal(25, report.PickRate);
        Assert.Equal(50, report.RoleRate);
        Assert.Equal(4.25, report.AverageKda);
        Assert.Equal(1458, report.MedianDurationSeconds);
        Assert.Equal([1, 3, 4], report.SummonerSpells.Select(x => x.FirstSpellId));
        Assert.Equal(25, report.SummonerSpells[2].PickRate);
        Assert.Equal(100, report.SummonerSpells[2].WinRate);
    }
    [Fact]
    public async Task CancelledInsightsReadNeverOpensAConnection()
    {
        await using var pool = Npgsql.NpgsqlDataSource.Create("Host=127.0.0.1;Port=1;Username=fixture;Database=fixture");
        var source = new LolAnalyzer.Infrastructure.Champions.PostgreSqlChampionInsightsDataSource(pool);
        using var cancellation = new CancellationTokenSource(); await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => source.ReadAsync(new(1, "TOP"), cancellation.Token));
    }
    public static ChampionInsightsData Data() => new(1, "Annie", "JUNGLE", 0, 0, 0, "16.24", 400, "la1", 0, 0, 0, [], [], []);
}
