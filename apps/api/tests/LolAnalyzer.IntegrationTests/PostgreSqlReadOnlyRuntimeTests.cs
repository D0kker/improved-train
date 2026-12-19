using System.Reflection;
using LolAnalyzer.Infrastructure.Builds;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace LolAnalyzer.IntegrationTests;

public sealed class PostgreSqlReadOnlyRuntimeTests
{
    public static bool IsPostgresEnabled => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BUILD_INTEL_POSTGRES_TEST_CONNECTION"));

    [Fact(Skip = "Opt-in isolated PostgreSQL only.", SkipUnless = nameof(IsPostgresEnabled))]
    public async Task ReadOnlyPoolAppliesTheServerSessionDefaultAndRejectsDdl()
    {
        var builder = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("BUILD_INTEL_POSTGRES_TEST_CONNECTION")!);
        if (builder.Database?.EndsWith("_test", StringComparison.Ordinal) != true)
            throw new InvalidOperationException("PostgreSQL tests require an isolated database ending in _test.");
        var passwordFile = Environment.GetEnvironmentVariable("BUILD_INTEL_POSTGRES_TEST_PASSWORD_FILE");
        if (!string.IsNullOrWhiteSpace(passwordFile)) builder.Password = File.ReadAllText(passwordFile).Trim();
        await using var pool = PostgreSqlBuildRuntime.CreateDataSource(new PostgreSqlBuildOptions { ConnectionString = builder.ConnectionString, ReadOnly = true });
        var token = TestContext.Current.CancellationToken;
        await using var connection = await pool.OpenConnectionAsync(token);
        await using (var check = new NpgsqlCommand("SHOW default_transaction_read_only", connection))
            Assert.Equal("on", await check.ExecuteScalarAsync(token));
        // Rollback guarantees no persisted fixture even if enforcement regresses.
        await using var transaction = await connection.BeginTransactionAsync(token);
        await using var write = new NpgsqlCommand("CREATE TABLE echo_readonly_guard(id integer)", connection, transaction);
        var error = await Assert.ThrowsAsync<PostgresException>(() => write.ExecuteNonQueryAsync(token));
        Assert.Equal(PostgresErrorCodes.ReadOnlySqlTransaction, error.SqlState);
        await transaction.RollbackAsync(token);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReadOnlyRegistrationNeverSchedulesMigrationRetentionOrCapture(bool applyMigrations)
    {
        var services = Register(readOnly: true, applyMigrations, capture: false);
        Assert.DoesNotContain(services, descriptor => descriptor.ImplementationType?.Name is
            "PostgreSqlMigrationHostedService" or "PostgreSqlRetentionWorker" or "BuildCaptureWorker");
        Assert.DoesNotContain(services, descriptor => descriptor.ServiceType == typeof(PostgreSqlBuildMigrationService));
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(NpgsqlDataSource));
        using var provider = services.BuildServiceProvider();
        Assert.True(provider.GetRequiredService<PostgreSqlBuildOptions>().ReadOnly);
        var pool = provider.GetRequiredService<NpgsqlDataSource>();
        Assert.Contains("default_transaction_read_only=on", new NpgsqlConnectionStringBuilder(pool.ConnectionString).Options, StringComparison.Ordinal);
    }

    [Fact]
    public void ReadOnlyAndCaptureCannotBeEnabledTogether()
    {
        var error = Assert.Throws<TargetInvocationException>(() => Register(readOnly: true, applyMigrations: true, capture: true));
        var cause = Assert.IsType<InvalidOperationException>(error.InnerException);
        Assert.Contains("Read-only PostgreSQL", cause.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DefaultRegistrationKeepsExistingWriters(bool applyMigrations)
    {
        var services = Register(readOnly: null, applyMigrations, capture: false);
        Assert.Equal(applyMigrations ? 1 : 0, services.Count(descriptor => descriptor.ImplementationType?.Name == "PostgreSqlMigrationHostedService"));
        Assert.Single(services, descriptor => descriptor.ImplementationType?.Name == "PostgreSqlRetentionWorker");
        using var provider = services.BuildServiceProvider();
        Assert.False(provider.GetRequiredService<PostgreSqlBuildOptions>().ReadOnly);
    }

    [Theory]
    [InlineData("")]
    [InlineData("-c statement_timeout=1000")]
    [InlineData("-c default_transaction_read_only=off -c statement_timeout=1000")]
    public void ReadOnlyPoolPreservesExistingSessionOptionsAndAppendsReadOnly(string existingOptions)
    {
        var connection = new NpgsqlConnectionStringBuilder
        {
            Host = "127.0.0.1",
            Port = 1,
            Username = "fixture",
            Database = "fixture_test",
            Options = existingOptions
        };
        using var pool = PostgreSqlBuildRuntime.CreateDataSource(new PostgreSqlBuildOptions { ConnectionString = connection.ConnectionString, ReadOnly = true });
        var actual = new NpgsqlConnectionStringBuilder(pool.ConnectionString).Options;
        Assert.StartsWith(existingOptions, actual, StringComparison.Ordinal);
        Assert.EndsWith("-c default_transaction_read_only=on", actual, StringComparison.Ordinal);
        using var writablePool = PostgreSqlBuildRuntime.CreateDataSource(new PostgreSqlBuildOptions { ConnectionString = connection.ConnectionString });
        Assert.Equal(existingOptions, new NpgsqlConnectionStringBuilder(writablePool.ConnectionString).Options ?? "");
    }

    private static ServiceCollection Register(bool? readOnly, bool applyMigrations, bool capture)
    {
        var settings = new Dictionary<string, string?>
        {
            ["BuildIntelligence:Persistence:Provider"] = "PostgreSql",
            ["BuildIntelligence:PostgreSql:ConnectionString"] = "Host=127.0.0.1;Port=1;Username=fixture;Database=fixture_test",
            ["BuildIntelligence:PostgreSql:ApplyMigrationsOnStartup"] = applyMigrations.ToString(),
            ["BuildIntelligence:AutoCapture:Enabled"] = capture.ToString()
        };
        if (readOnly.HasValue) settings["BuildIntelligence:PostgreSql:ReadOnly"] = readOnly.Value.ToString();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        var registration = typeof(Program).Assembly.GetType("LolAnalyzer.Api.BuildRuntimeRegistration")!;
        registration.GetMethod("AddBuildRuntime")!.Invoke(null, [services, configuration, true]);
        return services;
    }
}
