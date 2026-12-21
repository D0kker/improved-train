using LolAnalyzer.Application.Champions;
using Npgsql;
using NpgsqlTypes;

namespace LolAnalyzer.Infrastructure.Champions;

public sealed class PostgreSqlTierListDataSource(NpgsqlDataSource dataSource) : ITierListDataSource
{
    private static readonly System.Text.Json.JsonSerializerOptions JsonOptions = new(System.Text.Json.JsonSerializerDefaults.Web);
    // A single statement provides a consistent snapshot for metadata, counts and aggregates.
    public const string Sql = ChampionObservationSql.Prefix + """
        , filtered AS MATERIALIZED (
          SELECT * FROM observations WHERE @role='ALL' OR normalized_role=@role
        ), grouped AS (
          SELECT champion_id, normalized_role AS role,
            COALESCE(max(champion_name),'#'||champion_id::text) AS champion_name,
            count(*)::integer AS games, count(*) FILTER(WHERE won)::integer AS wins
          FROM filtered GROUP BY champion_id, normalized_role
        )
        SELECT jsonb_build_object(
          'patch',(SELECT patch FROM selected_context),'queueId',(SELECT queue_id FROM selected_context),
          'region',@region,'distinctMatches',(SELECT count(DISTINCT match_id) FROM filtered),
          'patches',COALESCE((SELECT jsonb_agg(patch ORDER BY patch DESC) FROM (SELECT DISTINCT COALESCE(patch,'unknown') AS patch FROM contexts) p),'[]'),
          'queues',COALESCE((SELECT jsonb_agg(queue_id ORDER BY queue_id) FROM (SELECT DISTINCT queue_id FROM contexts WHERE queue_id IS NOT NULL) q),'[]'),
          'regions',COALESCE((SELECT jsonb_agg(region ORDER BY region) FROM (SELECT DISTINCT region FROM contexts) r),'[]'),
          'availableRoles',COALESCE((SELECT jsonb_agg(role ORDER BY role) FROM (SELECT DISTINCT normalized_role AS role FROM observations WHERE normalized_role <> 'UNKNOWN') r),'[]'),
          'entries',COALESCE((SELECT jsonb_agg(jsonb_build_object('championId',champion_id,'championName',champion_name,
            'role',role,'games',games,'wins',wins)) FROM grouped),'[]'))::text
        """;

    public async Task<TierListData> ReadAsync(TierListQuery query, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(Sql, connection) { CommandTimeout = 10 };
        command.Parameters.AddWithValue("role", query.Role);
        command.Parameters.AddWithValue("patch", NpgsqlDbType.Text, (object?)query.Patch ?? DBNull.Value);
        command.Parameters.AddWithValue("queue", NpgsqlDbType.Integer, (object?)query.QueueId ?? DBNull.Value);
        command.Parameters.AddWithValue("region", NpgsqlDbType.Text, (object?)query.Region ?? DBNull.Value);
        var json = (string)(await command.ExecuteScalarAsync(cancellationToken))!;
        return System.Text.Json.JsonSerializer.Deserialize<TierListData>(json,
            JsonOptions)!;
    }
}
