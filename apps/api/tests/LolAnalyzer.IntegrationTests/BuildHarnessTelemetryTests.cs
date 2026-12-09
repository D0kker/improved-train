using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using Amazon.Runtime;
using Xunit;

namespace LolAnalyzer.IntegrationTests;

public sealed class BuildHarnessTelemetryTests
{
    private sealed class FakeClient() : AmazonDynamoDBClient(new BasicAWSCredentials("test", "test"), new AmazonDynamoDBConfig { ServiceURL = "http://localhost:1" })
    {
        public Exception? Failure { get; set; }
        public ConsumedCapacity? Capacity { get; set; }
        public int Deletes { get; private set; }
        public override Task<PutItemResponse> PutItemAsync(PutItemRequest request, CancellationToken cancellationToken = default)
        {
            Assert.Equal(ReturnConsumedCapacity.INDEXES, request.ReturnConsumedCapacity);
            if (Failure != null) return Task.FromException<PutItemResponse>(Failure);
            return Task.FromResult(new PutItemResponse { ConsumedCapacity = Capacity });
        }
        public override Task<QueryResponse> QueryAsync(QueryRequest request, CancellationToken cancellationToken = default)
        {
            Assert.Equal(ReturnConsumedCapacity.INDEXES, request.ReturnConsumedCapacity);
            if (Failure != null) return Task.FromException<QueryResponse>(Failure);
            return Task.FromResult(new QueryResponse { ConsumedCapacity = Capacity });
        }
        public override Task<DeleteItemResponse> DeleteItemAsync(DeleteItemRequest request, CancellationToken cancellationToken = default)
        {
            Deletes++;
            Assert.Equal(ReturnConsumedCapacity.INDEXES, request.ReturnConsumedCapacity);
            if (Failure != null) return Task.FromException<DeleteItemResponse>(Failure);
            return Task.FromResult(new DeleteItemResponse { ConsumedCapacity = Capacity });
        }
        public override Task<GetItemResponse> GetItemAsync(GetItemRequest request, CancellationToken cancellationToken = default)
        {
            Assert.Equal(ReturnConsumedCapacity.INDEXES, request.ReturnConsumedCapacity);
            return Task.FromResult(new GetItemResponse { ConsumedCapacity = Capacity });
        }
    }

    private static PutItemRequest Put(BuildHarnessScenario scenario, int id = 1) => new()
    {
        Item = new() { ["pk"] = new() { S = $"MATCH#la1#QA-{scenario.RunId}-{id}" }, ["sk"] = new() { S = "META#build-v1" } }
    };

    [Fact]
    public async Task RecordsBreakdownOutcomesAndCleanupWithoutDoubleCounting()
    {
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        using var client = new FakeClient();
        using var scenario = new BuildHarnessScenario(client, "table", dir) { Phase = "benchmark" };
        try
        {
            client.Capacity = new ConsumedCapacity { CapacityUnits = 5, WriteCapacityUnits = 5, Table = new Capacity { CapacityUnits = 2, WriteCapacityUnits = 2 }, GlobalSecondaryIndexes = new() { ["gsi"] = new Capacity { CapacityUnits = 3, WriteCapacityUnits = 3 } } };
            await scenario.Store.PutItemAsync(Put(scenario), TestContext.Current.CancellationToken);
            var measurement = Assert.Single(scenario.Measurements);
            Assert.Equal("benchmark", measurement.Phase);
            Assert.Equal("success", measurement.Outcome);
            Assert.Equal(5, measurement.Total!.Write);
            Assert.Equal(2, measurement.Table!.Write);
            Assert.Equal(3, measurement.GlobalIndexes!["gsi"].Write);
            Assert.Null(measurement.Table.Read);
            Assert.True(measurement.Milliseconds >= 0);
            client.Capacity = null;
            await scenario.Store.QueryAsync(new QueryRequest(), TestContext.Current.CancellationToken);
            Assert.Null(Assert.Single(scenario.Measurements, x => x.Operation == "Query").Total);
            client.Failure = new ConditionalCheckFailedException("conditional");
            await Assert.ThrowsAsync<ConditionalCheckFailedException>(() => scenario.Store.PutItemAsync(Put(scenario), TestContext.Current.CancellationToken));
            client.Failure = new ProvisionedThroughputExceededException("throttle");
            await Assert.ThrowsAsync<ProvisionedThroughputExceededException>(() => scenario.Store.QueryAsync(new QueryRequest(), TestContext.Current.CancellationToken));
            Assert.Contains(scenario.Measurements, x => x.Outcome == "conditional" && x.Total == null);
            Assert.Contains(scenario.Measurements, x => x.Outcome == "throttling" && x.Total == null);
            client.Failure = null;
            await scenario.CleanupAsync(TestContext.Current.CancellationToken);
            Assert.False(File.Exists(scenario.ManifestPath));
            Assert.Equal(2, scenario.Measurements.Count(x => x.Phase == "cleanup"));
            Assert.Equal(1, client.Deletes);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task CleanupFailureAndConvergenceFailurePreserveManifest()
    {
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        using var client = new FakeClient();
        using var scenario = new BuildHarnessScenario(client, "table", dir);
        try
        {
            await scenario.Store.PutItemAsync(Put(scenario), TestContext.Current.CancellationToken);
            client.Failure = new InvalidOperationException("delete failure");
            await Assert.ThrowsAsync<InvalidOperationException>(() => scenario.CleanupAsync(TestContext.Current.CancellationToken));
            Assert.True(File.Exists(scenario.ManifestPath));
            Assert.Contains(scenario.Measurements, x => x.Phase == "cleanup" && x.Outcome == "failure");
            client.Failure = null;
            scenario.BeforeManifestDelete = _ => Task.FromException(new InvalidOperationException("convergence"));
            await Assert.ThrowsAsync<InvalidOperationException>(() => scenario.CleanupAsync(TestContext.Current.CancellationToken));
            Assert.True(File.Exists(scenario.ManifestPath));
            scenario.BeforeManifestDelete = null;
            await scenario.CleanupAsync(TestContext.Current.CancellationToken);
            Assert.False(File.Exists(scenario.ManifestPath));
        }
        finally { Directory.Delete(dir, true); }
    }
    [Fact]
    public async Task Supports150KeysAndRejectsOverflowBeforeWrite()
    {
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        using var client = new FakeClient();
        using var scenario = new BuildHarnessScenario(client, "table", dir);
        try
        {
            for (var i = 0; i < 150; i++)
                await scenario.Store.PutItemAsync(Put(scenario, i), TestContext.Current.CancellationToken);
            await Assert.ThrowsAsync<InvalidOperationException>(() => scenario.Store.PutItemAsync(Put(scenario, 150), TestContext.Current.CancellationToken));
            await scenario.CleanupAsync(TestContext.Current.CancellationToken);
            Assert.Equal(150, client.Deletes);
            Assert.Equal(300, scenario.Measurements.Count(x => x.Phase == "cleanup"));
            Assert.False(File.Exists(scenario.ManifestPath));
        }
        finally { Directory.Delete(dir, true); }
    }

}
