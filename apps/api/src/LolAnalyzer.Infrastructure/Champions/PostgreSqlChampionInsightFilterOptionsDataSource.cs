using System.Text.Json;
using LolAnalyzer.Application.Champions;
using Npgsql;

namespace LolAnalyzer.Infrastructure.Champions;

public sealed class PostgreSqlChampionInsightFilterOptionsDataSource(NpgsqlDataSource dataSource)
    : IChampionInsightFilterOptionsDataSource
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public const string Sql = """
        WITH contexts AS MATERIALIZED (
          SELECT match_id, NULLIF(snapshot->>'patch','') AS patch,
            NULLIF(snapshot->>'queueId','')::integer AS queue_id, platform_region AS region
          FROM build_intelligence.matches m
          WHERE (expires_at IS NULL OR expires_at > now())
            AND COALESCE((to_jsonb(m)->>'is_synthetic')::boolean,false)=false
            AND m.detail_complete AND m.match_id NOT LIKE 'QA-%'
        ), participant_roles AS MATERIALIZED (
          SELECT m.patch,m.queue_id,m.region,
            CASE upper(trim(p.role)) WHEN 'MID' THEN 'MIDDLE' WHEN 'ADC' THEN 'BOTTOM'
              WHEN 'BOT' THEN 'BOTTOM' WHEN 'SUPPORT' THEN 'UTILITY'
              WHEN 'TOP' THEN 'TOP' WHEN 'JUNGLE' THEN 'JUNGLE'
              WHEN 'MIDDLE' THEN 'MIDDLE' WHEN 'BOTTOM' THEN 'BOTTOM'
              WHEN 'UTILITY' THEN 'UTILITY' ELSE 'UNKNOWN' END AS role
          FROM contexts m JOIN build_intelligence.participants p USING(match_id)
          WHERE p.champion_id=@champion AND p.won IS NOT NULL
        ), role_groups AS (
          SELECT patch,queue_id,region,role,count(*)::integer AS observations
          FROM participant_roles GROUP BY patch,queue_id,region,role
        ), mode_role_support AS (
          SELECT m.patch,m.queue_id,m.region,bool_or(CASE upper(trim(p.role))
            WHEN 'TOP' THEN true WHEN 'JUNGLE' THEN true WHEN 'MIDDLE' THEN true WHEN 'MID' THEN true
            WHEN 'BOTTOM' THEN true WHEN 'BOT' THEN true WHEN 'ADC' THEN true
            WHEN 'UTILITY' THEN true WHEN 'SUPPORT' THEN true ELSE false END) AS has_lane_roles
          FROM contexts m JOIN build_intelligence.participants p USING(match_id)
          GROUP BY m.patch,m.queue_id,m.region
        ), context_groups AS (
          SELECT patch,queue_id,region,sum(observations)::integer AS observations,
            COALESCE(jsonb_agg(jsonb_build_object('role',role,'observations',observations) ORDER BY role)
              FILTER(WHERE role IN ('TOP','JUNGLE','MIDDLE','BOTTOM','UTILITY')),'[]'::jsonb) AS roles
          FROM role_groups GROUP BY patch,queue_id,region
        )
        SELECT jsonb_build_object('championId',@champion,'contexts',COALESCE((
          SELECT jsonb_agg(jsonb_build_object('patch',g.patch,'queueId',g.queue_id,'region',g.region,
            'observations',g.observations,'hasLaneRoles',m.has_lane_roles,'roles',g.roles)
            ORDER BY string_to_array(g.patch,'.')::integer[] DESC NULLS LAST,g.queue_id,g.region)
          FROM context_groups g JOIN mode_role_support m
            ON g.patch IS NOT DISTINCT FROM m.patch
            AND g.queue_id IS NOT DISTINCT FROM m.queue_id
            AND g.region IS NOT DISTINCT FROM m.region),'[]'::jsonb))::text
        """;

    public async Task<ChampionInsightFilterOptions> ReadAsync(int championId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(Sql, connection) { CommandTimeout = 10 };
        command.Parameters.AddWithValue("champion", championId);
        var json = (string)(await command.ExecuteScalarAsync(cancellationToken))!;
        return JsonSerializer.Deserialize<ChampionInsightFilterOptions>(json, JsonOptions)!;
    }
}
