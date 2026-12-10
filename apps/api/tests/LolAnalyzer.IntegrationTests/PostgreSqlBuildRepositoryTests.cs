using Xunit;
using LolAnalyzer.Application.Builds;
using LolAnalyzer.Application.Riot;
using LolAnalyzer.Infrastructure.Builds;
using Npgsql;

namespace LolAnalyzer.IntegrationTests;

public sealed class PostgreSqlBuildRepositoryTests
{
    public static bool IsPostgresEnabled => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BUILD_INTEL_POSTGRES_TEST_CONNECTION"));

    [Fact(Skip = "Opt-in local PostgreSQL only; set BUILD_INTEL_POSTGRES_TEST_CONNECTION.", SkipUnless = nameof(IsPostgresEnabled))]
    public async Task StoresTenSyntheticParticipantsAndDeduplicates()
    {
        var connectionString = Environment.GetEnvironmentVariable("BUILD_INTEL_POSTGRES_TEST_CONNECTION")!;
        if (!new NpgsqlConnectionStringBuilder(connectionString).Database!.EndsWith("_test", StringComparison.Ordinal))
            throw new InvalidOperationException("PostgreSQL tests require a dedicated database ending in _test.");
        var passwordFile = Environment.GetEnvironmentVariable("BUILD_INTEL_POSTGRES_TEST_PASSWORD_FILE");
        if (!string.IsNullOrWhiteSpace(passwordFile))
        {
            var builder = new NpgsqlConnectionStringBuilder(connectionString) { Password = File.ReadAllText(passwordFile).Trim() };
            connectionString = builder.ConnectionString;
        }
        var options = new PostgreSqlBuildOptions { ConnectionString = connectionString, RetentionDays = 30 };
        await using var dataSource = PostgreSqlBuildRuntime.CreateDataSource(options);
        var cancellationToken = TestContext.Current.CancellationToken;
        await new PostgreSqlBuildMigrationService(dataSource).InitializeAsync(cancellationToken);
        var repository = new PostgreSqlBuildRepository(dataSource, options);
        const string id = "QA-POSTGRES-20261210";
        var participants = Enumerable.Range(1, 10).Select(i => new ParticipantBuildSnapshot(
            "synthetic-puuid-" + i, i, i <= 5 ? 100 : 200, 100 + i, (i % 5) switch { 1 => "TOP", 2 => "JUNGLE", 3 => "MIDDLE", 4 => "BOTTOM", _ => "UTILITY" },
            "synthetic", i <= 5, i, 2, i + 1, 150, 12000 + i, 21000 + i, 30 + i, 4, 14,
            new RuneSnapshot("Precision", "Inspiration", [8005, 8009], [5008, 5002, 5001]) { Keystone = 8005 },
            [1055, 3006, 3031, 0, 0, 0, 3363], 3363)
        { ChampionName = "Synthetic Champion", TeamPosition = (i % 5) switch { 1 => "TOP", 2 => "JUNGLE", 3 => "MIDDLE", 4 => "BOTTOM", _ => "UTILITY" } }).ToArray();
        var snapshot = new MatchBuildSnapshot("v1", id, "la1", "16.24.1", "16.24", "16.24", 420,
            DateTimeOffset.UtcNow, 1800, participants,
            [new PurchaseTimelineEvent(300_000, 1, "ITEM_PURCHASED", 1055, null, false, null, 1)], true)
        {
            IsDetailComplete = true,
            CapturedAt = DateTimeOffset.UtcNow,
            Teams = [new RiotMatchTeamData(100, true, new Dictionary<string, RiotObjectiveData>()), new RiotMatchTeamData(200, false, new Dictionary<string, RiotObjectiveData>())],
            ParticipantFrames = [new ParticipantTimelineFrame(300_000, 1) { CurrentGold = 500, TotalGold = 2000, Xp = 1500, Level = 5, MinionsKilled = 30 }]
        };
        Assert.True(await repository.TryAdmitAsync(id, cancellationToken));
        Assert.True(await repository.TryAdmitAsync(id, cancellationToken));
        await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => repository.SaveAsync(snapshot, cancellationToken)));
        var stored = await repository.GetSnapshotAsync("la1", id, cancellationToken);
        Assert.NotNull(stored);
        Assert.Equal(10, stored.Participants.Count);
        Assert.Single(stored.Timeline);
        Assert.Equal(8005, stored.Participants[0].Runes?.Keystone);
        Assert.Equal(7, stored.Participants[0].ItemIds?.Count);
        Assert.Equal(4, stored.Participants[0].TeammatePuuids.Count);
        Assert.Equal(5, stored.Participants[0].OpponentPuuids.Count);
        Assert.Equal(new BuildCompletionStatus(true, true), await repository.GetCompletionStatusAsync("la1", id, cancellationToken));
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var count = new NpgsqlCommand("SELECT (SELECT count(*) FROM build_intelligence.participants WHERE match_id=@m), (SELECT count(*) FROM build_intelligence.timeline_events WHERE match_id=@m)", connection);
        count.Parameters.AddWithValue("m", id);
        await using var reader = await count.ExecuteReaderAsync(cancellationToken);
        Assert.True(await reader.ReadAsync(cancellationToken));
        Assert.Equal(10L, reader.GetInt64(0));
        Assert.Equal(1L, reader.GetInt64(1));
    }
    [Fact(Skip = "Opt-in local PostgreSQL only; set BUILD_INTEL_POSTGRES_TEST_CONNECTION.", SkipUnless = nameof(IsPostgresEnabled))]
    public async Task DurableQueueRecoversSyntheticJobAndPersistsOnce()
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
        var id = "QA-POSTGRES-QUEUE-20261210";
        var roles = new[] { "TOP", "JUNGLE", "MIDDLE", "BOTTOM", "UTILITY" };
        var players = Enumerable.Range(1, 10).Select(i => new RiotMatchParticipantData(
            "queue-synthetic-puuid-" + i, null, null, i <= 5 ? 100 : 200, i, 200 + i, "Synthetic Champion",
            roles[(i - 1) % 5], roles[(i - 1) % 5], i, 2, 3, i <= 5, 10000 + i, 20000 + i, 40 + i, 160,
            4, 14, new RiotPerksData("Precision", "Inspiration", [new RiotPerkSelection("keystone", 8005, 0, 0, 0)], 5008, 5002, 5001),
            [1055, 3006, 3031, 0, 0, 0, 3363], 3363)).ToArray();
        var match = new RiotMatchData(id, 420, DateTimeOffset.UtcNow.AddMinutes(-30), DateTimeOffset.UtcNow.AddMinutes(-30),
            DateTimeOffset.UtcNow, 1800, "16.24.1", "", players)
        {
            Teams = [new RiotMatchTeamData(100, true, new Dictionary<string, RiotObjectiveData>()), new RiotMatchTeamData(200, false, new Dictionary<string, RiotObjectiveData>())],
            GameMode = "CLASSIC",
            GameType = "MATCHED_GAME",
            MapId = 11
        };
        var directory = Path.Combine(Path.GetTempPath(), "build-intel-pg-queue-" + Guid.NewGuid().ToString("N"));
        var queueOptions = new BuildCaptureQueueOptions { Enabled = true, SyntheticDataOnly = true, Directory = directory, Capacity = 10, MaxAttempts = 3, RetentionDays = 1, RetrySeconds = 1 };
        using var metrics = new BuildCaptureMetrics();
        using (var first = new DurableBuildCaptureQueue(queueOptions, metrics, repository))
            await first.ObserveAsync(match, "la1", token);
        using (var recovered = new DurableBuildCaptureQueue(queueOptions, metrics, repository))
        {
            Assert.Equal(1, metrics.Snapshot().Pending);
            await recovered.ObserveAsync(match, "la1", token);
            Assert.True(await recovered.ProcessNextAsync(async (queued, cancellationToken) =>
            {
                var captured = queued with { IsDetailComplete = true, IsTimelineComplete = true, Timeline = [new PurchaseTimelineEvent(60_000, 1, "ITEM_PURCHASED", 1055, null, false, null, 1)] };
                await repository.SaveAsync(captured, cancellationToken);
                return true;
            }, token));
            Assert.Equal(0, metrics.Snapshot().Pending);
        }
        var stored = await repository.GetSnapshotAsync("la1", id, token);
        Assert.NotNull(stored);
        Assert.Equal(10, stored.Participants.Count);
        Assert.Single(stored.Timeline);
        Assert.Equal(new BuildCompletionStatus(true, true), await repository.GetCompletionStatusAsync("la1", id, token));
        Directory.Delete(directory, recursive: true);
    }

}
