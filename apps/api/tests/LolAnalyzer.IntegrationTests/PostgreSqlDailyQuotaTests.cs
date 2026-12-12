using LolAnalyzer.Infrastructure.Builds;
using Npgsql;
using Xunit;

namespace LolAnalyzer.IntegrationTests;

public sealed class PostgreSqlDailyQuotaTests
{
    public static bool IsPostgresEnabled => PostgreSqlBuildRepositoryTests.IsPostgresEnabled;

    [Fact(Skip = "Requires isolated PostgreSQL test database.", SkipUnless = nameof(IsPostgresEnabled))]
    public async Task LimitedAdmissionIsConcurrentIdempotentAndLeavesNoRejectedReservation()
    {
        await WithDatabaseAsync(async source =>
        {
            var options = new PostgreSqlBuildOptions { DailyNewMatchLimit = 2 };
            var repository = new PostgreSqlBuildRepository(source, options);
            var token = TestContext.Current.CancellationToken;
            var admitted = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => repository.TryAdmitAsync("QA-quota-" + i, token)));
            Assert.Equal(2, admitted.Count(x => x));
            var first = Array.FindIndex(admitted, x => x);
            Assert.True(await repository.TryAdmitAsync("QA-quota-" + first, token));
            Assert.Equal(2L, await CountAsync(source, token));
            Assert.False(await repository.TryAdmitAsync("QA-deferred", token));
            Assert.Equal(2L, await CountAsync(source, token));
            options.DailyNewMatchLimit = 0;
            Assert.True(await repository.TryAdmitAsync("QA-deferred", token));
            Assert.Equal(3L, await CountAsync(source, token));
        });
    }

    [Fact(Skip = "Requires isolated PostgreSQL test database.", SkipUnless = nameof(IsPostgresEnabled))]
    public async Task UnlimitedAdmitsBeyondOneHundredAndRetainsAuditAndCancellation()
    {
        await WithDatabaseAsync(async source =>
        {
            var options = new PostgreSqlBuildOptions { DailyNewMatchLimit = 0 };
            var repository = new PostgreSqlBuildRepository(source, options);
            var token = TestContext.Current.CancellationToken;
            var results = await Task.WhenAll(Enumerable.Range(0, 105).Select(i => repository.TryAdmitAsync("QA-unlimited-" + i, token)));
            Assert.All(results, Assert.True);
            Assert.True(await repository.TryAdmitAsync("QA-unlimited-0", token));
            Assert.Equal(105L, await CountAsync(source, token));
            options.DailyNewMatchLimit = 100;
            Assert.False(await repository.TryAdmitAsync("QA-limited-again", token));
            Assert.True(await repository.TryAdmitAsync("QA-unlimited-0", token));
            Assert.Equal(105L, await CountAsync(source, token));
            using var cancelled = new CancellationTokenSource();
            await cancelled.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => repository.TryAdmitAsync("QA-cancelled", cancelled.Token));
            Assert.Equal(105L, await CountAsync(source, token));
        });
    }

    private static async Task<long> CountAsync(NpgsqlDataSource source, CancellationToken token)
    {
        await using var command = source.CreateCommand("SELECT count(*) FROM build_intelligence.capture_admissions");
        return (long)(await command.ExecuteScalarAsync(token))!;
    }

    private static async Task WithDatabaseAsync(Func<NpgsqlDataSource, Task> test)
    {
        var settings = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("BUILD_INTEL_POSTGRES_TEST_CONNECTION")!);
        if (settings.Database?.EndsWith("_test", StringComparison.Ordinal) != true)
            throw new InvalidOperationException("Quota tests require a dedicated database ending in _test.");
        var passwordFile = Environment.GetEnvironmentVariable("BUILD_INTEL_POSTGRES_TEST_PASSWORD_FILE");
        if (!string.IsNullOrWhiteSpace(passwordFile)) settings.Password = File.ReadAllText(passwordFile).Trim();
        await using var admin = NpgsqlDataSource.Create(settings.ConnectionString);
        var database = "quota_" + Guid.NewGuid().ToString("N") + "_test";
        await using (var create = admin.CreateCommand("CREATE DATABASE " + database)) await create.ExecuteNonQueryAsync();
        try
        {
            settings.Database = database;
            // Keep concurrent requests within the shared CI PostgreSQL connection budget.
            settings.MaxPoolSize = 12;
            await using var source = NpgsqlDataSource.Create(settings.ConnectionString);
            await new PostgreSqlBuildMigrationService(source).InitializeAsync(TestContext.Current.CancellationToken);
            await test(source);
        }
        finally
        {
            await using var drop = admin.CreateCommand("DROP DATABASE " + database + " WITH (FORCE)");
            await drop.ExecuteNonQueryAsync();
        }
    }
}
