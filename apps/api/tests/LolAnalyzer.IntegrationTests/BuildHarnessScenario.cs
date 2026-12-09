using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using LolAnalyzer.Application.Builds;
using LolAnalyzer.Infrastructure.Builds;
using Xunit;

namespace LolAnalyzer.IntegrationTests;

// Every prospective key is durably registered before its write. Manifests are
// deliberately retained until cleanup succeeds so an interrupted run is recoverable.
internal sealed class BuildHarnessScenario : IDisposable
{
    private readonly IAmazonDynamoDB client;
    private readonly string table;
    private readonly string runId = Guid.NewGuid().ToString("N");
    private readonly int championId = Random.Shared.Next(1_000_000, 1_900_000_000);
    private readonly string manifestPath;
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly List<HarnessKey> keys = [];
    private int requests;
    private int cleanupRequests;
    private const int MaxRequests = 380;
    private const int MaxCleanupRequests = 320;
    private readonly SemaphoreSlim pacingGate = new(1, 1);
    private long nextWriteTimestamp;
    public string RunId => runId;
    public string ManifestPath => manifestPath;
    public Func<CancellationToken, Task>? BeforeManifestDelete { get; set; }
    public string Phase { get; set; } = "scenario";
    // Minimum interval between write attempts; zero disables pacing.
    public TimeSpan WriteInterval { get; set; } = TimeSpan.Zero;
    public ConcurrentDictionary<string, int> RepositoryRetries { get; } = new();
    public Task RetryDelayAsync(TimeSpan delay, CancellationToken token)
    {
        RepositoryRetries.AddOrUpdate(Phase, 1, (_, count) => count + 1);
        return Task.Delay(delay, token);
    }

    public IDynamoDbStore Store => new MeasuredStore(this);
    public ConcurrentBag<Measurement> Measurements { get; } = [];

    public BuildHarnessScenario(IAmazonDynamoDB client, string table, string manifestDirectory)
    {
        this.client = client;
        this.table = table;
        Directory.CreateDirectory(manifestDirectory);
        manifestPath = Path.Combine(manifestDirectory, $"build-harness-{runId}.json");
    }

    private void CountRequest()
    {
        if (Interlocked.Increment(ref requests) > MaxRequests)
            throw new InvalidOperationException("Synthetic request limit exceeded.");
    }

    private async Task RegisterAsync(Dictionary<string, AttributeValue> item, CancellationToken token)
    {
        var key = new HarnessKey(item["pk"].S, item["sk"].S);
        if (!key.Pk.StartsWith($"MATCH#QA-{runId}-", StringComparison.Ordinal))
            throw new InvalidOperationException("Refusing a non-synthetic partition.");
        await gate.WaitAsync(token);
        try
        {
            if (!keys.Contains(key))
            {
                if (keys.Count >= 150) throw new InvalidOperationException("Synthetic key limit exceeded.");
                var prospective = new List<HarnessKey>(keys) { key };
                var temp = manifestPath + ".tmp";
                await File.WriteAllTextAsync(temp, JsonSerializer.Serialize(new HarnessManifest(table, runId, prospective)), token);
                File.Move(temp, manifestPath, true);
                keys.Add(key);
            }
        }
        finally { gate.Release(); }
    }

    public sealed record CapacityBreakdown(double? Total, double? Read, double? Write);
    public sealed record Measurement(string Phase, string Operation, string Outcome, double Milliseconds,
        CapacityBreakdown? Total, CapacityBreakdown? Table,
        IReadOnlyDictionary<string, CapacityBreakdown>? GlobalIndexes,
        IReadOnlyDictionary<string, CapacityBreakdown>? LocalIndexes);

    private static CapacityBreakdown? Capacity(Capacity? value) => value == null ? null :
        new(value.CapacityUnits, value.ReadCapacityUnits, value.WriteCapacityUnits);

    private void Record(string phase, string operation, string outcome, double milliseconds, ConsumedCapacity? capacity)
    {
        static IReadOnlyDictionary<string, CapacityBreakdown>? Indexes(Dictionary<string, Capacity>? indexes) =>
            indexes?.ToDictionary(x => x.Key, x => Capacity(x.Value)!);
        Measurements.Add(new(phase, operation, outcome, milliseconds,
            capacity == null ? null : new(capacity.CapacityUnits, capacity.ReadCapacityUnits, capacity.WriteCapacityUnits),
            Capacity(capacity?.Table), Indexes(capacity?.GlobalSecondaryIndexes), Indexes(capacity?.LocalSecondaryIndexes)));
    }

    private async Task<T> MeasureAsync<T>(string phase, string operation, Func<Task<T>> action, Func<T, ConsumedCapacity?> capacity)
    {
        var timer = Stopwatch.StartNew();
        try
        {
            var result = await action();
            Record(phase, operation, "success", timer.Elapsed.TotalMilliseconds, capacity(result));
            return result;
        }
        catch (Exception ex)
        {
            var outcome = ex switch
            {
                ConditionalCheckFailedException => "conditional",
                ProvisionedThroughputExceededException => "throttling",
                RequestLimitExceededException => "throttling",
                Amazon.Runtime.AmazonServiceException service when service.ErrorCode is "ThrottlingException" or "Throttling" or "RequestThrottledException" => "throttling",
                _ => "failure"
            };
            Record(phase, operation, outcome, timer.Elapsed.TotalMilliseconds, null);
            throw;
        }
    }

    public void WriteSummary(Action<string> output)
    {
        static double? KnownSum(IEnumerable<double?> values)
        {
            var known = values.OfType<double>().ToArray();
            return known.Length == 0 ? null : known.Sum();
        }

        static object Summarize(IEnumerable<CapacityBreakdown?> values)
        {
            var entries = values.ToArray();
            return new
            {
                Reported = entries.Count(x => x != null),
                Capacity = KnownSum(entries.Select(x => x?.Total)),
                Read = KnownSum(entries.Select(x => x?.Read)),
                Write = KnownSum(entries.Select(x => x?.Write))
            };
        }

        foreach (var group in Measurements.GroupBy(x => new { x.Phase, x.Operation, x.Outcome })
                     .OrderBy(x => x.Key.Phase).ThenBy(x => x.Key.Operation).ThenBy(x => x.Key.Outcome))
        {
            var entries = group.ToArray();
            output("DDB " + JsonSerializer.Serialize(new
            {
                group.Key.Phase,
                group.Key.Operation,
                group.Key.Outcome,
                Count = entries.Length,
                Total = Summarize(entries.Select(x => x.Total)),
                Table = Summarize(entries.Select(x => x.Table)),
                Gsi = entries.SelectMany(x => x.GlobalIndexes ?? new Dictionary<string, CapacityBreakdown>())
                    .GroupBy(x => x.Key).ToDictionary(x => x.Key, x => Summarize(x.Select(v => v.Value))),
                AverageMilliseconds = entries.Average(x => x.Milliseconds),
                MaxMilliseconds = entries.Max(x => x.Milliseconds)
            }));
        }
        output("DDB repository retries " + JsonSerializer.Serialize(RepositoryRetries));
    }

    private async Task PaceWriteAsync(CancellationToken token)
    {
        var interval = WriteInterval;
        if (interval < TimeSpan.Zero || interval > TimeSpan.FromSeconds(10))
            throw new InvalidOperationException("Write interval must be between zero and ten seconds.");
        await pacingGate.WaitAsync(token);
        try
        {
            var delay = nextWriteTimestamp - Stopwatch.GetTimestamp();
            if (delay > 0) await Task.Delay(TimeSpan.FromSeconds((double)delay / Stopwatch.Frequency), token);
            nextWriteTimestamp = Stopwatch.GetTimestamp() + (long)(interval.TotalSeconds * Stopwatch.Frequency);
        }
        finally { pacingGate.Release(); }
    }

    private sealed class MeasuredStore(BuildHarnessScenario owner) : IDynamoDbStore
    {
        public async Task<PutItemResponse> PutItemAsync(PutItemRequest request, CancellationToken token)
        {
            await owner.RegisterAsync(request.Item, token);
            owner.CountRequest();
            request.ReturnConsumedCapacity = ReturnConsumedCapacity.INDEXES;
            var phase = owner.Phase;
            await owner.PaceWriteAsync(token);
            return await owner.MeasureAsync(phase, "PutItem", () => owner.client.PutItemAsync(request, token), x => x.ConsumedCapacity);
        }
        public async Task<QueryResponse> QueryAsync(QueryRequest request, CancellationToken token)
        {
            owner.CountRequest();
            request.ReturnConsumedCapacity = ReturnConsumedCapacity.INDEXES;
            var phase = owner.Phase;
            return await owner.MeasureAsync(phase, "Query", () => owner.client.QueryAsync(request, token), x => x.ConsumedCapacity);
        }
    }

    private MatchBuildSnapshot Snapshot(string suffix, bool complete, DateTimeOffset timestamp, string patch = "16.1", int? syntheticChampion = null) => new(
        "build-v1", $"QA-{runId}-{suffix}", "la1", $"{patch}.1", patch, null, 420, timestamp, 1800,
        Enumerable.Range(1, 10).Select(i => new ParticipantBuildSnapshot(
            $"synthetic-{runId}-{i}", i, i <= 5 ? 100 : 200, syntheticChampion ?? championId, "MIDDLE", "fixture", i % 2 == 0,
            3, 2, 5, 100, 9000, 10000, 12, 4, 14,
            new RuneSnapshot("8000", "8100", [8005, 9111], [5008, 5008, 5001]), [1001, 3031, 0, 0, 0, 0, 3340], null)).ToArray(),
        complete ? [new PurchaseTimelineEvent(1000, 1, "ITEM_PURCHASED", 1001, null, false)] : [], complete);

    public async Task RunAsync(CancellationToken externalToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(externalToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(2));
        var token = timeout.Token;
        var repository = new DynamoDbBuildRepository(Store, new DynamoDbBuildRepositoryOptions
        { Enabled = true, TableName = table, RetentionDays = 30, MaxAttempts = 2, DelayAsync = RetryDelayAsync });
        BeforeManifestDelete = async cleanupToken =>
        {
            Phase = "E_gsi_convergence";
            foreach (var patch in new[] { "16.1", "16.2" })
            {
                var converged = false;
                for (var attempt = 0; attempt < 5; attempt++)
                {
                    var response = await Store.QueryAsync(new QueryRequest
                    {
                        TableName = table,
                        IndexName = "by-build-dimension",
                        Limit = 100,
                        KeyConditionExpression = "gsi1pk = :dimension",
                        FilterExpression = "contains(matchId, :run)",
                        ExpressionAttributeValues = new()
                        {
                            [":dimension"] = new() { S = $"BUILD#{patch}#{championId}#MIDDLE#420" },
                            [":run"] = new() { S = runId }
                        }
                    }, cleanupToken);
                    if (response.Items.Count == 0 && (response.LastEvaluatedKey is null || response.LastEvaluatedKey.Count == 0))
                    {
                        converged = true;
                        break;
                    }
                    if (attempt < 4) await Task.Delay(200 * (attempt + 1), cleanupToken);
                }
                if (!converged) throw new TimeoutException("GSI cleanup did not converge; manifest retained.");
            }
        };
        try
        {
            var now = DateTimeOffset.UtcNow;
            var snapshot = Snapshot("complete", true, now);
            var first = await repository.SaveAsync(snapshot, token);
            Assert.Equal(12, first.Written);
            CountRequest();
            var participant = await MeasureAsync(Phase, "GetItem", () => client.GetItemAsync(new GetItemRequest
            {
                TableName = table,
                ConsistentRead = true,
                ReturnConsumedCapacity = ReturnConsumedCapacity.INDEXES,
                Key = new Dictionary<string, AttributeValue>
                {
                    ["pk"] = new() { S = $"MATCH#QA-{runId}-complete" },
                    ["sk"] = new() { S = $"PARTICIPANT#synthetic-{runId}-1#build-v1" }
                }
            }, token), x => x.ConsumedCapacity);
            Assert.Equal(4, int.Parse(participant.Item["summonerSpell1Id"].N, System.Globalization.CultureInfo.InvariantCulture));
            Assert.Equal(7, participant.Item["items"].L.Count);
            Assert.True(participant.Item.ContainsKey("runes"));
            Assert.True(long.Parse(participant.Item["expiresAt"].N, System.Globalization.CultureInfo.InvariantCulture) > now.ToUnixTimeSeconds());
            CountRequest();
            var timeline = await MeasureAsync(Phase, "GetItem", () => client.GetItemAsync(new GetItemRequest
            {
                TableName = table,
                ConsistentRead = true,
                ReturnConsumedCapacity = ReturnConsumedCapacity.INDEXES,
                Key = new Dictionary<string, AttributeValue>
                {
                    ["pk"] = new() { S = $"MATCH#QA-{runId}-complete" },
                    ["sk"] = new() { S = "TIMELINE#0000000001000#00000000" }
                }
            }, token), x => x.ConsumedCapacity);
            Assert.Equal("1001", timeline.Item["itemId"].N);
            Assert.Equal(12, (await repository.SaveAsync(snapshot, token)).AlreadyPresent);
            var concurrent = Snapshot("concurrent", true, now);
            var results = await Task.WhenAll(repository.SaveAsync(concurrent, token), repository.SaveAsync(concurrent, token));
            Assert.Equal(12, results.Sum(x => x.Written));
            Assert.Equal(12, results.Sum(x => x.AlreadyPresent));
            var incomplete = Snapshot("upgrade", false, now);
            Assert.Equal(11, (await repository.SaveAsync(incomplete, token)).Written);
            Assert.Equal(12, (await repository.SaveAsync(incomplete with { IsTimelineComplete = true, Timeline = snapshot.Timeline }, token)).Written);
            var expired = Snapshot("expired", true, now.AddDays(-31));
            Assert.Equal(12, (await repository.SaveAsync(expired, token)).Written);
            var otherPatch = Snapshot("patch", true, now, "16.2");
            Assert.Equal(12, (await repository.SaveAsync(otherPatch, token)).Written);
            var items = new List<DynamoDbBuildQueryItem>();
            for (var attempt = 0; attempt < 5; attempt++)
            {
                items.Clear();
                string? cursor = null;
                var pages = 0;
                do
                {
                    var page = await repository.QueryByDimensionAsync("16.1", championId, "MIDDLE", 420, 7, cursor, token);
                    items.AddRange(page.Items.Where(x => x.MatchId.Contains(runId, StringComparison.Ordinal)));
                    cursor = page.NextCursor;
                    Assert.True(++pages <= 20);
                } while (cursor != null);
                if (items.Count == 30) break;
                if (attempt < 4) await Task.Delay(TimeSpan.FromMilliseconds(200 * (attempt + 1)), token);
            }
            Assert.Equal(30, items.Count);
            Assert.All(items, x => { Assert.Equal("16.1", x.Patch); Assert.Equal(4, x.SummonerSpell1Id); Assert.NotNull(x.Runes); });
            Assert.DoesNotContain(items, x => x.MatchId.EndsWith("expired", StringComparison.Ordinal));
            var otherCount = 0;
            for (var attempt = 0; attempt < 5; attempt++)
            {
                var other = await repository.QueryByDimensionAsync("16.2", championId, "MIDDLE", 420, 20, null, token);
                otherCount = other.Items.Count(x => x.MatchId.Contains(runId, StringComparison.Ordinal));
                if (otherCount == 10) break;
                if (attempt < 4) await Task.Delay(TimeSpan.FromMilliseconds(200 * (attempt + 1)), token);
            }
            Assert.Equal(10, otherCount);
            Assert.Contains(Measurements, x => x.Operation == "Query" && x.Outcome == "success");
            Assert.True(File.Exists(manifestPath));
        }
        finally
        {
            if (File.Exists(manifestPath)) await CleanupAsync(CancellationToken.None);
        }
        Assert.False(File.Exists(manifestPath));
    }

    internal static int RuntimeChampion(string id) =>
        1_000_000_000 + (int)(uint.Parse(id.AsSpan(0, 8), System.Globalization.NumberStyles.HexNumber,
            System.Globalization.CultureInfo.InvariantCulture) % 800_000_000);

    public async Task RunRuntimeAsync(Func<bool> renewalObserved, string expectedArn, CancellationToken token)
    {
        var repository = new DynamoDbBuildRepository(Store, new DynamoDbBuildRepositoryOptions
        {
            Enabled = true,
            TableName = table,
            RetentionDays = 30,
            MaxAttempts = 2,
            DelayAsync = RetryDelayAsync
        });
        var champion = RuntimeChampion(runId);
        var snapshot = Snapshot("runtime", true, DateTimeOffset.UtcNow, syntheticChampion: champion);
        var description = await client.DescribeTableAsync(table, token);
        Assert.Equal(TableStatus.ACTIVE, description.Table.TableStatus);
        Assert.Equal(expectedArn, description.Table.TableArn);

        var first = await repository.SaveAsync(snapshot, token);
        Assert.Equal(12, first.Written);
        Assert.Equal(0, first.Failed);
        var duplicate = await repository.SaveAsync(snapshot, token);
        Assert.Equal(12, duplicate.AlreadyPresent);
        Assert.Equal(0, duplicate.Failed);
        await AssertRuntimePageAsync(repository, champion, snapshot.MatchId, token);

        while (!renewalObserved())
        {
            await Task.Delay(TimeSpan.FromSeconds(30), token);
            await AssertRuntimePageAsync(repository, champion, snapshot.MatchId, token);
        }
    }

    private static async Task AssertRuntimePageAsync(DynamoDbBuildRepository repository, int champion, string matchId, CancellationToken token)
    {
        for (var attempt = 0; attempt < 8; attempt++)
        {
            var page = await repository.QueryByDimensionAsync("16.1", champion, "MIDDLE", 420, 50, null, token);
            if (page.Items.Count(x => x.MatchId == matchId) == 10) return;
            if (attempt < 7) await Task.Delay(250 * (attempt + 1), token);
        }
        throw new InvalidOperationException("Runtime GSI did not return the ten synthetic participants.");
    }

    public static Task CleanupRuntimeAsync(IAmazonDynamoDB dataTester, string path, string expectedTable, CancellationToken cancellationToken) =>
        CleanupCoreAsync(dataTester, path, expectedTable, null, cancellationToken, async (manifest, token) =>
        {
            var champion = RuntimeChampion(manifest.RunId);
            for (var attempt = 0; attempt < 8; attempt++)
            {
                var response = await dataTester.QueryAsync(new QueryRequest
                {
                    TableName = expectedTable,
                    IndexName = "by-build-dimension",
                    Limit = 50,
                    ReturnConsumedCapacity = ReturnConsumedCapacity.INDEXES,
                    KeyConditionExpression = "gsi1pk = :dimension",
                    FilterExpression = "matchId = :match",
                    ExpressionAttributeValues = new()
                    {
                        [":dimension"] = new() { S = $"BUILD#16.1#{champion}#MIDDLE#420" },
                        [":match"] = new() { S = $"QA-{manifest.RunId}-runtime" }
                    }
                }, token);
                if (response.Items.Count == 0 && (response.LastEvaluatedKey is null || response.LastEvaluatedKey.Count == 0)) return;
                if (attempt < 7) await Task.Delay(250 * (attempt + 1), token);
            }
            throw new TimeoutException("Runtime GSI cleanup did not converge; manifest retained.");
        });

    public Task CleanupAsync(CancellationToken cancellationToken) => CleanupCoreAsync(client, manifestPath, table, this, cancellationToken);

    public static Task CleanupAsync(IAmazonDynamoDB client, string path, string expectedTable, CancellationToken cancellationToken) =>
        CleanupCoreAsync(client, path, expectedTable, null, cancellationToken);

    private static async Task CleanupCoreAsync(IAmazonDynamoDB client, string path, string expectedTable, BuildHarnessScenario? owner, CancellationToken cancellationToken,
        Func<HarnessManifest, CancellationToken, Task>? checkRuntimeIndex = null)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(2));
        var token = timeout.Token;
        var manifest = JsonSerializer.Deserialize<HarnessManifest>(await File.ReadAllTextAsync(path, token))
            ?? throw new InvalidOperationException("Invalid manifest.");
        if (manifest.Table != expectedTable || !Guid.TryParseExact(manifest.RunId, "N", out _) || manifest.Keys.Count > 150)
            throw new InvalidOperationException("Unsafe cleanup manifest.");
        foreach (var key in manifest.Keys)
        {
            if (!key.Pk.StartsWith($"MATCH#QA-{manifest.RunId}-", StringComparison.Ordinal) ||
                !(key.Sk == "META#build-v1" || key.Sk.StartsWith($"PARTICIPANT#synthetic-{manifest.RunId}-", StringComparison.Ordinal) || key.Sk.StartsWith("TIMELINE#", StringComparison.Ordinal)))
                throw new InvalidOperationException("Unsafe synthetic key.");
        }
        if (checkRuntimeIndex is not null && (manifest.Keys.Count > 12 ||
            manifest.Keys.Any(key => key.Pk != $"MATCH#QA-{manifest.RunId}-runtime")))
            throw new InvalidOperationException("Manifest does not belong to the runtime scenario.");

        foreach (var key in manifest.Keys)
        {
            if (owner != null && Interlocked.Add(ref owner.cleanupRequests, 2) > MaxCleanupRequests)
                throw new InvalidOperationException("Synthetic cleanup request limit exceeded.");
            var keyMap = new Dictionary<string, AttributeValue> { ["pk"] = new() { S = key.Pk }, ["sk"] = new() { S = key.Sk } };
            var delete = new DeleteItemRequest { TableName = expectedTable, Key = keyMap, ReturnConsumedCapacity = ReturnConsumedCapacity.INDEXES };
            var get = new GetItemRequest { TableName = expectedTable, Key = keyMap, ConsistentRead = true, ReturnConsumedCapacity = ReturnConsumedCapacity.INDEXES };
            if (checkRuntimeIndex is not null) await Task.Delay(125, token);
            if (owner != null) await owner.PaceWriteAsync(token);
            if (owner == null) await client.DeleteItemAsync(delete, token);
            else await owner.MeasureAsync("cleanup", "DeleteItem", () => client.DeleteItemAsync(delete, token), x => x.ConsumedCapacity);
            var result = owner == null ? await client.GetItemAsync(get, token) :
                await owner.MeasureAsync("cleanup", "GetItem", () => client.GetItemAsync(get, token), x => x.ConsumedCapacity);
            if (result.Item is { Count: > 0 }) throw new InvalidOperationException("Synthetic cleanup verification failed.");
        }
        if (owner?.BeforeManifestDelete is { } beforeDelete) await beforeDelete(token);
        if (checkRuntimeIndex is not null) await checkRuntimeIndex(manifest, token);
        File.Delete(path);
    }

    internal sealed record HarnessKey(string Pk, string Sk);
    internal sealed record HarnessManifest(string Table, string RunId, List<HarnessKey> Keys);
    public void Dispose() { gate.Dispose(); pacingGate.Dispose(); }
}
