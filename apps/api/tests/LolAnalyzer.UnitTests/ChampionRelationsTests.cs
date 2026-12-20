using LolAnalyzer.Application.Champions;
using Xunit;

namespace LolAnalyzer.UnitTests;

public sealed class ChampionRelationsTests
{
    private static readonly ChampionInsightsQuery Query = new(804, "BOTTOM", "16.24", 420, "la1");
    private static readonly int[] ExpectedTopSynergyIds = [18, 22];
    private static readonly RelationAggregate[] SynergyOrderingSample =
    [
        new(20, "small", "TOP", 2, 2, 500, 350),
        new(18, "best", "TOP", 200, 180, 500, 340),
        new(22, "next", "TOP", 100, 90, 400, 280),
        new(40, "utility", "UTILITY", 100, 80, 500, 251)
    ];
    private static RelationAggregate Rival(int id, int games, int wins) => new(id, "Rival", "BOTTOM", games, wins, 0, 0);

    [Fact]
    public void DistinguishesAdvantageEquivalenceDisadvantageAndMissingEvidence()
    {
        var data = new ChampionRelationsData("16.24", 420, 12000, 6000, 8210,
            [Rival(1, 100, 100), Rival(2, 8000, 4000), Rival(3, 100, 0), Rival(4, 1, 1), Rival(5, 9, 0)], []);
        var report = ChampionRelationsStatistics.Calculate(Query, data, new(), DateTimeOffset.UnixEpoch);
        var win = Assert.Single(report.FavorableMatchups);
        Assert.Equal("available", report.Availability);
        var even = Assert.Single(report.EvenMatchups);
        var loss = Assert.Single(report.UnfavorableMatchups);
        Assert.Equal(1, win.ChampionId);
        Assert.Equal(2, even.ChampionId);
        Assert.Equal(3, loss.ChampionId);
        Assert.Equal(100d * (1 - (5900.5 / 11901)), win.Evidence.DifferencePoints, 8);
        Assert.Equal(0, win.Evidence.AdditionalGamesToMinimum);
        Assert.InRange(win.Evidence.RegularizedDifferencePoints, 0, 50);
        Assert.InRange(win.Evidence.WilsonLower95, 95, 100);
        Assert.InRange(loss.Evidence.WilsonUpper95, 0, 5);
        Assert.Equal("favorable", win.Evidence.Support);
        Assert.Equal("even", even.Evidence.Support);
        Assert.Equal("unfavorable", loss.Evidence.Support);
        Assert.Empty(Assert.Single(report.TeamSynergies, group => group.Role == "UTILITY").Entries);
        Assert.Equal(2, report.Coverage.InsufficientRivalPairs);
        Assert.Equal(100d * 8210 / 12000, report.Coverage.DirectCoveragePercent, 8);
    }

    [Fact]
    public void ReferenceExcludesPairAndExpectedUsesBothChampions()
    {
        var data = new ChampionRelationsData("16.24", 420, 1000, 504, 100,
            [Rival(1, 100, 90)],
            [new(2, "Ally", "UTILITY", 100, 100, 1000, 640),
             new(3, "Ally", "UTILITY", 1, 1, 500, 250)]);
        var report = ChampionRelationsStatistics.Calculate(Query, data, new(), DateTimeOffset.UnixEpoch);
        var group = Assert.Single(report.TeamSynergies, group => group.Role == "UTILITY");
        var ally = Assert.Single(group.Entries);
        Assert.Equal(100d * (540.5 / 901), ally.Evidence.AllyBaseWinRate.GetValueOrDefault(), 8);
        Assert.Equal(100d * (404.5 / 901 + 540.5 / 901) / 2,
            ally.Evidence.ExpectedWinRate.GetValueOrDefault(), 8);
        Assert.Equal(50.4, Assert.Single(report.FavorableMatchups).Evidence.BaseWinRate, 8);
        Assert.Equal(4, report.TeamSynergies.Count);
        Assert.Equal(101, group.Observations);
        Assert.Equal(0, ally.Evidence.AdditionalGamesToMinimum);
        Assert.Equal("favorable", ally.Evidence.Support);
    }

    [Fact]
    public void SparseOrOverlappingReferenceCannotCreateRecommendations()
    {
        var report = ChampionRelationsStatistics.Calculate(Query,
            new("16.24", 420, 12, 0, 12, [Rival(1, 12, 0)], []), new(), DateTimeOffset.UnixEpoch);
        Assert.Empty(report.EvenMatchups);
        Assert.Empty(report.UnfavorableMatchups);
        Assert.Empty(report.FavorableMatchups);
        Assert.All(report.TeamSynergies, group => Assert.Empty(group.Entries));
        Assert.Equal("insufficient", report.Availability);
    }

    [Fact]
    public void ZeroAndAllWinsInSmallSamplesRemainInsufficient()
    {
        var data = new ChampionRelationsData("16.24", 420, 30, 15, 18,
            [Rival(10, 8, 0), Rival(11, 8, 8), Rival(12, 2, 1)], []);
        var report = ChampionRelationsStatistics.Calculate(Query, data,
            new() { MinimumGames = 10, MinimumReferenceGames = 10 }, DateTimeOffset.UnixEpoch);

        Assert.Empty(report.UnfavorableMatchups);
        Assert.Empty(report.FavorableMatchups);
        Assert.Empty(report.EvenMatchups);
        Assert.Equal(3, report.Coverage.InsufficientRivalPairs);
        Assert.All(report.TeamSynergies, group => Assert.Empty(group.Entries));
    }

    [Fact]
    public void DynamicSynergyRolesExcludeSelectedPositionAndSortByAssociationThenSupportThenId()
    {
        var data = new ChampionRelationsData("16.24", 420, 1000, 500, 0, [], SynergyOrderingSample);
        var report = ChampionRelationsStatistics.Calculate(Query, data, new(), DateTimeOffset.UnixEpoch);
        var top = Assert.Single(report.TeamSynergies, group => group.Role == "TOP");
        Assert.Equal(ExpectedTopSynergyIds, top.Entries.Select(entry => entry.ChampionId));
        Assert.DoesNotContain(report.TeamSynergies, group => group.Role == "BOTTOM");
        Assert.All(top.Entries, entry => Assert.Equal("favorable", entry.Evidence.Support));
    }
}
