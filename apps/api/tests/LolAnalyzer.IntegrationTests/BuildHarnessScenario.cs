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
    private const int MaxRequests = 300;
    public ConcurrentBag<(string Operation, double Milliseconds, double Capacity)> Telemetry { get; } = [];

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
        if (!key.Pk.StartsWith($"MATCH#la1#QA-{runId}-", StringComparison.Ordinal))
            throw new InvalidOperationException("Refusing a non-synthetic partition.");
        await gate.WaitAsync(token);
        try
        {
            if (!keys.Contains(key))
            {
                keys.Add(key);
                var temp = manifestPath + ".tmp";
                await File.WriteAllTextAsync(temp, JsonSerializer.Serialize(new HarnessManifest(table, runId, keys)), token);
                File.Move(temp, manifestPath, true);
            }
        }
        finally { gate.Release(); }
    }

    private sealed class MeasuredStore(BuildHarnessScenario owner) : IDynamoDbStore
    {
        public async Task<PutItemResponse> PutItemAsync(PutItemRequest request, CancellationToken token)
        {
            await owner.RegisterAsync(request.Item, token);
            owner.CountRequest();
            request.ReturnConsumedCapacity = ReturnConsumedCapacity.INDEXES;
            var timer = Stopwatch.StartNew();
            try
            {
                var response = await owner.client.PutItemAsync(request, token);
                owner.Telemetry.Add(("PutItem", timer.Elapsed.TotalMilliseconds, response.ConsumedCapacity?.CapacityUnits ?? 0));
                return response;
            }
            catch { owner.Telemetry.Add(("PutItemFailed", timer.Elapsed.TotalMilliseconds, 0)); throw; }
        }
        public async Task<QueryResponse> QueryAsync(QueryRequest request, CancellationToken token)
        {
            owner.CountRequest();
            request.ReturnConsumedCapacity = ReturnConsumedCapacity.INDEXES;
            var timer = Stopwatch.StartNew();
            var response = await owner.client.QueryAsync(request, token);
            owner.Telemetry.Add(("Query", timer.Elapsed.TotalMilliseconds, response.ConsumedCapacity?.CapacityUnits ?? 0));
            return response;
        }
    }

    private MatchBuildSnapshot Snapshot(string suffix, bool complete, DateTimeOffset timestamp, string patch = "16.1") => new(
        "build-v1", $"QA-{runId}-{suffix}", "la1", $"{patch}.1", patch, null, 420, timestamp, 1800,
        Enumerable.Range(1, 10).Select(i => new ParticipantBuildSnapshot(
            $"synthetic-{runId}-{i}", i, i <= 5 ? 100 : 200, championId, "MIDDLE", "fixture", i % 2 == 0,
            3, 2, 5, 100, 9000, 10000, 12, 4, 14,
            new RuneSnapshot("8000", "8100", [8005, 9111], [5008, 5008, 5001]), [1001, 3031, 0, 0, 0, 0, 3340], null)).ToArray(),
        complete ? [new PurchaseTimelineEvent(1000, 1, "ITEM_PURCHASED", 1001, null, false)] : [], complete);

    public async Task RunAsync(CancellationToken externalToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(externalToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(2));
        var token = timeout.Token;
        var repository = new DynamoDbBuildRepository(new MeasuredStore(this), new DynamoDbBuildRepositoryOptions
        { Enabled = true, TableName = table, RetentionDays = 30, MaxAttempts = 2 });
        try
        {
            var now = DateTimeOffset.UtcNow;
            var snapshot = Snapshot("complete", true, now);
            var first = await repository.SaveAsync(snapshot, token);
            Assert.Equal(12, first.Written);
            CountRequest();
            var readTimer = Stopwatch.StartNew();
            var participant = await client.GetItemAsync(new GetItemRequest
            {
                TableName = table, ConsistentRead = true, ReturnConsumedCapacity = ReturnConsumedCapacity.INDEXES,
                Key = new Dictionary<string, AttributeValue>
                {
                    ["pk"] = new() { S = $"MATCH#la1#QA-{runId}-complete" },
                    ["sk"] = new() { S = $"PARTICIPANT#synthetic-{runId}-1#build-v1" }
                }
            }, token);
            Telemetry.Add(("GetItem", readTimer.Elapsed.TotalMilliseconds, participant.ConsumedCapacity?.CapacityUnits ?? 0));
            Assert.Equal(4, int.Parse(participant.Item["summonerSpell1Id"].N, System.Globalization.CultureInfo.InvariantCulture));
            Assert.Equal(7, participant.Item["items"].L.Count);
            Assert.True(participant.Item.ContainsKey("runes"));
            Assert.True(long.Parse(participant.Item["expiresAt"].N, System.Globalization.CultureInfo.InvariantCulture) > now.ToUnixTimeSeconds());
            CountRequest();
            readTimer.Restart();
            var timeline = await client.GetItemAsync(new GetItemRequest
            {
                TableName = table, ConsistentRead = true, ReturnConsumedCapacity = ReturnConsumedCapacity.INDEXES,
                Key = new Dictionary<string, AttributeValue>
                {
                    ["pk"] = new() { S = $"MATCH#la1#QA-{runId}-complete" },
                    ["sk"] = new() { S = "TIMELINE#0000000001000#1#ITEM_PURCHASED#1001" }
                }
            }, token);
            Telemetry.Add(("GetItem", readTimer.Elapsed.TotalMilliseconds, timeline.ConsumedCapacity?.CapacityUnits ?? 0));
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
            Assert.Contains(Telemetry, x => x.Operation == "Query");
            Assert.True(File.Exists(manifestPath));
            await CleanupAsync(client, manifestPath, table, token);
            Assert.False(File.Exists(manifestPath));
        }
        finally
        {
            if (File.Exists(manifestPath)) await CleanupAsync(client, manifestPath, table, CancellationToken.None);
        }
    }

    public static async Task CleanupAsync(IAmazonDynamoDB client, string path, string expectedTable, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(2));
        var token = timeout.Token;
        var manifest = JsonSerializer.Deserialize<HarnessManifest>(await File.ReadAllTextAsync(path, token))
            ?? throw new InvalidOperationException("Invalid manifest.");
        if (manifest.Table != expectedTable || !Guid.TryParseExact(manifest.RunId, "N", out _) || manifest.Keys.Count > 100)
            throw new InvalidOperationException("Unsafe cleanup manifest.");
        foreach (var key in manifest.Keys)
        {
            if (!key.Pk.StartsWith($"MATCH#la1#QA-{manifest.RunId}-", StringComparison.Ordinal) ||
                !(key.Sk == "META#build-v1" || key.Sk.StartsWith($"PARTICIPANT#synthetic-{manifest.RunId}-", StringComparison.Ordinal) || key.Sk.StartsWith("TIMELINE#", StringComparison.Ordinal)))
                throw new InvalidOperationException("Unsafe synthetic key.");
        }
        foreach (var key in manifest.Keys)
        {
            var keyMap = new Dictionary<string, AttributeValue> { ["pk"] = new() { S = key.Pk }, ["sk"] = new() { S = key.Sk } };
            await client.DeleteItemAsync(new DeleteItemRequest { TableName = expectedTable, Key = keyMap }, token);
            var result = await client.GetItemAsync(new GetItemRequest { TableName = expectedTable, Key = keyMap, ConsistentRead = true }, token);
            if (result.Item is { Count: > 0 }) throw new InvalidOperationException("Synthetic cleanup verification failed.");
        }
        File.Delete(path);
    }

    internal sealed record HarnessKey(string Pk, string Sk);
    internal sealed record HarnessManifest(string Table, string RunId, List<HarnessKey> Keys);
    public void Dispose() => gate.Dispose();
}
