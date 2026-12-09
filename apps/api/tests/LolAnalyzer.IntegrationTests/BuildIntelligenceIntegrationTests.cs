using System.Globalization;
using Amazon.DynamoDBv2.Model;
using LolAnalyzer.Application.Builds;
using LolAnalyzer.Application.Riot;
using LolAnalyzer.Infrastructure.Builds;
using Xunit;

namespace LolAnalyzer.IntegrationTests;

public sealed class BuildIntelligenceIntegrationTests
{
    private readonly ITestOutputHelper output;
    private static readonly string[] LanePositions = ["TOP", "JUNGLE", "MIDDLE", "BOTTOM", "UTILITY"];

    public BuildIntelligenceIntegrationTests(ITestOutputHelper output) => this.output = output;
    [Fact]
    public async Task DisabledPersistenceIsSafeWithoutAwsEndpoint()
    {
        var repository = new DynamoDbBuildRepository(null!, new DynamoDbBuildRepositoryOptions { Enabled = false });
        var snapshot = MatchBuildNormalizer.Normalize(
            new RiotMatchData("LA1_INTEGRATION", 420, null, null, DateTimeOffset.UtcNow, 1800, "16.1.1", "{}",
                [new RiotMatchParticipantData("synthetic-puuid", "synthetic", "LAN", 100, 1, 1, "Annie", "MIDDLE", null, 1, 0, 2, true, 100, 200, 3, 50)]),
            "la1");

        var result = await repository.SaveAsync(snapshot, CancellationToken.None);

        Assert.Equal(new BuildPersistenceResult(0, 0), result);
        Assert.Equal("build-v1", snapshot.SchemaVersion);
    }

    [Fact]
    public async Task EmulatorSupportsConcurrentIdempotentWritesAndGsiPagination()
    {
        var emulator = new InMemoryDynamoDbEmulator { PageSizeOverride = 1 };
        var repository = CreateRepository(emulator);
        var snapshot = CreateCompleteSnapshot("MATCH_CONCURRENT", CreateParticipant(1), CreateParticipant(2));

        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => repository.SaveAsync(snapshot, CancellationToken.None)));
        var page = await repository.QueryByDimensionAsync("16.1", 1, "MIDDLE", 420, 1, null, CancellationToken.None);

        Assert.Equal(4, results.Length);
        Assert.Equal(0, results.Sum(result => result.Failed));
        Assert.Equal(9, results.Sum(result => result.AlreadyPresent));
        Assert.Equal(3, results.Sum(result => result.Written));
        Assert.Single(page.Items);
        Assert.NotNull(page.NextCursor);
        var secondPage = await repository.QueryByDimensionAsync("16.1", 1, "MIDDLE", 420, 1, page.NextCursor, CancellationToken.None);
        Assert.Single(secondPage.Items);
    }

    [Fact]
    public async Task TenPlayerMatchIsOneLogicalMatchRegardlessOfWhichParticipantQueriesIt()
    {
        var emulator = new InMemoryDynamoDbEmulator();
        var repository = CreateRepository(emulator);
        var participants = Enumerable.Range(1, 10).Select(id => CreateParticipant(id) with
        {
            TeamId = id <= 5 ? 100 : 200,
            ParticipantId = id,
            TeamPosition = LanePositions[(id - 1) % 5]
        }).ToArray();
        var snapshot = MatchBuildNormalizer.Normalize(new RiotMatchData("MATCH_TEN", 420, null, null,
            DateTimeOffset.UtcNow, 1800, "16.1.1", "{}", participants)
        { GameMode = "CLASSIC", MapId = 11 }, "la1",
            "{\"info\":{\"frames\":[{\"events\":[{\"timestamp\":1000,\"participantId\":1,\"type\":\"ITEM_PURCHASED\",\"itemId\":1001},{\"timestamp\":1000,\"participantId\":1,\"type\":\"ITEM_SOLD\",\"itemId\":1001}]}]}}");

        Assert.True(snapshot.IsCompatibleFiveVsFive);
        foreach (var _ in participants)
            await repository.SaveAsync(snapshot, CancellationToken.None);
        var completion = await repository.GetCompletionStatusAsync("la1", "MATCH_TEN", CancellationToken.None);
        var restored = await repository.GetSnapshotAsync("la1", "MATCH_TEN", CancellationToken.None);

        Assert.Equal(13, emulator.CountItems);
        Assert.Equal(10, emulator.CountEntities("participant"));
        Assert.Equal(1, emulator.CountEntities("match"));
        Assert.Equal(2, emulator.CountEntities("timeline"));
        Assert.Equal(new BuildCompletionStatus(true, true), completion);
        Assert.Equal(10, restored!.Participants.Count);
        Assert.True(restored.IsCompatibleFiveVsFive);
        Assert.Equal(["ITEM_PURCHASED", "ITEM_SOLD"], restored.Timeline.Select(item => item.EventType));
        Assert.Equal([0L, 1L], restored.Timeline.Select(item => item.SourceOrder));
        var sample = emulator.FindParticipant("MATCH_TEN", "synthetic-puuid-3");
        Assert.Equal(4, sample["teammates"].L.Count);
        Assert.Equal(5, sample["opponents"].L.Count);
        Assert.Equal("synthetic-puuid-8", sample["laneOpponent"].S);
        Assert.Equal(4, int.Parse(sample["summonerSpell1Id"].N, CultureInfo.InvariantCulture));
        Assert.Equal(7, sample["items"].L.Count);
        Assert.NotNull(sample["runes"].M);
        var firstParticipant = emulator.FindParticipant("MATCH_TEN", "synthetic-puuid-1");
        Assert.Equal(2, firstParticipant["purchaseSequence"].L.Count);
        Assert.Contains(restored!.Participants, participant => participant.ParticipantId == 10);
        output.WriteLine($"10-participant snapshot: {emulator.TotalWriteUnits} estimated table WRU, {emulator.TotalStorageBytes} estimated stored bytes (including 100-byte/item overhead; GSI writes excluded).");
        Assert.InRange(emulator.TotalWriteUnits, 1, 100);
        Assert.InRange(emulator.TotalStorageBytes, 1, 100_000);
    }

    [Fact]
    public async Task EmulatorAllowsCompleteSnapshotToReplaceIncompleteSnapshot()
    {
        var emulator = new InMemoryDynamoDbEmulator();
        var repository = CreateRepository(emulator);
        var incomplete = CreateSnapshot("16.1.1", "MATCH_UPGRADE", CreateParticipant(1));
        var complete = MatchBuildNormalizer.Normalize(
            new RiotMatchData("MATCH_UPGRADE", 420, null, null, DateTimeOffset.UtcNow, 1800, "16.1.1", "{}", [CreateParticipant(1)]),
            "la1", "{\"info\":{\"frames\":[{\"events\":[]}]}}");

        var first = await repository.SaveAsync(incomplete, CancellationToken.None);
        var partialStatus = await repository.GetCompletionStatusAsync("la1", "MATCH_UPGRADE", CancellationToken.None);
        var second = await repository.SaveAsync(complete, CancellationToken.None);

        Assert.True(first.Written > 0);
        Assert.True(second.Written > 0);
        Assert.Equal(0, second.Failed);
        Assert.Equal(new BuildCompletionStatus(true, false), partialStatus);
        Assert.Equal(new BuildCompletionStatus(true, true), await repository.GetCompletionStatusAsync("la1", "MATCH_UPGRADE", CancellationToken.None));
    }

    [Fact]
    public async Task PartialParticipantWritesKeepDetailIncompleteAndCanBeRecovered()
    {
        var emulator = new InMemoryDynamoDbEmulator { PermanentFailureAfter = 3 };
        var repository = CreateRepository(emulator);
        var participants = Enumerable.Range(1, 10).Select(id => CreateParticipant(id) with
        {
            TeamId = id <= 5 ? 100 : 200,
            ParticipantId = id,
            TeamPosition = LanePositions[(id - 1) % 5]
        }).ToArray();
        var snapshot = MatchBuildNormalizer.Normalize(new RiotMatchData("MATCH_RECOVER", 420, null, null,
            DateTimeOffset.UtcNow, 1800, "16.1.1", "{}", participants)
        { GameMode = "CLASSIC", MapId = 11 }, "la1",
            "{\"info\":{\"frames\":[{\"events\":[]}]}}");

        var first = await repository.SaveAsync(snapshot, CancellationToken.None);
        var partialStatus = await repository.GetCompletionStatusAsync("la1", "MATCH_RECOVER", CancellationToken.None);
        emulator.PermanentFailureAfter = int.MaxValue;
        var retry = await repository.SaveAsync(snapshot, CancellationToken.None);
        var restored = await repository.GetSnapshotAsync("la1", "MATCH_RECOVER", CancellationToken.None);

        Assert.True(first.IsPartial);
        Assert.Equal(new BuildCompletionStatus(false, true), partialStatus);
        Assert.Equal(0, retry.Failed);
        Assert.Equal(10, restored!.Participants.Count);
        Assert.Equal(new BuildCompletionStatus(true, true), await repository.GetCompletionStatusAsync("la1", "MATCH_RECOVER", CancellationToken.None));
    }

    [Fact]
    public async Task RepositoryRetriesThrottlingWithJitterAndReportsPartialFailuresWithoutSensitiveKeys()
    {
        var emulator = new InMemoryDynamoDbEmulator { TransientFailuresRemaining = 2, PermanentFailureAfter = 2 };
        var delays = new List<TimeSpan>();
        var telemetry = new List<DynamoDbTelemetry>();
        var repository = CreateRepository(emulator, new DynamoDbBuildRepositoryOptions
        {
            MaxAttempts = 4,
            DelayAsync = (delay, _) => { delays.Add(delay); return Task.CompletedTask; },
            RandomSample = () => 0.5,
            Observer = telemetry.Add
        });

        var participants = Enumerable.Range(1, 10).Select(id => CreateParticipant(id) with
        {
            TeamId = id <= 5 ? 100 : 200,
            ParticipantId = id,
            TeamPosition = LanePositions[(id - 1) % 5]
        }).ToArray();
        var result = await repository.SaveAsync(CreateSnapshot("16.1.1", "MATCH_PARTIAL", participants), CancellationToken.None);

        Assert.True(delays.Count >= 2);
        Assert.True(result.IsPartial);
        Assert.DoesNotContain(telemetry, entry => entry.Operation.Contains("puuid", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(result.FailedRecords ?? [], entry => entry.Contains("puuid", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task RepositoryRejectsOversizedItemsBeforeWriting()
    {
        var repository = CreateRepository(new InMemoryDynamoDbEmulator(), new DynamoDbBuildRepositoryOptions { MaxItemBytes = 64 });

        await Assert.ThrowsAsync<DynamoDbItemTooLargeException>(() => repository.SaveAsync(CreateSnapshot("16.1.1", "MATCH_LARGE", CreateParticipant(1)), CancellationToken.None));
    }

    private static DynamoDbBuildRepository CreateRepository(InMemoryDynamoDbEmulator emulator, DynamoDbBuildRepositoryOptions? overrides = null)
    {
        var options = overrides ?? new DynamoDbBuildRepositoryOptions();
        options.Enabled = true;
        options.DelayAsync ??= static (_, _) => Task.CompletedTask;
        return new DynamoDbBuildRepository(emulator, options);
    }

    private static MatchBuildSnapshot CreateSnapshot(string version, string matchId, params RiotMatchParticipantData[] participants) =>
        MatchBuildNormalizer.Normalize(new RiotMatchData(matchId, 420, null, null, DateTimeOffset.UtcNow, 1800, version, "{}", participants), "la1");

    private static MatchBuildSnapshot CreateCompleteSnapshot(string matchId, params RiotMatchParticipantData[] participants) =>
        MatchBuildNormalizer.Normalize(new RiotMatchData(matchId, 420, null, null, DateTimeOffset.UtcNow, 1800, "16.1.1", "{}", participants), "la1", "{\"info\":{\"frames\":[{\"events\":[]}]}}");

    private static RiotMatchParticipantData CreateParticipant(int id) => new(
        $"synthetic-puuid-{id}", $"synthetic{id}", "LAN", 100, id, 1, "Annie", "MIDDLE", null,
        1, 0, 2, id == 1, 100, 200, 3, 50, 4, 14,
        new RiotPerksData("8100", "8200", [new RiotPerkSelection("primary", 8005, 0, 0, 0)], 5008, 5008, 5001),
        [1001, 0, null, 0, 0, 0, 3363], null);

    private sealed class InMemoryDynamoDbEmulator : IDynamoDbStore
    {
        private readonly object gate = new();
        private readonly Dictionary<string, Dictionary<string, AttributeValue>> items = new(StringComparer.Ordinal);
        public int TransientFailuresRemaining { get; set; }
        public int PermanentFailureAfter { get; set; } = int.MaxValue;
        public int PageSizeOverride { get; set; } = int.MaxValue;
        private int writeCount;
        public int CountItems { get { lock (gate) return items.Count; } }
        public int TotalWriteUnits { get { lock (gate) return items.Values.Sum(item => DynamoDbSizeEstimate.WriteUnits(item)); } }
        public int TotalStorageBytes { get { lock (gate) return items.Values.Sum(item => DynamoDbSizeEstimate.StorageBytes(item)); } }
        public int CountEntities(string entity) { lock (gate) return items.Values.Count(item => item.TryGetValue("entity", out var value) && value.S == entity); }
        public Dictionary<string, AttributeValue> FindParticipant(string matchId, string puuid)
        {
            lock (gate) return items.Values.Single(item => item.TryGetValue("matchId", out var id) && id.S == matchId
                && item.TryGetValue("puuid", out var player) && player.S == puuid);
        }

        public Task<PutItemResponse> PutItemAsync(PutItemRequest request, CancellationToken cancellationToken)
        {
            lock (gate)
            {
                if (TransientFailuresRemaining-- > 0) throw new ProvisionedThroughputExceededException("synthetic throttling");
                if (++writeCount > PermanentFailureAfter && request.Item["entity"].S == "participant")
                    throw new InvalidOperationException("synthetic partial participant failure");
                var key = Key(request.Item);
                if (items.TryGetValue(key, out var existing))
                {
                    var entity = request.Item["entity"].S;
                    var immutableComplete = entity == "timeline"
                        ? existing.TryGetValue("recordComplete", out var timelineComplete) && timelineComplete.BOOL == true
                        : existing.TryGetValue("detailComplete", out var detailComplete) && detailComplete.BOOL == true
                            && existing.TryGetValue("timelineComplete", out var detailTimelineComplete) && detailTimelineComplete.BOOL == true;
                    if (immutableComplete) throw new ConditionalCheckFailedException("synthetic conditional failure");
                }
                items[key] = request.Item;
                return Task.FromResult(new PutItemResponse());
            }
        }

        public Task<QueryResponse> QueryAsync(QueryRequest request, CancellationToken cancellationToken)
        {
            lock (gate)
            {
                if (request.ExpressionAttributeValues.TryGetValue(":pk", out var partitionKey))
                {
                    var partitionItems = items.Values.Where(item => item["pk"].S == partitionKey.S)
                        .OrderBy(item => item["sk"].S, StringComparer.Ordinal).ToArray();
                    if (request.ExpressionAttributeValues.TryGetValue(":sk", out var sortKey))
                        partitionItems = partitionItems.Where(item => item["sk"].S == sortKey.S).ToArray();
                    return Task.FromResult(new QueryResponse { Items = partitionItems.ToList() });
                }
                var dimension = request.ExpressionAttributeValues[":dimension"].S;
                var matches = items.Values.Where(item => item.TryGetValue("gsi1pk", out var key) && key.S == dimension)
                    .OrderBy(item => item["gsi1sk"].S, StringComparer.Ordinal).ToArray();
                var start = request.ExclusiveStartKey is null ? -1 : matches.ToList().FindIndex(item => Key(item) == Key(request.ExclusiveStartKey));
                var page = matches.Skip(start + 1).Take(Math.Min(request.Limit ?? int.MaxValue, PageSizeOverride)).ToArray();
                var response = new QueryResponse { Items = page.ToList() };
                if (start + 1 + page.Length < matches.Length)
                {
                    var last = page[^1];
                    response.LastEvaluatedKey = new Dictionary<string, AttributeValue>
                    {
                        ["pk"] = last["pk"],
                        ["sk"] = last["sk"],
                        ["gsi1pk"] = last["gsi1pk"],
                        ["gsi1sk"] = last["gsi1sk"]
                    };
                }
                return Task.FromResult(response);
            }
        }

        private static string Key(Dictionary<string, AttributeValue> item) => $"{item["pk"].S}|{item["sk"].S}";
    }
}
