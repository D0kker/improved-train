using Amazon.DynamoDBv2.Model;
using LolAnalyzer.Application.Builds;
using LolAnalyzer.Application.Riot;
using LolAnalyzer.Infrastructure.Builds;
using Xunit;

namespace LolAnalyzer.IntegrationTests;

public sealed class BuildIntelligenceIntegrationTests
{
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
    public async Task EmulatorAllowsCompleteSnapshotToReplaceIncompleteSnapshot()
    {
        var emulator = new InMemoryDynamoDbEmulator();
        var repository = CreateRepository(emulator);
        var incomplete = CreateSnapshot("16.1.1", "MATCH_UPGRADE", CreateParticipant(1));
        var complete = MatchBuildNormalizer.Normalize(
            new RiotMatchData("MATCH_UPGRADE", 420, null, null, DateTimeOffset.UtcNow, 1800, "16.1.1", "{}", [CreateParticipant(1)]),
            "la1", "{\"info\":{\"frames\":[{\"events\":[]}]}}");

        var first = await repository.SaveAsync(incomplete, CancellationToken.None);
        var second = await repository.SaveAsync(complete, CancellationToken.None);

        Assert.True(first.Written > 0);
        Assert.True(second.Written > 0);
        Assert.Equal(0, second.Failed);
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

        var result = await repository.SaveAsync(CreateSnapshot("16.1.1", "MATCH_PARTIAL", CreateParticipant(1), CreateParticipant(2)), CancellationToken.None);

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
        1, 0, 2, id == 1, 100, 200, 3, 50, 4, 14, null, [1001, 0, null, 0, 0, 0, 3363], null);

    private sealed class InMemoryDynamoDbEmulator : IDynamoDbStore
    {
        private readonly object gate = new();
        private readonly Dictionary<string, Dictionary<string, AttributeValue>> items = new(StringComparer.Ordinal);
        public int TransientFailuresRemaining { get; set; }
        public int PermanentFailureAfter { get; set; } = int.MaxValue;
        public int PageSizeOverride { get; set; } = int.MaxValue;
        private int writeCount;

        public Task<PutItemResponse> PutItemAsync(PutItemRequest request, CancellationToken cancellationToken)
        {
            lock (gate)
            {
                if (TransientFailuresRemaining-- > 0) throw new ProvisionedThroughputExceededException("synthetic throttling");
                if (++writeCount > PermanentFailureAfter) throw new InvalidOperationException("synthetic partial failure");
                var key = Key(request.Item);
                if (items.TryGetValue(key, out var existing) && existing.TryGetValue("recordComplete", out var complete) && complete.BOOL == true)
                    throw new ConditionalCheckFailedException("synthetic conditional failure");
                items[key] = request.Item;
                return Task.FromResult(new PutItemResponse());
            }
        }

        public Task<QueryResponse> QueryAsync(QueryRequest request, CancellationToken cancellationToken)
        {
            lock (gate)
            {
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
                        ["pk"] = last["pk"], ["sk"] = last["sk"], ["gsi1pk"] = last["gsi1pk"], ["gsi1sk"] = last["gsi1sk"]
                    };
                }
                return Task.FromResult(response);
            }
        }

        private static string Key(Dictionary<string, AttributeValue> item) => $"{item["pk"].S}|{item["sk"].S}";
    }
}
