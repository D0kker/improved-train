using LolAnalyzer.Infrastructure.Builds;
using Npgsql;

namespace LolAnalyzer.Api;

internal sealed partial class PostgreSqlRetentionWorker(NpgsqlDataSource dataSource, PostgreSqlBuildOptions options, ILogger<PostgreSqlRetentionWorker> logger) : BackgroundService
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "Build Intelligence PostgreSQL retention pass failed; it will retry.")]
    private static partial void LogRetentionFailure(ILogger logger);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await dataSource.OpenConnectionAsync(stoppingToken);
                await using var command = new NpgsqlCommand("DELETE FROM build_intelligence.matches WHERE expires_at IS NOT NULL AND expires_at<=now(); DELETE FROM build_intelligence.capture_jobs WHERE updated_at < now()-(@days * interval '1 day'); DELETE FROM build_intelligence.capture_admissions WHERE quota_day < (now() AT TIME ZONE 'UTC')::date-@days; DELETE FROM build_intelligence.players p WHERE NOT EXISTS (SELECT 1 FROM build_intelligence.participants x WHERE x.puuid=p.puuid)", connection);
                command.Parameters.AddWithValue("days", options.RetentionDays ?? 30);
                await command.ExecuteNonQueryAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception)
            {
                LogRetentionFailure(logger);
            }
            await Task.Delay(TimeSpan.FromHours(6), stoppingToken);
        }
    }
}
