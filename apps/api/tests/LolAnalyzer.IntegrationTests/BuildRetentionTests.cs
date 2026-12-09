using Amazon.DynamoDBv2.Model;
using LolAnalyzer.Application.Builds;
using LolAnalyzer.Application.Riot;
using LolAnalyzer.Infrastructure.Builds;
using Xunit;

namespace LolAnalyzer.IntegrationTests;

public sealed class BuildRetentionTests(ITestOutputHelper output)
{
    [Fact]
    public async Task RetentionIsAnchoredToMatchAndFiltersExpiredRows()
    {
        var store = new CaptureStore();
        var options = new DynamoDbBuildRepositoryOptions { Enabled = true, RetentionDays = 30 };
        var repository = new DynamoDbBuildRepository(store, options);
        var end = DateTimeOffset.UtcNow.AddDays(-31);
        var participants = Enumerable.Range(1, 10).Select(id => new RiotMatchParticipantData(
            $"synthetic-{id}", "synthetic", "LAN", 100, id, 1, "Annie", "MIDDLE", null,
            1, 0, 2, true, 100, 200, 3, 50)).ToArray();
        var snapshot = MatchBuildNormalizer.Normalize(new RiotMatchData("SYNTHETIC", 420, null, null, end,
            1800, "16.1.1", "{}", participants), "la1") with
        {
            Timeline = Enumerable.Range(0, 100).Select(index => new PurchaseTimelineEvent(
                index * 1000, index % 10 + 1, "ITEM_PURCHASED", 1001, null, false)).ToArray()
        };
        await repository.SaveAsync(snapshot, TestContext.Current.CancellationToken);
        Assert.Equal(111, store.Writes.Count);
        Assert.All(store.Writes, item => Assert.Equal(end.AddDays(30).ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture), item["expiresAt"].N));
        var first = store.Writes.Select(item => item["expiresAt"].N).ToArray();
        await repository.SaveAsync(snapshot, TestContext.Current.CancellationToken);
        Assert.Equal(first, store.Writes.Skip(111).Select(item => item["expiresAt"].N));
        var page = await repository.QueryByDimensionAsync("16.1", 1, "MIDDLE", 420, 50, null, TestContext.Current.CancellationToken);
        Assert.Empty(page.Items);
        Assert.Contains("expiresAt", store.LastQuery!.FilterExpression, StringComparison.Ordinal);
        var rows = store.Writes.Take(111).ToArray();
        var indexed = rows.Where(item => item.ContainsKey("gsi1pk")).ToArray();
        output.WriteLine($"FIXTURE: records={rows.Length}; avgBytes={rows.Average(DynamoDbSizeEstimate.ItemBytes):F2}; maxBytes={rows.Max(DynamoDbSizeEstimate.ItemBytes)}; timelineBytes={rows.Where(item => item["entity"].S == "timeline").Sum(DynamoDbSizeEstimate.ItemBytes)}; baseWRU={rows.Sum(DynamoDbSizeEstimate.WriteUnits)}; gsiWRU={indexed.Sum(DynamoDbSizeEstimate.WriteUnits)}; storageBytes={rows.Sum(DynamoDbSizeEstimate.StorageBytes) + indexed.Sum(DynamoDbSizeEstimate.StorageBytes)}; queryRRU={DynamoDbSizeEstimate.QueryReadUnits(indexed)}");
    }

    private sealed class CaptureStore : IDynamoDbStore
    {
        public List<Dictionary<string, AttributeValue>> Writes { get; } = [];
        public QueryRequest? LastQuery { get; private set; }
        public Task<PutItemResponse> PutItemAsync(PutItemRequest request, CancellationToken cancellationToken)
        { Writes.Add(request.Item); return Task.FromResult(new PutItemResponse()); }
        public Task<QueryResponse> QueryAsync(QueryRequest request, CancellationToken cancellationToken)
        {
            LastQuery = request;
            return Task.FromResult(new QueryResponse { Items = Writes.Where(item => item.ContainsKey("gsi1pk")).ToList() });
        }
    }
}
