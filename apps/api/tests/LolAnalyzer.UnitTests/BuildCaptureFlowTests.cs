using LolAnalyzer.Application.Builds;
using LolAnalyzer.Application.Observability;
using LolAnalyzer.Application.Riot;
using LolAnalyzer.Application.Stateless;
using LolAnalyzer.Testing;
using Xunit;

namespace LolAnalyzer.UnitTests;

public sealed class BuildCaptureFlowTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(450)]
    [InlineData(null)]
    public async Task CustomOrUnapprovedQueueNeverEntersBuildStorage(int? queueId)
    {
        var fixture = new StatelessFixture();
        var repository = new RecordingBuildRepository();
        var service = new OnDemandAnalysisService(new QueueFixture(fixture, queueId), StatelessFixture.Calculator(),
            new OnDemandAnalysisOptions(), new OperationalMetrics(), repository);
        await service.RecentAsync("owner", "la1", 0, 1, CancellationToken.None);
        Assert.Empty(repository.Snapshots);
        Assert.Equal(0, fixture.TimelineCalls);
    }

    [Theory]
    [InlineData(400)]
    [InlineData(420)]
    [InlineData(430)]
    [InlineData(440)]
    [InlineData(480)]
    [InlineData(490)]
    public async Task ReviewedSummonersRiftQueueCapturesAllTenParticipants(int queueId)
    {
        var fixture = new StatelessFixture();
        var repository = new RecordingBuildRepository();
        var service = new OnDemandAnalysisService(new QueueFixture(fixture, queueId), StatelessFixture.Calculator(),
            new OnDemandAnalysisOptions(), new OperationalMetrics(), repository);
        await service.RecentAsync("owner", "la1", 0, 1, CancellationToken.None);
        Assert.Equal(10, Assert.Single(repository.Snapshots).Value.Participants.Count);
        Assert.Equal(1, fixture.TimelineCalls);
    }

    [Fact]
    public async Task QueryingSameMatchFromEachParticipantReusesOneCompleteSnapshot()
    {
        var riot = new StatelessFixture();
        var repository = new RecordingBuildRepository();
        var service = new OnDemandAnalysisService(riot, StatelessFixture.Calculator(), new OnDemandAnalysisOptions(),
            new OperationalMetrics(), repository);
        var participants = StatelessFixture.Match("LA1_TARGET").Participants;

        foreach (var participant in participants)
            await service.RecentAsync(participant.Puuid, "la1", 0, 1, CancellationToken.None);

        var snapshot = Assert.Single(repository.Snapshots);
        Assert.Equal(10, snapshot.Value.Participants.Count);
        Assert.Equal(10, snapshot.Value.Participants.Select(player => player.Puuid).Distinct().Count());
        Assert.Equal(1, riot.Details["LA1_TARGET"]);
        Assert.Equal(1, riot.TimelineCalls);
        Assert.Equal(1, repository.SaveCalls);
    }

    private sealed class RecordingBuildRepository : IBuildSnapshotRepository
    {
        private readonly Dictionary<string, MatchBuildSnapshot> snapshots = new(StringComparer.Ordinal);
        public IReadOnlyDictionary<string, MatchBuildSnapshot> Snapshots => snapshots;
        public int SaveCalls { get; private set; }

        public Task<BuildCompletionStatus?> GetCompletionStatusAsync(string platformRegion, string matchId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult<BuildCompletionStatus?>(snapshots.TryGetValue(matchId, out var snapshot)
                ? new BuildCompletionStatus(snapshot.IsDetailComplete, snapshot.IsTimelineComplete) : null);
        }

        public Task<MatchBuildSnapshot?> GetSnapshotAsync(string platformRegion, string matchId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(snapshots.GetValueOrDefault(matchId));
        }

        public Task<BuildPersistenceResult> SaveAsync(MatchBuildSnapshot snapshot, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SaveCalls++;
            snapshots.TryAdd(snapshot.MatchId, snapshot);
            return Task.FromResult(new BuildPersistenceResult(SaveCalls == 1 ? 11 : 0, SaveCalls == 1 ? 0 : 11));
        }
    }

    private sealed class QueueFixture(StatelessFixture inner, int? queueId) : IRiotApiClient
    {
        public Task<RiotAccount?> GetAccountByRiotIdAsync(string gameName, string tagLine, CancellationToken token) =>
            inner.GetAccountByRiotIdAsync(gameName, tagLine, token);
        public Task<IReadOnlyList<string>> GetMatchIdsAsync(string puuid, int start, int count, CancellationToken token) =>
            inner.GetMatchIdsAsync(puuid, start, count, token);
        public async Task<RiotMatchData?> GetMatchAsync(string id, CancellationToken token) =>
            (await inner.GetMatchAsync(id, token)) is { } match ? match with { QueueId = queueId } : null;
        public Task<string?> GetMatchTimelineAsync(string id, CancellationToken token) => inner.GetMatchTimelineAsync(id, token);
    }
}
