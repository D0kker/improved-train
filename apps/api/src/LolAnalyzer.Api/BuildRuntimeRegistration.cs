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
        var persistence = configuration.GetSection(DynamoDbBuildRepositoryOptions.SectionName)
            .Get<DynamoDbBuildRepositoryOptions>() ?? new();
        var runtime = configuration.GetSection(BuildRuntimeOptions.SectionName).Get<BuildRuntimeOptions>() ?? new();

        if (persistence.Enabled || runtime.ProbeEnabled)
        {
            runtime.Validate(persistence.TableName, development);
            services.AddSingleton(persistence);
            services.AddSingleton(runtime);
            services.AddSingleton<IAmazonDynamoDB>(_ => BuildRuntimeClient.Create(runtime, persistence.TableName, development));
            services.AddHealthChecks().AddCheck<BuildRuntimeReadiness>("build-runtime", tags: ["ready"],
                timeout: TimeSpan.FromSeconds(12));
        }

        if (persistence.Enabled)
        {
            services.AddSingleton<IDynamoDbStore, AmazonDynamoDbStore>();
            services.AddSingleton<DynamoDbBuildRepository>();
            services.AddSingleton<IBuildSnapshotRepository>(sp => sp.GetRequiredService<DynamoDbBuildRepository>());
            services.AddSingleton<IHistoricalBuildDataSource, DynamoDbHistoricalBuildDataSource>();
        }
        else
            services.AddSingleton<IHistoricalBuildDataSource, DisabledHistoricalBuildDataSource>();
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
