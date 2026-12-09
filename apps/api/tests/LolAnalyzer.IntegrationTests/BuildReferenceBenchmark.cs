using System.Globalization;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using LolAnalyzer.Application.Builds;
using LolAnalyzer.Application.Riot;
using LolAnalyzer.Infrastructure.Builds;
using Xunit;

namespace LolAnalyzer.IntegrationTests;

internal static class BuildReferenceBenchmark
{
    private sealed class SizingStore(IDynamoDbStore inner) : IDynamoDbStore
    {
        public List<Dictionary<string, AttributeValue>> Items { get; } = [];
        public Task<PutItemResponse> PutItemAsync(PutItemRequest request, CancellationToken token)
        {
            Items.Add(request.Item);
            return inner.PutItemAsync(request, token);
        }
        public Task<QueryResponse> QueryAsync(QueryRequest request, CancellationToken token) => inner.QueryAsync(request, token);
    }

    public static async Task RunAsync(IAmazonDynamoDB client, string table, string manifestDirectory, Action<string> output, CancellationToken token, bool paceWrites = true)
    {
        using var scenario = new BuildHarnessScenario(client, table, manifestDirectory) { WriteInterval = TimeSpan.FromMilliseconds(paceWrites ? 125 : 0) };
        var store = new SizingStore(scenario.Store);
        var repository = new DynamoDbBuildRepository(store, new DynamoDbBuildRepositoryOptions
        { Enabled = true, TableName = table, RetentionDays = 30, MaxAttempts = 3, DelayAsync = scenario.RetryDelayAsync });
        var champion = Random.Shared.Next(1_000_000, 1_900_000_000);
        var participants = Enumerable.Range(1, 10).Select(id => new RiotMatchParticipantData(
            $"synthetic-{scenario.RunId}-{id}", "synthetic", "LAN", 100, id, champion, "Annie", "MIDDLE", null,
            1, 0, 2, true, 100, 200, 3, 50)).ToArray();
        var snapshot = MatchBuildNormalizer.Normalize(new RiotMatchData($"QA-{scenario.RunId}-reference", 420, null, null,
            DateTimeOffset.UtcNow, 1800, "16.1.1", "{}", participants), "la1") with
        {
            Timeline = Enumerable.Range(0, 100).Select(index => new PurchaseTimelineEvent(index * 1000, index % 10 + 1,
                "ITEM_PURCHASED", 1001, null, false)).ToArray()
        };
        try
        {
            scenario.Phase = "A_initial";
            var first = await repository.SaveAsync(snapshot, token);
            Assert.Equal(111, first.Written);
            Assert.Equal(0, first.Failed);
            var rows = store.Items.Take(111).ToArray();
            var indexed = rows.Where(x => x.ContainsKey("gsi1pk")).ToArray();
            Assert.Equal(111, rows.Length);
            Assert.Equal(10, indexed.Length);
            output($"REFERENCE records={rows.Length} estimatedTableWRU={rows.Sum(DynamoDbSizeEstimate.WriteUnits)} estimatedGsiWRU={indexed.Sum(DynamoDbSizeEstimate.WriteUnits)} estimatedStorageBytes={rows.Sum(DynamoDbSizeEstimate.StorageBytes) + indexed.Sum(DynamoDbSizeEstimate.StorageBytes)} estimatedQueryRRU={DynamoDbSizeEstimate.QueryReadUnits(indexed).ToString(CultureInfo.InvariantCulture)}");

            scenario.Phase = "B_query";
            DynamoDbBuildQueryPage? page = null;
            for (var attempt = 0; attempt < 10; attempt++)
            {
                page = await repository.QueryByDimensionAsync("16.1", champion, "MIDDLE", 420, 100, null, token);
                if (page.Items.Count(x => x.MatchId == snapshot.MatchId) == 10) break;
                if (attempt < 9) await Task.Delay(250 * (attempt + 1), token);
            }
            Assert.NotNull(page);
            Assert.Equal(10, page.Items.Count(x => x.MatchId == snapshot.MatchId));
            Assert.Null(page.NextCursor);

            scenario.Phase = "D_update";
            var complete = snapshot with { IsTimelineComplete = true };
            var update = await repository.SaveAsync(complete, token);
            // F5A upgrades the 100 timeline rows from recordComplete=false to true,
            // as well as the ten participant rows and match metadata.
            Assert.Equal(111, update.Written);
            Assert.Equal(0, update.AlreadyPresent);
            Assert.Equal(0, update.Failed);
            scenario.Phase = "C_idempotent";
            var duplicate = await repository.SaveAsync(complete, token);
            Assert.Equal(111, duplicate.AlreadyPresent);
            Assert.Equal(0, duplicate.Failed);

            scenario.BeforeManifestDelete = async cleanupToken =>
            {
                scenario.Phase = "E_gsi_convergence";
                for (var attempt = 0; attempt < 10; attempt++)
                {
                    var remaining = await scenario.Store.QueryAsync(new QueryRequest
                    {
                        TableName = table,
                        IndexName = "by-build-dimension",
                        KeyConditionExpression = "gsi1pk = :dimension",
                        FilterExpression = "contains(matchId, :run)",
                        Limit = 100,
                        ExpressionAttributeValues = new()
                        {
                            [":dimension"] = new() { S = $"BUILD#16.1#{champion}#MIDDLE#420" },
                            [":run"] = new() { S = scenario.RunId }
                        }
                    }, cleanupToken);
                    if (remaining.Items.Count == 0 && (remaining.LastEvaluatedKey is null || remaining.LastEvaluatedKey.Count == 0)) return;
                    if (attempt < 9) await Task.Delay(250 * (attempt + 1), cleanupToken);
                }
                throw new TimeoutException("GSI cleanup did not converge; manifest retained.");
            };
        }
        finally
        {
            try { if (File.Exists(scenario.ManifestPath)) await scenario.CleanupAsync(CancellationToken.None); }
            finally
            {
                scenario.WriteSummary(output);
            }
        }
    }
}
