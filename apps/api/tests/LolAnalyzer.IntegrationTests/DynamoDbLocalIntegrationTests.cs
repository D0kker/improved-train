using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using Amazon;
using LolAnalyzer.Application.Builds;
using LolAnalyzer.Application.Riot;
using LolAnalyzer.Infrastructure.Builds;
using Xunit;

namespace LolAnalyzer.IntegrationTests;

public sealed class DynamoDbLocalIntegrationTests
{
    public static bool IsDynamoDbLocalEnabled => Uri.TryCreate(Environment.GetEnvironmentVariable("DYNAMODB_LOCAL_ENDPOINT"), UriKind.Absolute, out var endpoint)
        && endpoint.Host is "127.0.0.1" or "localhost";

    [Fact(Skip = "Opt-in: scripts/test-dynamodb-local.sh starts the pinned official local image.", SkipUnless = nameof(IsDynamoDbLocalEnabled))]
    public async Task OfficialLocalValidatesSchemaConditionalWritesPaginationAndSerialization()
    {
        var endpoint = new Uri(Environment.GetEnvironmentVariable("DYNAMODB_LOCAL_ENDPOINT")!);
        var tableName = $"build-intel-test-{Environment.ProcessId}";
        using var client = BuildRuntimeClient.Create(new BuildRuntimeOptions
        {
            Mode = BuildRuntimeMode.Local,
            LocalEndpoint = endpoint.AbsoluteUri
        }, tableName, development: true);
        try
        {
            await client.CreateTableAsync(new CreateTableRequest
            {
                TableName = tableName,
                BillingMode = BillingMode.PAY_PER_REQUEST,
                AttributeDefinitions =
                [
                    new AttributeDefinition("pk", ScalarAttributeType.S),
                    new AttributeDefinition("sk", ScalarAttributeType.S),
                    new AttributeDefinition("gsi1pk", ScalarAttributeType.S),
                    new AttributeDefinition("gsi1sk", ScalarAttributeType.S)
                ],
                KeySchema = [new KeySchemaElement("pk", KeyType.HASH), new KeySchemaElement("sk", KeyType.RANGE)],
                GlobalSecondaryIndexes =
                [
                    new GlobalSecondaryIndex
                    {
                        IndexName = "by-build-dimension",
                        KeySchema = [new KeySchemaElement("gsi1pk", KeyType.HASH), new KeySchemaElement("gsi1sk", KeyType.RANGE)],
                        Projection = new Projection { ProjectionType = ProjectionType.ALL }
                    }
                ]
            }, TestContext.Current.CancellationToken);
            await WaitForActiveAsync(client, tableName, TestContext.Current.CancellationToken);

            var repository = new DynamoDbBuildRepository(new AmazonDynamoDbStore(client), new DynamoDbBuildRepositoryOptions
            {
                Enabled = true,
                RetentionDays = 30,
                TableName = tableName,
                MaxAttempts = 3
            });
            var snapshot = CreateSnapshot("LOCAL-MATCH", complete: true);
            var first = await repository.SaveAsync(snapshot, TestContext.Current.CancellationToken);
            var duplicate = await repository.SaveAsync(snapshot, TestContext.Current.CancellationToken);
            var page = await repository.QueryByDimensionAsync("16.1", 1, "MIDDLE", 420, 1, null, TestContext.Current.CancellationToken);

            Assert.Equal(2, first.Written);
            Assert.Equal(2, duplicate.AlreadyPresent);
            Assert.Single(page.Items);
            Assert.NotNull(page.Items[0].FinalItemIds);
            Assert.Equal("16.1.1", page.Items[0].GameVersion);
            var manifestDirectory = Path.Combine(Path.GetTempPath(), "build-intel-harness-manifests");
            using var scenario = new BuildHarnessScenario(client, tableName, manifestDirectory);
            await scenario.RunAsync(TestContext.Current.CancellationToken);
            await BuildReferenceBenchmark.RunAsync(client, tableName, manifestDirectory, _ => { }, TestContext.Current.CancellationToken, false);
            using var runtime = new BuildHarnessScenario(client, tableName, manifestDirectory);
            using var cleaner = HarnessConnection.CreateLocal(endpoint.AbsoluteUri);
            var token = TestContext.Current.CancellationToken;
            var localTable = (await client.DescribeTableAsync(tableName, token)).Table;
            await runtime.RunRuntimeAsync(() => true, localTable.TableArn, token);
            Assert.True(File.Exists(runtime.ManifestPath));
            await BuildHarnessScenario.CleanupRuntimeAsync(cleaner.Client, runtime.ManifestPath, tableName, token);
            Assert.False(File.Exists(runtime.ManifestPath));
        }
        finally
        {
            try { await client.DeleteTableAsync(tableName, TestContext.Current.CancellationToken); } catch (ResourceNotFoundException) { }
        }
    }

    private static async Task WaitForActiveAsync(AmazonDynamoDBClient client, string tableName, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 40; attempt++)
        {
            var status = (await client.DescribeTableAsync(tableName, cancellationToken)).Table.TableStatus;
            if (status == TableStatus.ACTIVE) return;
            await Task.Delay(100, cancellationToken);
        }
        throw new TimeoutException("DynamoDB Local table did not become active.");
    }

    private static MatchBuildSnapshot CreateSnapshot(string matchId, bool complete) =>
        MatchBuildNormalizer.Normalize(new RiotMatchData(matchId, 420, null, null, DateTimeOffset.UtcNow, 1800, "16.1.1", "{}",
            [new RiotMatchParticipantData("local-puuid", "synthetic", "LAN", 100, 1, 1, "Annie", "MIDDLE", null, 1, 0, 2, true, 100, 200, 3, 50, 4, 14, null, [1001, 0, null, 0, 0, 0, 3363], null)]),
            "la1", complete ? "{\"info\":{\"frames\":[{\"events\":[]}]}}" : null);
}
