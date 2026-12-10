using LolAnalyzer.Application.Champions;
using Npgsql;
using NpgsqlTypes;

namespace LolAnalyzer.Infrastructure.Champions;

public sealed class PostgreSqlTierListDataSource(NpgsqlDataSource dataSource) : ITierListDataSource
{
    private static readonly System.Text.Json.JsonSerializerOptions JsonOptions = new(System.Text.Json.JsonSerializerDefaults.Web);
    // A single statement provides a consistent snapshot for metadata, counts and aggregates.
    public const string Sql = """
        WITH contexts AS MATERIALIZED (
          SELECT match_id, NULLIF(snapshot->>'patch','') AS patch,
                 NULLIF(snapshot->>'queueId','')::integer AS queue_id, platform_region AS region
          FROM build_intelligence.matches m
          WHERE (expires_at IS NULL OR expires_at > now())
            AND COALESCE((to_jsonb(m)->>'is_synthetic')::boolean,false)=false
        ), selected_patch AS (
          SELECT CASE WHEN @patch='unknown' THEN NULL ELSE COALESCE(@patch,
            (SELECT patch FROM contexts ORDER BY string_to_array(patch,'.')::int[] DESC NULLS LAST LIMIT 1)) END AS patch
        ), selected_context AS (
          SELECT s.patch, COALESCE(@queue,(SELECT min(queue_id) FROM contexts c
            WHERE c.patch IS NOT DISTINCT FROM s.patch)) AS queue_id FROM selected_patch s
        ), observations AS MATERIALIZED (
          SELECT p.match_id,p.champion_id,p.won,NULLIF(p.performance->>'championName','') AS champion_name,
            CASE upper(trim(p.role)) WHEN 'MID' THEN 'MIDDLE' WHEN 'ADC' THEN 'BOTTOM'
              WHEN 'BOT' THEN 'BOTTOM' WHEN 'SUPPORT' THEN 'UTILITY'
              WHEN 'TOP' THEN 'TOP' WHEN 'JUNGLE' THEN 'JUNGLE' WHEN 'MIDDLE' THEN 'MIDDLE'
              WHEN 'BOTTOM' THEN 'BOTTOM' WHEN 'UTILITY' THEN 'UTILITY' ELSE 'UNKNOWN' END AS role
          FROM build_intelligence.participants p JOIN contexts m USING(match_id) CROSS JOIN selected_context s
          WHERE p.won IS NOT NULL AND m.patch IS NOT DISTINCT FROM s.patch
            AND m.queue_id IS NOT DISTINCT FROM s.queue_id AND (@region IS NULL OR m.region=@region)
        ), filtered AS MATERIALIZED (
          SELECT * FROM observations WHERE @role='ALL' OR role=@role
        ), grouped AS (
          SELECT champion_id, CASE WHEN @role='ALL' THEN 'ALL' ELSE role END AS role,
            COALESCE(max(champion_name),'#'||champion_id::text) AS champion_name,
            count(*)::integer AS games, count(*) FILTER(WHERE won)::integer AS wins
          FROM filtered GROUP BY champion_id,CASE WHEN @role='ALL' THEN 'ALL' ELSE role END
        )
        SELECT jsonb_build_object(
          'patch',(SELECT patch FROM selected_context),'queueId',(SELECT queue_id FROM selected_context),
          'region',@region,'distinctMatches',(SELECT count(DISTINCT match_id) FROM filtered),
          'patches',COALESCE((SELECT jsonb_agg(patch ORDER BY patch DESC) FROM (SELECT DISTINCT COALESCE(patch,'unknown') AS patch FROM contexts) p),'[]'),
          'queues',COALESCE((SELECT jsonb_agg(queue_id ORDER BY queue_id) FROM (SELECT DISTINCT queue_id FROM contexts WHERE queue_id IS NOT NULL) q),'[]'),
          'regions',COALESCE((SELECT jsonb_agg(region ORDER BY region) FROM (SELECT DISTINCT region FROM contexts) r),'[]'),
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
