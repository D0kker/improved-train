using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using LolAnalyzer.Application.Builds;
using LolAnalyzer.Infrastructure.Builds;
using Xunit;

namespace LolAnalyzer.IntegrationTests;

// Reusable with an already authorized client and table; this file never creates an AWS connection.
internal static class BuildAggregationHarness
{
    public static async Task RunAsync(IAmazonDynamoDB client, string table, string manifestDirectory, CancellationToken token, Action<string>? output = null)
    {
        using var scenario = new BuildHarnessScenario(client, table, manifestDirectory) { WriteInterval = TimeSpan.FromMilliseconds(125) };
        var run = scenario.RunId;
        var champion = Random.Shared.Next(9000, 9999);
        var repository = new DynamoDbBuildRepository(scenario.Store, new DynamoDbBuildRepositoryOptions
        { Enabled = true, TableName = table, RetentionDays = 30, MaxAttempts = 2, DelayAsync = scenario.RetryDelayAsync });
        var source = new DynamoDbHistoricalBuildDataSource(repository);
        var now = DateTimeOffset.UtcNow;
        scenario.BeforeManifestDelete = async cancellationToken =>
        {
            foreach (var dimension in new[] { $"BUILD#16.1#{champion}#MIDDLE#420", $"BUILD#16.2#{champion}#MIDDLE#420",
                         $"BUILD#16.1#{champion + 1}#MIDDLE#420", $"BUILD#16.1#{champion}#TOP#420", $"BUILD#16.1#{champion}#MIDDLE#440" })
            {
                var converged = false;
                for (var attempt = 0; attempt < 10; attempt++)
                {
                    var response = await scenario.Store.QueryAsync(new QueryRequest
                    {
                        TableName = table,
                        IndexName = "by-build-dimension",
                        Limit = 100,
                        KeyConditionExpression = "gsi1pk = :dimension",
                        FilterExpression = "contains(matchId, :run)",
                        ExpressionAttributeValues = new() { [":dimension"] = new() { S = dimension }, [":run"] = new() { S = run } }
                    }, cancellationToken);
                    if (response.Items.Count == 0 && (response.LastEvaluatedKey is null || response.LastEvaluatedKey.Count == 0)) { converged = true; break; }
                    if (attempt < 9) await Task.Delay(250 * (attempt + 1), cancellationToken);
                }
                if (!converged) throw new TimeoutException("GSI cleanup did not converge; manifest retained.");
            }
        };
        MatchBuildSnapshot Fixture(string name, string patch, int champ, string role, int queue, bool win, int item, bool expired = false) => new(
            "build-v1", $"QA-{run}-{name}", "la1", patch + ".1", patch, null, queue,
            now.AddDays(expired ? -31 : -1).AddSeconds(name switch { "a" => 1, "b" => 2, "c" => 3, _ => 0 }), 1800,
            [new ParticipantBuildSnapshot($"synthetic-{run}-1", 1, 100, champ, role, "fixture", win,
                3, 2, 5, 100, 9000, 10000, 12, 4, 14,
                new RuneSnapshot("8000", "8100", [8005, 9111], [5008, 5008, 5001]), [item, 1001, 0, null], null)],
            name == "a" ? [new PurchaseTimelineEvent(1000, 1, "ITEM_PURCHASED", 3031, null, false)] : [], name != "b");
        try
        {
            var fixtures = new[]
            {
                Fixture("a", "16.1", champion, "MIDDLE", 420, true, 3031),
                Fixture("b", "16.1", champion, "MIDDLE", 420, false, 3031),
                Fixture("c", "16.1", champion, "MIDDLE", 420, true, 3089),
                Fixture("expired", "16.1", champion, "MIDDLE", 420, false, 9999, true),
                Fixture("patch", "16.2", champion, "MIDDLE", 420, false, 2001),
                Fixture("champion", "16.1", champion + 1, "MIDDLE", 420, false, 2002),
                Fixture("role", "16.1", champion, "TOP", 420, false, 2003),
                Fixture("queue", "16.1", champion, "MIDDLE", 440, false, 2004)
            };
            foreach (var fixture in fixtures)
            {
                var result = await repository.SaveAsync(fixture, token);
                Assert.Equal(fixture.Timeline.Count + 2, result.Written);
                Assert.Equal(0, result.Failed);
            }

            async Task<(List<HistoricalBuildRecord> Records, int Pages)> Read(string patch, int champ, string role, int queue, int expected)
            {
                // GSI reads are eventually consistent; retry the entire traversal, never mixing attempts.
                for (var attempt = 0; attempt < 10; attempt++)
                {
                    var records = new List<HistoricalBuildRecord>();
                    string? cursor = null;
                    var pages = 0;
                    do
                    {
                        var page = await source.QueryAsync(new HistoricalBuildQuery(patch, champ, role, queue, 3, 1, cursor, HistoricalBuildView.Summary), token);
                        Assert.Equal("dynamodb-gsi", page.Source);
                        Assert.True(page.IsEventuallyConsistent);
                        records.AddRange(page.Records);
                        cursor = page.NextCursor;
                        Assert.True(++pages <= 12, "Pagination did not terminate.");
                    } while (cursor is not null);
                    if (records.Count == expected) return (records, pages);
                    await Task.Delay(200 * (attempt + 1), token);
                }
                throw new Xunit.Sdk.XunitException("Expected synthetic records did not become visible in the GSI.");
            }

            var main = await Read("16.1", champion, "MIDDLE", 420, 3);
            Assert.True(main.Pages >= 3);
            Assert.Equal(3, main.Records.Select(x => x.MatchId).Distinct().Count());
            Assert.DoesNotContain(main.Records, x => x.MatchId.EndsWith("expired", StringComparison.Ordinal));
            var report = BuildStatisticsEngine.Aggregate(main.Records.Select(x => new BuildObservation(x.Patch, x.ChampionId, x.Role,
                x.QueueId, x.Win, x.FinalItemIds, x.Runes, x.SummonerSpell1Id, x.SummonerSpell2Id, x.PurchaseSequence)),
                new BuildStatisticsQuery("16.1", champion, "middle", 420), new BuildStatisticsOptions(3));
            Assert.Equal(3, report.SampleSize);
            Assert.Equal(2, report.Wins);
            Assert.Equal(2d / 3, report.WinRate, 10);
            Assert.True(report.MeetsMinimumSample);
            Assert.Equal(0.2076596008020477, report.WilsonLower95, 10);
            Assert.Equal(0.9385080552796037, report.WilsonUpper95, 10);
            Assert.Equal(3, report.ItemFrequency[1001]);
            Assert.Equal(2, report.ItemFrequency[3031]);
            Assert.Equal(1, report.ItemFrequency[3089]);
            Assert.Equal(3, report.ItemFrequency.Count);
            Assert.Equal(3, report.RuneCombinationFrequency["8000/8100/8005,9111"]);
            Assert.Equal(3, report.SummonerSpellFrequency["4/14"]);
            Assert.Equal(2, main.Records.Count(x => x.TimelineComplete));
            Assert.Single(main.Records, x => !x.TimelineComplete);
            Assert.Single(main.Records, x => x.PurchaseSequence is not null);
            var apiOptions = new BuildApiOptions();
            var service = new HistoricalBuildQueryService(source, new ConfiguredBuildPatchVersionProvider(apiOptions), null!, apiOptions);
            var response = await service.QueryAsync(champion, "16.1", "MIDDLE", 420, 3, 50, null, HistoricalBuildView.Summary, token);
            Assert.Equal(3, response.Coverage.RecordsReturned);
            Assert.Equal(2, response.Coverage.CompleteTimelines);
            Assert.Equal(1, response.Coverage.PartialTimelines);
            Assert.True(response.Coverage.MeetsMinimumSample);
            Assert.False(response.Coverage.IsSampleLimited);
            foreach (var dimension in new[] { ("16.2", champion, "MIDDLE", 420, 2001), ("16.1", champion + 1, "MIDDLE", 420, 2002),
                         ("16.1", champion, "TOP", 420, 2003), ("16.1", champion, "MIDDLE", 440, 2004) })
            {
                var segment = await Read(dimension.Item1, dimension.Item2, dimension.Item3, dimension.Item4, 1);
                var record = Assert.Single(segment.Records);
                Assert.Contains(dimension.Item5, record.FinalItemIds);
                Assert.False(record.Win);
            }
            var missing = await Read("16.3", champion, "MIDDLE", 420, 0);
            Assert.Empty(missing.Records);
        }
        finally
        {
            try { if (File.Exists(scenario.ManifestPath)) await scenario.CleanupAsync(CancellationToken.None); }
            finally { if (output != null) scenario.WriteSummary(output); }
        }
    }


}

public sealed class BuildAggregationHarnessTests
{
    public static bool LocalEnabled => Uri.TryCreate(Environment.GetEnvironmentVariable("DYNAMODB_LOCAL_ENDPOINT"), UriKind.Absolute, out var uri)
        && uri.Scheme == "http" && System.Net.IPAddress.TryParse(uri.Host, out var address) && System.Net.IPAddress.IsLoopback(address);

    [Fact(Skip = "Requires explicit DynamoDB Local loopback endpoint.", SkipUnless = nameof(LocalEnabled))]
    public async Task KnownAggregatesSegmentsExpiryAndPagination()
    {
        using var connection = HarnessConnection.CreateLocal(Environment.GetEnvironmentVariable("DYNAMODB_LOCAL_ENDPOINT")!);
        var client = connection.Client;
        var table = $"build-aggregate-{Guid.NewGuid():N}";
        var token = TestContext.Current.CancellationToken;
        await client.CreateTableAsync(new CreateTableRequest
        {
            TableName = table,
            BillingMode = BillingMode.PAY_PER_REQUEST,
            AttributeDefinitions = [new("pk", ScalarAttributeType.S), new("sk", ScalarAttributeType.S), new("gsi1pk", ScalarAttributeType.S), new("gsi1sk", ScalarAttributeType.S)],
            KeySchema = [new("pk", KeyType.HASH), new("sk", KeyType.RANGE)],
            GlobalSecondaryIndexes = [new GlobalSecondaryIndex { IndexName = "by-build-dimension", KeySchema = [new("gsi1pk", KeyType.HASH), new("gsi1sk", KeyType.RANGE)], Projection = new Projection { ProjectionType = ProjectionType.ALL } }]
        }, token);
        try
        {
            for (var attempt = 0; ; attempt++)
            {
                if ((await client.DescribeTableAsync(table, token)).Table.TableStatus == TableStatus.ACTIVE) break;
                if (attempt >= 40) throw new TimeoutException("DynamoDB Local table did not become active.");
                await Task.Delay(100, token);
            }
            await BuildAggregationHarness.RunAsync(client, table, Path.Combine(Path.GetTempPath(), "build-intel-harness-manifests"), token);
        }
        finally { await client.DeleteTableAsync(table, CancellationToken.None); }
    }
}
