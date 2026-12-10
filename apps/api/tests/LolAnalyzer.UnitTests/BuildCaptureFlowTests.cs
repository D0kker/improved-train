using LolAnalyzer.Application.Builds;
using LolAnalyzer.Application.Observability;
using LolAnalyzer.Application.Riot;
using LolAnalyzer.Application.Stateless;
using LolAnalyzer.Testing;
using Xunit;

namespace LolAnalyzer.UnitTests;

public sealed class BuildCaptureFlowTests
{
    [Fact]
    public async Task RecentListNeverDispatchesHistoricalCapture()
    {
        var dispatcher = new RecordingDispatcher();
        var service = new OnDemandAnalysisService(new StatelessFixture(), StatelessFixture.Calculator(),
            new OnDemandAnalysisOptions(), new OperationalMetrics(), buildCapture: dispatcher);
        await service.RecentAsync("owner", "la1", 0, 1, CancellationToken.None);
        Assert.Empty(dispatcher.Matches);
    }

    [Fact]
    public async Task DirectDetailAndSelectedAnalysisDispatchOnlySelectedMatch()
    {
        var dispatcher = new RecordingDispatcher();
        var service = new OnDemandAnalysisService(new StatelessFixture(), StatelessFixture.Calculator(),
            new OnDemandAnalysisOptions(), new OperationalMetrics(), buildCapture: dispatcher);
        Assert.NotNull(await service.GetDetailAsync("LA1_TARGET", "la1", CancellationToken.None));
        Assert.NotNull(await service.AnalyzeAsync("LA1_TARGET", "owner", "la1", CancellationToken.None));
        Assert.Equal(2, dispatcher.Matches.Count);
        Assert.All(dispatcher.Matches, match => Assert.Equal("LA1_TARGET", match));
    }

    [Fact]
    public async Task HistoricalStorageAndDispatcherFailureDoNotBreakDetail()
    {
        var service = new OnDemandAnalysisService(new StatelessFixture(), StatelessFixture.Calculator(),
            new OnDemandAnalysisOptions(), new OperationalMetrics(), new UnavailableRepository(), new RecordingDispatcher(true));
        Assert.NotNull(await service.GetDetailAsync("LA1_TARGET", "la1", CancellationToken.None));
        Assert.NotNull(await service.AnalyzeAsync("LA1_TARGET", "owner", "la1", CancellationToken.None));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(450, false)]
    [InlineData(null, false)]
    [InlineData(400, true)]
    [InlineData(420, true)]
    [InlineData(430, true)]
    [InlineData(440, true)]
    [InlineData(480, true)]
    [InlineData(490, true)]
    public void OnlyReviewedQueuesAreEligible(int? queue, bool expected) =>
        Assert.Equal(expected, BuildCaptureEligibility.Allows(StatelessFixture.Match("LA1_TARGET") with { QueueId = queue }));

    private sealed class RecordingDispatcher(bool fail = false) : IBuildCaptureDispatcher
    {
        public List<string> Matches { get; } = [];
        public Task ObserveAsync(RiotMatchData match, string platformRegion, CancellationToken cancellationToken)
        {
            if (fail) throw new IOException("Synthetic unavailable disk.");
            Matches.Add(match.RiotMatchId);
            return Task.CompletedTask;
        }
    }
    private sealed class UnavailableRepository : IBuildSnapshotRepository
    {
        public Task<MatchBuildSnapshot?> GetSnapshotAsync(string platformRegion, string matchId, CancellationToken cancellationToken) =>
            throw new IOException("Synthetic unavailable persistence.");
        public Task<BuildPersistenceResult> SaveAsync(MatchBuildSnapshot snapshot, CancellationToken cancellationToken) =>
            throw new IOException("Synthetic unavailable persistence.");
    }
}
