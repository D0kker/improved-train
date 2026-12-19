using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using LolAnalyzer.Application.Builds;
using LolAnalyzer.Infrastructure.Builds;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace LolAnalyzer.Api;

internal static class BuildRuntimeRegistration
{
    public static void AddBuildRuntime(this IServiceCollection services, IConfiguration configuration, bool development)
    {
        var provider = configuration["BuildIntelligence:Persistence:Provider"] ??
            (configuration.GetValue<bool>("BuildIntelligence:DynamoDb:Enabled") || configuration.GetValue<bool>("BuildIntelligence:Runtime:ProbeEnabled") ? "DynamoDb" : "Disabled");
        var persistence = configuration.GetSection(DynamoDbBuildRepositoryOptions.SectionName)
            .Get<DynamoDbBuildRepositoryOptions>() ?? new();
        var runtime = configuration.GetSection(BuildRuntimeOptions.SectionName).Get<BuildRuntimeOptions>() ?? new();

        var postgresSelected = provider.Equals("PostgreSql", StringComparison.OrdinalIgnoreCase);
        var dynamoSelected = provider.Equals("DynamoDb", StringComparison.OrdinalIgnoreCase);
        if (!postgresSelected && !dynamoSelected && !provider.Equals("Disabled", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Unknown Build Intelligence persistence provider.");
        if (dynamoSelected && (persistence.Enabled || runtime.ProbeEnabled))
        {
            runtime.Validate(persistence.TableName, development);
            services.AddSingleton(persistence);
            services.AddSingleton(runtime);
            services.AddSingleton<IAmazonDynamoDB>(_ => BuildRuntimeClient.Create(runtime, persistence.TableName, development));
            services.AddHealthChecks().AddCheck<BuildRuntimeReadiness>("build-runtime", tags: ["ready"],
                timeout: TimeSpan.FromSeconds(12));
        }

        var capture = configuration.GetSection(BuildCaptureQueueOptions.SectionName).Get<BuildCaptureQueueOptions>() ?? new();
        if (capture.Enabled && postgresSelected && configuration.GetValue<bool>("BuildIntelligence:PostgreSql:ReadOnly"))
            throw new InvalidOperationException("Read-only PostgreSQL cannot enable automatic capture.");
        capture.Validate(development);
        services.AddSingleton<BuildCaptureMetrics>();
        if (capture.Enabled)
        {
            if (!postgresSelected && (!dynamoSelected || !persistence.Enabled)) throw new InvalidOperationException("Automatic capture requires an enabled persistence provider.");
            if (dynamoSelected) { persistence.DailyQuotaEnabled = true; persistence.EnablePuuidIndex = true; }
            services.AddSingleton(capture);
            services.AddSingleton<DurableBuildCaptureQueue>();
            services.AddSingleton<BuildCapturePrivacyService>();
            services.AddSingleton<IBuildCaptureDispatcher>(sp => sp.GetRequiredService<DurableBuildCaptureQueue>());
            services.AddHostedService<BuildCaptureWorker>();
        }

        if (postgresSelected)
        {
            var postgres = configuration.GetSection(PostgreSqlBuildOptions.SectionName).Get<PostgreSqlBuildOptions>() ?? new();
            postgres.Validate();
            services.AddSingleton(postgres);
            services.AddSingleton(_ => PostgreSqlBuildRuntime.CreateDataSource(postgres));
            services.AddSingleton<PostgreSqlBuildRepository>();
            services.AddSingleton<IBuildSnapshotRepository>(sp => sp.GetRequiredService<PostgreSqlBuildRepository>());
            services.AddSingleton<IBuildCaptureJobStore>(sp => sp.GetRequiredService<PostgreSqlBuildRepository>());
            if (!postgres.ReadOnly && configuration.GetValue("BuildIntelligence:PostgreSql:ApplyMigrationsOnStartup", true))
            {
                services.AddSingleton<PostgreSqlBuildMigrationService>();
                services.AddHostedService<PostgreSqlMigrationHostedService>();
                var migrationService = services.Last(descriptor => descriptor.ServiceType == typeof(IHostedService)
                    && descriptor.ImplementationType == typeof(PostgreSqlMigrationHostedService));
                services.Remove(migrationService);
                services.Insert(0, migrationService);
            }
            if (!postgres.ReadOnly) services.AddHostedService<PostgreSqlRetentionWorker>();
            services.AddHealthChecks().AddCheck<PostgreSqlReadiness>("build-postgresql", tags: ["ready"]);
            services.AddSingleton<IHistoricalBuildDataSource, DisabledHistoricalBuildDataSource>();
        }
        else if (dynamoSelected && persistence.Enabled)
        {
            services.AddSingleton<IDynamoDbStore, AmazonDynamoDbStore>();
            services.AddSingleton<DynamoDbBuildRepository>(sp =>
            {
                var captureMetrics = sp.GetRequiredService<BuildCaptureMetrics>();
                persistence.Observer = telemetry =>
                {
                    captureMetrics.Record($"storage_{telemetry.Operation}_{telemetry.Outcome}");
                    captureMetrics.RecordCapacity(telemetry.ReadUnits, telemetry.WriteUnits);
                };
                return new DynamoDbBuildRepository(sp.GetRequiredService<IDynamoDbStore>(), persistence);
            });
            services.AddSingleton<IBuildSnapshotRepository>(sp => sp.GetRequiredService<DynamoDbBuildRepository>());
            services.AddSingleton<IHistoricalBuildDataSource, DynamoDbHistoricalBuildDataSource>();
        }
        else if (!postgresSelected)
            services.AddSingleton<IHistoricalBuildDataSource, DisabledHistoricalBuildDataSource>();
    }

    private sealed class PostgreSqlReadiness(Npgsql.NpgsqlDataSource dataSource) : IHealthCheck
    {
        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken)
        {
            try { await using var c = await dataSource.OpenConnectionAsync(cancellationToken); await using var cmd = new Npgsql.NpgsqlCommand("SELECT 1", c); await cmd.ExecuteScalarAsync(cancellationToken); return HealthCheckResult.Healthy(); }
            catch { return HealthCheckResult.Unhealthy("Build Intelligence PostgreSQL is unavailable."); }
        }
    }

    private sealed class PostgreSqlMigrationHostedService(PostgreSqlBuildMigrationService migrations) : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken) => migrations.InitializeAsync(cancellationToken);
        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class BuildRuntimeReadiness(
        IServiceProvider services, DynamoDbBuildRepositoryOptions persistence, BuildRuntimeOptions runtime) : IHealthCheck
    {
        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken)
        {
            try
            {
                var client = services.GetRequiredService<IAmazonDynamoDB>();
                var response = await client.DescribeTableAsync(new DescribeTableRequest { TableName = persistence.TableName },
                    cancellationToken).ConfigureAwait(false);
                var expectedArn = $"arn:aws:dynamodb:{runtime.Region}:{runtime.AccountId}:table/{persistence.TableName}";
                if (response.Table?.TableStatus != TableStatus.ACTIVE || response.Table.TableName != persistence.TableName ||
                    (runtime.Mode != BuildRuntimeMode.Local && response.Table.TableArn != expectedArn))
                    return HealthCheckResult.Unhealthy("Build runtime table is unavailable.");
                return HealthCheckResult.Healthy();
            }
            catch (Exception)
            {
                return HealthCheckResult.Unhealthy("Build runtime credentials or table are unavailable.");
            }
        }
    }
}
