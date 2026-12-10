using System.Globalization;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using LolAnalyzer.Application.Builds;
using LolAnalyzer.Infrastructure.Builds;
using Xunit;

namespace LolAnalyzer.IntegrationTests;

public sealed class BuildCaptureControlsTests
{
    [Fact]
    public async Task DailyQuotaIsAtomicGlobalDeduplicatedAndRecoversAcrossDays()
    {
        var store = new ControlStore();
        var clock = new ControlClock();
        var options = Options(clock);
        var repository = new DynamoDbBuildRepository(store, options);
        var token = TestContext.Current.CancellationToken;
        var admissions = await Task.WhenAll(Enumerable.Range(0, 40).Select(id => Task.Run(() => repository.TryAdmitAsync($"LA1_quota-{id}", token), token)));
        Assert.Equal(2, admissions.Count(value => value));
        var firstAccepted = Array.FindIndex(admissions, value => value);
        Assert.True(await repository.TryAdmitAsync($"LA1_quota-{firstAccepted}", token));
        clock.Now = clock.Now.AddDays(1);
        Assert.True(await repository.TryAdmitAsync($"LA1_quota-{firstAccepted}", token));
        Assert.True(await repository.TryAdmitAsync("LA1_next-day", token));
        Assert.True(await repository.TryAdmitAsync("LA1_next-day-2", token));
        Assert.False(await repository.TryAdmitAsync("LA1_next-day-3", token));
    }

    [Fact]
    public async Task ExistingSnapshotBypassesExhaustedNewMatchQuota()
    {
        var store = new ControlStore();
        var repository = new DynamoDbBuildRepository(store, Options(new ControlClock()));
        var token = TestContext.Current.CancellationToken;
        await repository.SaveAsync(Snapshot("LA1_existing"), token);
        Assert.True(await repository.TryAdmitAsync("LA1_first", token));
        Assert.True(await repository.TryAdmitAsync("LA1_second", token));
        Assert.False(await repository.TryAdmitAsync("LA1_third", token));
        Assert.True(await repository.TryAdmitAsync("LA1_existing", token));
    }

    [Fact]
    public async Task DeletionRemovesRelationshipsIndexAndTimelineAndPreventsRecapture()
    {
        var store = new ControlStore();
        await VerifyDeletionAsync(store, Options(new ControlClock()), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task InterruptedDeletionRetainsDurableManifestAndResumes()
    {
        var store = new ControlStore { DeleteFailureAfter = 3 };
        var options = Options(new ControlClock());
        var repository = new DynamoDbBuildRepository(store, options);
        var token = TestContext.Current.CancellationToken;
        await repository.SaveAsync(Snapshot("LA1_interrupted-delete"), token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => repository.DeleteByPuuidAsync("synthetic-control-1", token));
        store.DeleteFailureAfter = int.MaxValue;
        repository = new DynamoDbBuildRepository(store, options);
        var resumed = await repository.DeleteByPuuidAsync("synthetic-control-1", token);
        Assert.True(resumed.Verified);
        Assert.Equal(1, resumed.MatchesDeleted);
        Assert.Null(await repository.GetSnapshotAsync("la1", "LA1_interrupted-delete", token));
    }

    [Fact]
    public async Task DisabledPersistenceDoesNotAdmitOrClaimVerifiedDeletion()
    {
        var options = Options(new ControlClock());
        options.Enabled = false;
        var repository = new DynamoDbBuildRepository(new ControlStore(), options);
        var token = TestContext.Current.CancellationToken;
        Assert.False(await repository.TryAdmitAsync("LA1_disabled", token));
        Assert.False((await repository.DeleteByPuuidAsync("synthetic", token)).Verified);
    }

    [Fact]
    public async Task MissingInverseIndexNeverClaimsVerifiedDeletion()
    {
        var options = Options(new ControlClock());
        options.EnablePuuidIndex = false;
        var repository = new DynamoDbBuildRepository(new ControlStore(), options);
        var result = await repository.DeleteByPuuidAsync("synthetic-control-1", TestContext.Current.CancellationToken);
        Assert.False(result.Verified);
    }

    [Fact(Skip = "Opt-in: scripts/test-dynamodb-local.sh starts the pinned official local image.", SkipUnless = nameof(DynamoDbLocalEnabled))]
    public async Task LocalValidatesTransactionalQuotaAndVerifiableDeletion()
    {
        var table = $"build-intel-test-control-{Environment.ProcessId}";
        using var client = BuildRuntimeClient.Create(new BuildRuntimeOptions
        {
            Mode = BuildRuntimeMode.Local,
            LocalEndpoint = Environment.GetEnvironmentVariable("DYNAMODB_LOCAL_ENDPOINT")!
        }, table, development: true);
        var token = TestContext.Current.CancellationToken;
        try
        {
            await client.CreateTableAsync(new CreateTableRequest
            {
                TableName = table,
                BillingMode = BillingMode.PAY_PER_REQUEST,
                AttributeDefinitions = [new("pk", ScalarAttributeType.S), new("sk", ScalarAttributeType.S), new("gsi1pk", ScalarAttributeType.S), new("gsi1sk", ScalarAttributeType.S)],
                KeySchema = [new("pk", KeyType.HASH), new("sk", KeyType.RANGE)],
                GlobalSecondaryIndexes = [new GlobalSecondaryIndex
                {
                    IndexName = "by-build-dimension", KeySchema = [new("gsi1pk", KeyType.HASH), new("gsi1sk", KeyType.RANGE)],
                    Projection = new Projection { ProjectionType = ProjectionType.ALL }
                }]
            }, token);
            var store = new AmazonDynamoDbStore(client);
            var options = Options(new ControlClock());
            options.TableName = table;
            var repository = new DynamoDbBuildRepository(store, options);
            Assert.True(await repository.TryAdmitAsync("LA1_control-first", token));
            Assert.True(await repository.TryAdmitAsync("LA1_control-first", token));
            Assert.True(await repository.TryAdmitAsync("LA1_control-second", token));
            Assert.False(await repository.TryAdmitAsync("LA1_control-third", token));
            options.DailyQuotaNamespace = "controls-concurrent";
            var concurrent = await Task.WhenAll(Enumerable.Range(0, 10).Select(id => repository.TryAdmitAsync($"LA1_concurrent-{id}", token)));
            Assert.Equal(2, concurrent.Count(admitted => admitted));
            await VerifyDeletionAsync(store, options, token);
        }
        finally
        {
            try { await client.DeleteTableAsync(table, token); } catch (ResourceNotFoundException) { }
        }
    }

    public static bool DynamoDbLocalEnabled => DynamoDbLocalIntegrationTests.IsDynamoDbLocalEnabled;

    private static async Task VerifyDeletionAsync(IDynamoDbStore store, DynamoDbBuildRepositoryOptions options, CancellationToken token)
    {
        var repository = new DynamoDbBuildRepository(store, options);
        var snapshot = Snapshot("LA1_control-delete");
        var saved = await repository.SaveAsync(snapshot, token);
        Assert.False(saved.IsPartial);
        Assert.Equal(12, saved.Written);
        var duplicate = await repository.SaveAsync(snapshot, token);
        Assert.Equal(12, duplicate.AlreadyPresent);
        Assert.NotNull(await repository.GetSnapshotAsync("la1", snapshot.MatchId, token));
        var deleted = await repository.DeleteByPuuidAsync("synthetic-control-1", token);
        Assert.True(deleted.Verified);
        Assert.False(deleted.LegacyCoverageComplete);
        Assert.Equal(1, deleted.MatchesDeleted);
        Assert.Null(await repository.GetSnapshotAsync("la1", snapshot.MatchId, token));
        await Assert.ThrowsAsync<BuildParticipantSuppressedException>(() => repository.SaveAsync(snapshot, token));
        var staleMatchWithDifferentRoster = snapshot with
        {
            Participants = snapshot.Participants.Select(participant => participant with { Puuid = participant.Puuid + "-new" }).ToArray()
        };
        await Assert.ThrowsAsync<BuildParticipantSuppressedException>(() => repository.SaveAsync(staleMatchWithDifferentRoster, token));
        var otherMatch = snapshot with { MatchId = "LA1_another-control" };
        await Assert.ThrowsAsync<BuildParticipantSuppressedException>(() => repository.SaveAsync(otherMatch, token));
        var page = await repository.QueryByDimensionAsync("16.1", 1, "MIDDLE", 420, 100, null, token);
        Assert.Empty(page.Items);
        var repeated = await repository.DeleteByPuuidAsync("synthetic-control-1", token);
        Assert.True(repeated.Verified);
        Assert.Equal(0, repeated.MatchesDeleted);
    }

    private static DynamoDbBuildRepositoryOptions Options(TimeProvider clock) => new()
    {
        Enabled = true,
        EnablePuuidIndex = true,
        DailyQuotaEnabled = true,
        DailyNewMatchLimit = 2,
        DailyQuotaNamespace = "controls",
        RetentionDays = 30,
        Clock = clock,
        DelayAsync = static (_, _) => Task.CompletedTask
    };

    private static MatchBuildSnapshot Snapshot(string matchId) => new(
        MatchBuildNormalizer.SchemaVersion, matchId, "la1", "16.1.1", "16.1", null, 420,
        new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero), 1800,
        Enumerable.Range(1, 10).Select(id => new ParticipantBuildSnapshot(
            $"synthetic-control-{id}", id, id <= 5 ? 100 : 200, 1, "MIDDLE", "fixture", id <= 5,
            3, 2, 5, 100, 9000, 10000, 12, 4, 14, null, [1001, 0, 0, 0, 0, 0, 3340], null)).ToArray(),
        [new PurchaseTimelineEvent(1000, 1, "ITEM_PURCHASED", 1001, null, false)], true)
    { IsDetailComplete = true };

    private sealed class ControlClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    // Models precisely the transaction shapes used by quota and suppression;
    // DynamoDB Local separately verifies the actual condition expressions.
    private sealed class ControlStore : IDynamoDbStore
    {
        public int DeleteFailureAfter { get; set; } = int.MaxValue;
        private int deleteCount;
        private readonly object gate = new();
        private readonly Dictionary<string, Dictionary<string, AttributeValue>> rows = new(StringComparer.Ordinal);
        private static string Key(Dictionary<string, AttributeValue> item) => item["pk"].S + "|" + item["sk"].S;

        public Task<PutItemResponse> PutItemAsync(PutItemRequest request, CancellationToken cancellationToken)
        {
            lock (gate) rows[Key(request.Item)] = request.Item;
            return Task.FromResult(new PutItemResponse());
        }

        public Task<DeleteItemResponse> DeleteItemAsync(DeleteItemRequest request, CancellationToken cancellationToken)
        {
            lock (gate)
            {
                if (++deleteCount > DeleteFailureAfter) throw new InvalidOperationException("synthetic interruption");
                rows.Remove(Key(request.Key));
            }
            return Task.FromResult(new DeleteItemResponse());
        }

        public Task<TransactWriteItemsResponse> TransactWriteItemsAsync(TransactWriteItemsRequest request, CancellationToken cancellationToken)
        {
            lock (gate)
            {
                var reasons = request.TransactItems.Select(_ => new CancellationReason { Code = "None" }).ToArray();
                for (var index = 0; index < request.TransactItems.Count; index++)
                {
                    var write = request.TransactItems[index];
                    var conflict = write.ConditionCheck is { } check && rows.ContainsKey(Key(check.Key));
                    if (write.Put is { } put && put.ConditionExpression is not null && rows.TryGetValue(Key(put.Item), out var existing))
                    {
                        conflict = put.ConditionExpression == "attribute_not_exists(pk)"
                            || existing.TryGetValue("recordComplete", out var complete) && complete.BOOL == true
                            && (!existing.TryGetValue("timelineComplete", out var timeline) || timeline.BOOL == true);
                    }
                    if (write.Update is { } update && rows.TryGetValue(Key(update.Key), out var counter))
                        conflict = int.Parse(counter["used"].N, CultureInfo.InvariantCulture) >= int.Parse(update.ExpressionAttributeValues[":limit"].N, CultureInfo.InvariantCulture);
                    if (conflict) reasons[index].Code = "ConditionalCheckFailed";
                }
                if (reasons.Any(reason => reason.Code == "ConditionalCheckFailed"))
                    throw new TransactionCanceledException("synthetic condition") { CancellationReasons = reasons.ToList() };
                foreach (var write in request.TransactItems)
                {
                    if (write.Put is { } put) rows[Key(put.Item)] = put.Item;
                    if (write.Update is { } update)
                    {
                        var key = Key(update.Key);
                        if (!rows.TryGetValue(key, out var counter)) rows[key] = counter = new(update.Key);
                        var count = counter.TryGetValue("used", out var value) ? int.Parse(value.N, CultureInfo.InvariantCulture) : 0;
                        counter["used"] = new AttributeValue { N = (count + 1).ToString(CultureInfo.InvariantCulture) };
                    }
                }
            }
            return Task.FromResult(new TransactWriteItemsResponse());
        }

        public Task<QueryResponse> QueryAsync(QueryRequest request, CancellationToken cancellationToken)
        {
            lock (gate)
            {
                IEnumerable<Dictionary<string, AttributeValue>> matches = rows.Values;
                if (request.ExpressionAttributeValues.TryGetValue(":pk", out var partition))
                    matches = matches.Where(row => row["pk"].S == partition.S);
                if (request.ExpressionAttributeValues.TryGetValue(":sk", out var sort))
                    matches = matches.Where(row => row["sk"].S == sort.S);
                if (request.ExpressionAttributeValues.TryGetValue(":dimension", out var dimension))
                    matches = matches.Where(row => row.TryGetValue("gsi1pk", out var value) && value.S == dimension.S);
                return Task.FromResult(new QueryResponse { Items = matches.ToList() });
            }
        }
    }
}
