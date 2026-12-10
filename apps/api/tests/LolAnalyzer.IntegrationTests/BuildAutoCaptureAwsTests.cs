using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using LolAnalyzer.Api;
using LolAnalyzer.Application.Builds;
using LolAnalyzer.Application.Riot;
using LolAnalyzer.Infrastructure.Builds;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Xunit;

namespace LolAnalyzer.IntegrationTests;

public sealed class BuildAutoCaptureAwsTests(ITestOutputHelper output)
{
    public static bool IsAwsOptIn => Environment.GetEnvironmentVariable("BUILD_INTEL_AUTO_CAPTURE_AWS_OPT_IN") == "true";
    public static bool IsPostgresOptIn => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BUILD_INTEL_POSTGRES_TEST_CONNECTION"));

    [Fact(Skip = "Opt-in local PostgreSQL only; set BUILD_INTEL_POSTGRES_TEST_CONNECTION.", SkipUnless = nameof(IsPostgresOptIn))]
    public async Task SyntheticDetailEndpointCapturesThroughPostgreSqlBackgroundWorker()
    {
        var connectionString = Environment.GetEnvironmentVariable("BUILD_INTEL_POSTGRES_TEST_CONNECTION")!;
        if (!new NpgsqlConnectionStringBuilder(connectionString).Database!.EndsWith("_test", StringComparison.Ordinal))
            throw new InvalidOperationException("PostgreSQL tests require a dedicated database ending in _test.");
        var passwordFile = Environment.GetEnvironmentVariable("BUILD_INTEL_POSTGRES_TEST_PASSWORD_FILE");
        if (!string.IsNullOrWhiteSpace(passwordFile))
            connectionString = new NpgsqlConnectionStringBuilder(connectionString) { Password = File.ReadAllText(passwordFile).Trim() }.ConnectionString;
        var options = new PostgreSqlBuildOptions { ConnectionString = connectionString, RetentionDays = 30 };
        await using var dataSource = PostgreSqlBuildRuntime.CreateDataSource(options);
        var token = TestContext.Current.CancellationToken;
        await new PostgreSqlBuildMigrationService(dataSource).InitializeAsync(token);
        var repository = new PostgreSqlBuildRepository(dataSource, options);
        var run = Guid.NewGuid().ToString("N");
        var directory = Path.Combine(Path.GetTempPath(), "capture-postgres-endpoint-" + run);
        var riot = new SyntheticRiot(run);
        await using var factory = new AutoCaptureFactory(riot, repository, directory);
        try
        {
            using var http = factory.CreateClient();
            using var response = await http.GetAsync($"/api/v1/matches/{riot.MatchId}?platformRegion=LA1", token);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            MatchBuildSnapshot? snapshot = null;
            for (var attempt = 0; attempt < 120; attempt++)
            {
                snapshot = await repository.GetSnapshotAsync("la1", riot.MatchId, token);
                if (snapshot is { IsDetailComplete: true, IsTimelineComplete: true }) break;
                await Task.Delay(250, token);
            }
            Assert.NotNull(snapshot);
            Assert.Equal(10, snapshot.Participants.Count);
            Assert.Equal(100, snapshot.Timeline.Count);
            Assert.Single(snapshot.SupplementalTimeline);
            Assert.Equal(10, snapshot.ParticipantFrames.Count);
            Assert.All(snapshot.Participants, participant =>
            {
                Assert.Equal(7, participant.ItemIds?.Count);
                Assert.Equal(8005, participant.Runes?.Keystone);
                Assert.Equal(4, participant.TeammatePuuids.Count);
                Assert.Equal(5, participant.OpponentPuuids.Count);
                Assert.NotNull(participant.LaneOpponentPuuid);
            });
            Assert.Equal(4, snapshot.Teams[0].Objectives["dragon"].Kills);

            foreach (var participant in snapshot.Participants)
            {
                using var repeated = await http.GetAsync($"/api/v1/matches/{riot.MatchId}?ownerPuuid={participant.Puuid}&platformRegion=LA1", token);
                Assert.Equal(HttpStatusCode.OK, repeated.StatusCode);
            }
            Assert.Equal(1, riot.TimelineCalls);
            await using var countConnection = await dataSource.OpenConnectionAsync(token);
            await using var count = new NpgsqlCommand("SELECT (SELECT count(*) FROM build_intelligence.matches WHERE match_id=@m), (SELECT count(*) FROM build_intelligence.participants WHERE match_id=@m), (SELECT count(*) FROM build_intelligence.timeline_events WHERE match_id=@m)", countConnection);
            count.Parameters.AddWithValue("m", riot.MatchId);
            await using var reader = await count.ExecuteReaderAsync(token);
            Assert.True(await reader.ReadAsync(token));
            Assert.Equal(1L, reader.GetInt64(0));
            Assert.Equal(10L, reader.GetInt64(1));
            Assert.Equal(101L, reader.GetInt64(2));
            output.WriteLine($"POSTGRES syntheticMatch={riot.MatchId}; participants=10; itemEvents=100; otherTimelineEvents=1; deduplicated=true");
        }
        finally
        {
            await factory.DisposeAsync();
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    [Fact(Skip = "Explicit automatic capture AWS Development opt-in required.", SkipUnless = nameof(IsAwsOptIn))]
    public async Task SyntheticDetailEndpointPersistsInBackgroundAndCleansOnlyItsOwnKeys()
    {
        const string table = "improved-train-builds-dev";
        var manifestDirectory = Environment.GetEnvironmentVariable("BUILD_INTEL_MANIFEST_DIRECTORY");
        Assert.NotNull(manifestDirectory);
        Assert.True(Path.IsPathFullyQualified(manifestDirectory));
        Assert.Equal(table, Environment.GetEnvironmentVariable("BUILD_INTEL_AWS_TABLE"));
        Assert.Equal(HarnessConnection.AccountId, Environment.GetEnvironmentVariable("BUILD_INTEL_AWS_ACCOUNT"));
        Assert.Equal(HarnessConnection.Region, Environment.GetEnvironmentVariable("BUILD_INTEL_AWS_REGION"));
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(3));
        var token = timeout.Token;
        using var connection = await HarnessConnection.CreateAwsAsync(HarnessConnection.Profile,
            Environment.GetEnvironmentVariable("BUILD_INTEL_AWS_ROLE") ?? "", token);
        Directory.CreateDirectory(manifestDirectory!);
        var recovery = Environment.GetEnvironmentVariable("BUILD_INTEL_AUTO_CAPTURE_CLEANUP_MANIFEST");
        if (!string.IsNullOrWhiteSpace(recovery))
        {
            Assert.Equal(Path.GetFullPath(manifestDirectory!), Path.GetDirectoryName(Path.GetFullPath(recovery)));
            using var document = JsonDocument.Parse(await File.ReadAllTextAsync(recovery, token));
            Assert.Equal(table, document.RootElement.GetProperty("Table").GetString());
            var recoveryRun = document.RootElement.GetProperty("Run").GetString()!;
            Assert.True(Guid.TryParseExact(recoveryRun, "N", out _));
            using var recoveryStore = new ManifestStore(connection.Client, table, recoveryRun, recovery);
            recoveryStore.RestoreManifest(document.RootElement);
            await recoveryStore.CleanupAsync(token);
            var recoveryQueue = Path.Combine(manifestDirectory!, "queue-" + recoveryRun);
            if (Directory.Exists(recoveryQueue)) Directory.Delete(recoveryQueue, true);
            output.WriteLine("AUTO_CAPTURE recovery cleanup verified for every owned key.");
            return;
        }
        var run = Guid.NewGuid().ToString("N");
        Assert.Empty(Directory.EnumerateFiles(manifestDirectory!, "auto-capture-*.json"));
        var manifestPath = Path.Combine(manifestDirectory!, $"auto-capture-{run}.json");
        var queueDirectory = Path.Combine(manifestDirectory!, $"queue-{run}");
        var riot = new SyntheticRiot(run);
        using var store = new ManifestStore(connection.Client, table, run, manifestPath);
        var repository = new DynamoDbBuildRepository(store, new DynamoDbBuildRepositoryOptions
        {
            Enabled = true,
            TableName = table,
            RetentionDays = 30,
            DailyQuotaEnabled = true,
            DailyQuotaNamespace = "qa-" + run,
            EnablePuuidIndex = true
        });
        await using var factory = new AutoCaptureFactory(riot, repository, queueDirectory);
        try
        {
            using var http = factory.CreateClient();
            var timer = Stopwatch.StartNew();
            using var response = await http.GetAsync($"/api/v1/matches/{riot.MatchId}?platformRegion=LA1", token);
            var responseMilliseconds = timer.Elapsed.TotalMilliseconds;
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            MatchBuildSnapshot? snapshot = null;
            for (var attempt = 0; attempt < 180; attempt++)
            {
                snapshot = await repository.GetSnapshotAsync("LA1", riot.MatchId, token);
                if (snapshot is { IsDetailComplete: true, IsTimelineComplete: true }) break;
                await Task.Delay(500, token);
            }
            Assert.NotNull(snapshot);
            Assert.True(snapshot.IsDetailComplete);
            Assert.True(snapshot.IsTimelineComplete);
            Assert.Equal(10, snapshot.Participants.Count);
            Assert.Equal(100, snapshot.Timeline.Count);
            Assert.Equal(9876543210L, snapshot.GameId);
            Assert.NotNull(snapshot.CapturedAt);
            Assert.Equal(2, snapshot.Teams.Count);
            Assert.Equal(4, snapshot.Teams[0].Objectives["dragon"].Kills);
            Assert.Single(snapshot.SupplementalTimeline);
            Assert.Equal(10, snapshot.ParticipantFrames.Count);
            Assert.All(snapshot.Participants, participant =>
            {
                Assert.Equal(7, participant.ItemIds!.Count);
                Assert.NotNull(participant.Runes);
                Assert.Equal(8005, participant.Runes.Keystone);
                Assert.Single(participant.Runes.DetailedSelections);
                Assert.Equal("SOLO", participant.OriginalRole);
                Assert.Equal(18, participant.Performance!.ChampionLevel);
                Assert.Equal(12000, participant.Performance.GoldSpent);
                Assert.Null(participant.Performance.TotalHeal);
                Assert.Equal(4, participant.TeammatePuuids.Count);
                Assert.Equal(5, participant.OpponentPuuids.Count);
                Assert.NotNull(participant.LaneOpponentPuuid);
                Assert.Equal(10, snapshot.Timeline.Count(item => item.ParticipantId == participant.ParticipantId));
            });
            var persistenceMilliseconds = timer.Elapsed.TotalMilliseconds;
            output.WriteLine($"AUTO_CAPTURE initialWRU={store.WriteUnits:F1} initialRRU={store.ReadUnits:F1} txCount={store.TransactionCount} txPutCount={store.TransactionPutCount}");
            foreach (var participant in snapshot.Participants)
            {
                using var duplicate = await http.GetAsync($"/api/v1/matches/{riot.MatchId}?ownerPuuid={participant.Puuid}&platformRegion=LA1", token);
                Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);
            }
            Assert.Equal(1, riot.TimelineCalls);
            var rows = await connection.Client.QueryAsync(new QueryRequest
            {
                TableName = table,
                ConsistentRead = true,
                KeyConditionExpression = "pk = :pk",
                ExpressionAttributeValues = new() { [":pk"] = new() { S = "MATCH#" + riot.MatchId } }
            }, token);
            Assert.Equal(122, rows.Items.Count);
            output.WriteLine($"AUTO_CAPTURE responseMilliseconds={responseMilliseconds:F1} persistenceMilliseconds={persistenceMilliseconds:F1} baselineF5aMilliseconds=14358.1 rows={rows.Items.Count}");
            output.WriteLine($"AUTO_CAPTURE observedWRU={store.WriteUnits:F1} observedRRU={store.ReadUnits:F1} estimatedMatchTableAndGsiBytes={rows.Items.Sum(DynamoDbSizeEstimate.StorageBytes) + rows.Items.Where(item => item.ContainsKey("gsi1pk")).Sum(DynamoDbSizeEstimate.StorageBytes)} txCount={store.TransactionCount} txPutCount={store.TransactionPutCount}");
            var deletion = await repository.DeleteByPuuidAsync(snapshot.Participants[0].Puuid, token);
            Assert.True(deletion.Verified);
            Assert.Equal(1, deletion.MatchesDeleted);
            Assert.Null(await repository.GetSnapshotAsync("LA1", riot.MatchId, token));
            output.WriteLine($"AUTO_CAPTURE deletionVerified={deletion.Verified} deletedRecords={deletion.RecordsDeleted}");
        }
        finally
        {
            await factory.DisposeAsync();
            await store.CleanupAsync(CancellationToken.None);
            if (Directory.Exists(queueDirectory)) Directory.Delete(queueDirectory, true);
        }
        Assert.False(File.Exists(manifestPath));
        output.WriteLine("AUTO_CAPTURE cleanup verified: every manifest key absent by consistent reads; isolated quota namespace only.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DirectDetailCapturesTenParticipantsWithConcurrentOwnersAndRecoversTimeline(bool partialTimeline)
    {
        var run = Guid.NewGuid().ToString("N");
        var directory = Path.Combine(Path.GetTempPath(), "capture-endpoint-" + run);
        var riot = new SyntheticRiot(run) { FirstTimelineUnavailable = partialTimeline };
        var repository = new MemoryRepository();
        await using var factory = new AutoCaptureFactory(riot, repository, directory);
        try
        {
            using var http = factory.CreateClient();
            using var direct = await http.GetAsync($"/api/v1/matches/{riot.MatchId}?platformRegion=LA1", TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, direct.StatusCode);
            var requests = await Task.WhenAll(Enumerable.Range(1, 10).Select(index => http.GetAsync(
                $"/api/v1/matches/{riot.MatchId}?ownerPuuid=synthetic-{run}-{index}&platformRegion=LA1", TestContext.Current.CancellationToken)));
            foreach (var response in requests) { Assert.Equal(HttpStatusCode.OK, response.StatusCode); response.Dispose(); }
            MatchBuildSnapshot? snapshot = null;
            for (var attempt = 0; attempt < 100; attempt++)
            {
                snapshot = await repository.GetSnapshotAsync("LA1", riot.MatchId, TestContext.Current.CancellationToken);
                if (snapshot is { IsTimelineComplete: true }) break;
                await Task.Delay(100, TestContext.Current.CancellationToken);
            }
            Assert.NotNull(snapshot);
            Assert.True(snapshot.IsDetailComplete);
            Assert.True(snapshot.IsTimelineComplete);
            Assert.Equal(10, snapshot.Participants.Count);
            Assert.Equal(100, snapshot.Timeline.Count);
            Assert.Equal(9876543210L, snapshot.GameId);
            Assert.NotNull(snapshot.CapturedAt);
            Assert.Equal(2, snapshot.Teams.Count);
            Assert.Equal(4, snapshot.Teams[0].Objectives["dragon"].Kills);
            Assert.Single(snapshot.SupplementalTimeline);
            Assert.Equal(10, snapshot.ParticipantFrames.Count);
            Assert.Equal(partialTimeline ? 2 : 1, riot.TimelineCalls);
            Assert.All(snapshot.Participants, participant =>
            {
                Assert.Equal(7, participant.ItemIds!.Count);
                Assert.NotNull(participant.Runes);
                Assert.Equal(8005, participant.Runes.Keystone);
                Assert.Single(participant.Runes.DetailedSelections);
                Assert.Equal("SOLO", participant.OriginalRole);
                Assert.Equal(18, participant.Performance!.ChampionLevel);
                Assert.Equal(12000, participant.Performance.GoldSpent);
                Assert.Null(participant.Performance.TotalHeal);
                Assert.Equal(4, participant.TeammatePuuids.Count);
                Assert.Equal(5, participant.OpponentPuuids.Count);
                Assert.NotNull(participant.LaneOpponentPuuid);
            });
            Assert.Equal(1, repository.MatchCount);
        }
        finally
        {
            await factory.DisposeAsync();
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    [Fact]
    public async Task RecentMatchesNeverEnqueueHistoricalCapture()
    {
        var run = Guid.NewGuid().ToString("N");
        var directory = Path.Combine(Path.GetTempPath(), "capture-recent-" + run);
        var riot = new SyntheticRiot(run);
        var repository = new MemoryRepository();
        await using var factory = new AutoCaptureFactory(riot, repository, directory);
        try
        {
            using var http = factory.CreateClient();
            using var response = await http.GetAsync($"/api/v1/players/synthetic-{run}-1/matches?platformRegion=LA1", TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(0, repository.MatchCount);
            Assert.Equal(0, riot.TimelineCalls);
            Assert.Empty(Directory.GetFiles(directory, "*.json"));
        }
        finally
        {
            await factory.DisposeAsync();
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    [Fact]
    public async Task UnavailableHistoricalStorageDoesNotBreakDetailAndRetainsDurableWork()
    {
        var run = Guid.NewGuid().ToString("N");
        var directory = Path.Combine(Path.GetTempPath(), "capture-outage-" + run);
        var repository = new MemoryRepository { Unavailable = true };
        await using var factory = new AutoCaptureFactory(new SyntheticRiot(run), repository, directory);
        try
        {
            using var http = factory.CreateClient();
            using var response = await http.GetAsync($"/api/v1/matches/QA-{run}-auto?platformRegion=LA1", TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Single(Directory.GetFiles(directory, "*.json"));
        }
        finally
        {
            await factory.DisposeAsync();
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    private sealed class MemoryRepository : IBuildSnapshotRepository
    {
        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, MatchBuildSnapshot> matches = new();
        public int MatchCount => matches.Count;
        public bool Unavailable { get; set; }
        public Task<BuildPersistenceResult> SaveAsync(MatchBuildSnapshot snapshot, CancellationToken token)
        {
            if (Unavailable) throw new InvalidOperationException("Synthetic storage outage.");
            matches[snapshot.MatchId] = snapshot;
            return Task.FromResult(new BuildPersistenceResult(snapshot.Participants.Count + snapshot.Timeline.Count + 1, 0));
        }
        public Task<MatchBuildSnapshot?> GetSnapshotAsync(string region, string id, CancellationToken token) =>
            Unavailable ? Task.FromException<MatchBuildSnapshot?>(new InvalidOperationException("Synthetic storage outage."))
                : Task.FromResult(matches.TryGetValue(id, out var snapshot) ? snapshot : null);
        public Task<BuildCompletionStatus?> GetCompletionStatusAsync(string region, string id, CancellationToken token) =>
            Unavailable ? Task.FromException<BuildCompletionStatus?>(new InvalidOperationException("Synthetic storage outage."))
                : Task.FromResult(matches.TryGetValue(id, out var snapshot)
                ? new BuildCompletionStatus(snapshot.IsDetailComplete, snapshot.IsTimelineComplete) : null);
    }

    private sealed class AutoCaptureFactory(IRiotApiClient riot, IBuildSnapshotRepository repository, string directory) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["BuildIntelligence:AutoCapture:Enabled"] = "false",
                ["BuildIntelligence:AutoCapture:SyntheticDataOnly"] = "true",
                ["BuildIntelligence:AutoCapture:Directory"] = directory
            }));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IRiotApiClient>();
                services.AddSingleton(riot);
                services.RemoveAll<IBuildSnapshotRepository>();
                services.AddSingleton(repository);
                services.AddSingleton(new BuildCaptureQueueOptions
                {
                    Enabled = true,
                    SyntheticDataOnly = true,
                    Directory = directory,
                    RetrySeconds = 1
                });
                services.AddSingleton<DurableBuildCaptureQueue>();
                services.AddSingleton<IBuildCaptureDispatcher>(provider => provider.GetRequiredService<DurableBuildCaptureQueue>());
                services.AddHostedService<BuildCaptureWorker>();
            });
        }
    }

    private sealed class SyntheticRiot(string run) : IRiotApiClient
    {
        private static readonly string[] Roles = ["TOP", "JUNGLE", "MIDDLE", "BOTTOM", "UTILITY"];
        private int timelineCalls;
        public int TimelineCalls => timelineCalls;
        public bool FirstTimelineUnavailable { get; set; }
        public string MatchId => $"QA-{run}-auto";
        public Task<RiotAccount?> GetAccountByRiotIdAsync(string gameName, string tagLine, CancellationToken token) => throw new NotSupportedException();
        public Task<IReadOnlyList<string>> GetMatchIdsAsync(string puuid, int start, int count, CancellationToken token) => Task.FromResult<IReadOnlyList<string>>(start == 0 && count > 0 ? [MatchId] : []);
        public Task<RiotMatchData?> GetMatchAsync(string id, CancellationToken token)
        {
            var now = DateTimeOffset.UtcNow;
            var participants = Enumerable.Range(1, 10).Select(index => new RiotMatchParticipantData(
                $"synthetic-{run}-{index}", "Synthetic", "QA", index <= 5 ? 100 : 200, index,
                BuildHarnessScenario.RuntimeChampion(run), "SyntheticChampion", Roles[(index - 1) % 5], Roles[(index - 1) % 5],
                index, 2, 3, index <= 5, 1000, 2000, 20, 100,
                4, 14, new RiotPerksData("8000", "8100", [new RiotPerkSelection("primaryStyle", 8005, 0, 0, 0)], 5008, 5008, 5001),
                [1001, 2003, 3031, 0, 0, 0, 3340])
            {
                Lane = Roles[(index - 1) % 5],
                OriginalRole = "SOLO",
                Performance = new RiotParticipantPerformance
                {
                    ChampionLevel = 18,
                    GoldSpent = 12000,
                    TotalDamageTaken = 9000,
                    Kills = index,
                    Deaths = 2,
                    Assists = 3,
                    Win = index <= 5,
                    GoldEarned = 1000,
                    TotalDamageDealtToChampions = 2000,
                    VisionScore = 20,
                    Cs = 100
                }
            }).ToArray();
            return Task.FromResult<RiotMatchData?>(id == MatchId ? new RiotMatchData(id, 420, now.AddMinutes(-30), now.AddMinutes(-30), now,
                1800, "16.1.1", "{}", participants)
            {
                GameMode = "CLASSIC",
                GameType = "MATCHED_GAME",
                MapId = 11,
                GameId = 9876543210L,
                Teams = [
                    new RiotMatchTeamData(100, true, new Dictionary<string, RiotObjectiveData> { ["dragon"] = new(4, true) }),
                    new RiotMatchTeamData(200, false, new Dictionary<string, RiotObjectiveData> { ["dragon"] = new(0, false) })]
            } : null);
        }
        public Task<string?> GetMatchTimelineAsync(string id, CancellationToken token)
        {
            var call = Interlocked.Increment(ref timelineCalls);
            if (FirstTimelineUnavailable && call == 1) return Task.FromResult<string?>(null);
            var events = Enumerable.Range(0, 100).Select(index => (object)new
            {
                type = "ITEM_PURCHASED",
                timestamp = (index / 2) * 1000L,
                participantId = index % 10 + 1,
                itemId = index % 2 == 0 ? 1001 : 2003
            }).Append(new { type = "SKILL_LEVEL_UP", timestamp = 50000L, participantId = 1, skillSlot = 1 });
            var participantFrames = Enumerable.Range(1, 10).ToDictionary(index => index.ToString(System.Globalization.CultureInfo.InvariantCulture),
                index => new { participantId = index, currentGold = 500, totalGold = 500, xp = 0, level = 1 });
            return Task.FromResult<string?>(JsonSerializer.Serialize(new { info = new { frames = new[] { new { timestamp = 0, events, participantFrames } } } }));
        }
    }

    private sealed class ManifestStore(IAmazonDynamoDB client, string table, string run, string manifestPath) : IDynamoDbStore, IDisposable
    {
        private readonly SemaphoreSlim gate = new(1, 1);
        private readonly HashSet<(string Pk, string Sk)> keys = [];
        public double WriteUnits { get; private set; }
        public int TransactionCount { get; private set; }
        public int TransactionPutCount { get; private set; }
        public double ReadUnits { get; private set; }
        private bool IsOwned(string pk) => pk == $"MATCH#QA-{run}-auto" || pk.StartsWith($"ADMISSION#qa-{run}#", StringComparison.Ordinal)
            || pk.StartsWith($"QUOTA#qa-{run}#", StringComparison.Ordinal) || Enumerable.Range(1, 10).Any(index =>
                pk == "PUUID#" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"synthetic-{run}-{index}"))).ToLowerInvariant());
        private async Task RegisterAsync(Dictionary<string, AttributeValue> item, CancellationToken token)
        {
            Assert.True(IsOwned(item["pk"].S));
            await gate.WaitAsync(token);
            try
            {
                keys.Add((item["pk"].S, item["sk"].S));
                Assert.True(keys.Count <= 140);
                var content = JsonSerializer.Serialize(new { Table = table, Run = run, Keys = keys.Select(key => new { key.Pk, key.Sk }).ToArray() });
                var temporary = manifestPath + ".tmp";
                await File.WriteAllTextAsync(temporary, content, token);
                File.Move(temporary, manifestPath, true);
            }
            finally { gate.Release(); }
        }
        public async Task<PutItemResponse> PutItemAsync(PutItemRequest request, CancellationToken token)
        {
            await RegisterAsync(request.Item, token);
            await Task.Delay(125, token);
            request.ReturnConsumedCapacity = ReturnConsumedCapacity.INDEXES;
            var response = await client.PutItemAsync(request, token);
            WriteUnits += response.ConsumedCapacity?.WriteCapacityUnits ?? response.ConsumedCapacity?.CapacityUnits ?? 0;
            return response;
        }
        public async Task<QueryResponse> QueryAsync(QueryRequest request, CancellationToken token)
        {
            request.ReturnConsumedCapacity = ReturnConsumedCapacity.INDEXES;
            var response = await client.QueryAsync(request, token);
            ReadUnits += response.ConsumedCapacity?.CapacityUnits ?? 0;
            return response;
        }
        public async Task<TransactWriteItemsResponse> TransactWriteItemsAsync(TransactWriteItemsRequest request, CancellationToken token)
        {
            foreach (var item in request.TransactItems)
            {
                if (item.Put is { } put) await RegisterAsync(put.Item, token);
                if (item.Update is { } update) await RegisterAsync(update.Key, token);
                if (item.Delete is { } delete) await RegisterAsync(delete.Key, token);
            }
            await Task.Delay(250, token);
            request.ReturnConsumedCapacity = ReturnConsumedCapacity.INDEXES;
            var response = await client.TransactWriteItemsAsync(request, token);
            TransactionCount++;
            TransactionPutCount += request.TransactItems.Count(item => item.Put is not null);
            WriteUnits += response.ConsumedCapacity?.Sum(capacity => capacity.WriteCapacityUnits ?? 0) ?? 0;
            ReadUnits += response.ConsumedCapacity?.Sum(capacity => capacity.ReadCapacityUnits ?? 0) ?? 0;
            return response;
        }
        public Task<DeleteItemResponse> DeleteItemAsync(DeleteItemRequest request, CancellationToken token) => client.DeleteItemAsync(request, token);
        public void RestoreManifest(JsonElement manifest)
        {
            foreach (var key in manifest.GetProperty("Keys").EnumerateArray())
            {
                var pk = key.GetProperty("Pk").GetString()!;
                var sk = key.GetProperty("Sk").GetString()!;
                Assert.True(IsOwned(pk));
                keys.Add((pk, sk));
            }
            Assert.True(keys.Count <= 140);
        }
        public void Dispose() => gate.Dispose();
        public async Task CleanupAsync(CancellationToken token)
        {
            foreach (var key in keys)
            {
                Assert.True(IsOwned(key.Pk));
                var map = new Dictionary<string, AttributeValue> { ["pk"] = new() { S = key.Pk }, ["sk"] = new() { S = key.Sk } };
                await client.DeleteItemAsync(new DeleteItemRequest { TableName = table, Key = map }, token);
                var response = await client.GetItemAsync(new GetItemRequest { TableName = table, Key = map, ConsistentRead = true }, token);
                Assert.True(response.Item is null or { Count: 0 });
            }
            if (File.Exists(manifestPath)) File.Delete(manifestPath);
        }
    }
}
