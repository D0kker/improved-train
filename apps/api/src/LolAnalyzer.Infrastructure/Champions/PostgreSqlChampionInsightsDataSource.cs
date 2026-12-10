using System.Text.Json;
using LolAnalyzer.Application.Champions;
using Npgsql;
using NpgsqlTypes;

namespace LolAnalyzer.Infrastructure.Champions;

public sealed class PostgreSqlChampionInsightsDataSource(NpgsqlDataSource dataSource) : IChampionInsightsDataSource
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public const string Sql = ChampionObservationSql.Prefix + """
        , selected AS MATERIALIZED (
          SELECT * FROM observations WHERE champion_id=@champion AND normalized_role=@role
        ), rune_rows AS MATERIALIZED (
          SELECT a.won, jsonb_build_object(
            'primaryStyle',CASE WHEN runes->>'primaryStyle' ~ '^[1-9][0-9]{0,4}$' THEN (runes->>'primaryStyle')::int END,
            'secondaryStyle',CASE WHEN runes->>'secondaryStyle' ~ '^[1-9][0-9]{0,4}$' THEN (runes->>'secondaryStyle')::int END,
            'keystone',CASE WHEN runes->>'keystone' ~ '^[1-9][0-9]{0,4}$' THEN (runes->>'keystone')::int END,
            'selections',s.ids,
            'statShards',COALESCE((SELECT jsonb_agg(CASE WHEN value ~ '^[1-9][0-9]{0,4}$' THEN value::int END ORDER BY ord)
              FROM jsonb_array_elements_text(CASE WHEN jsonb_typeof(runes->'statShards')='array' THEN runes->'statShards' ELSE '[]' END) WITH ORDINALITY x(value,ord)),'[]')
          ) AS config
          FROM selected a CROSS JOIN LATERAL (
            SELECT jsonb_agg(value::int ORDER BY value::int) AS ids,count(*) AS valid
            FROM jsonb_array_elements_text(CASE WHEN jsonb_typeof(runes->'selections')='array' THEN runes->'selections' ELSE '[]' END) x(value)
            WHERE value ~ '^[1-9][0-9]{0,4}$'
          ) s WHERE s.valid>0 AND s.valid=jsonb_array_length(CASE WHEN jsonb_typeof(runes->'selections')='array' THEN runes->'selections' ELSE '[]' END)
        ), rune_groups AS (
          SELECT config,count(*)::int AS games,count(*) FILTER(WHERE won)::int AS wins FROM rune_rows GROUP BY config
        ), item_rows AS MATERIALIZED (
          SELECT a.match_id,a.participant_id,a.won,i.item_id FROM selected a CROSS JOIN LATERAL (
            SELECT DISTINCT value::int AS item_id FROM jsonb_array_elements_text(CASE WHEN jsonb_typeof(inventory)='array' THEN inventory ELSE '[]' END) x(value)
            WHERE value ~ '^[1-9][0-9]{0,4}$'
          ) i
        ), item_groups AS (
          SELECT i.item_id,COALESCE(max(CASE c.item_kind WHEN 'terminal_recipe_item' THEN 'completed' WHEN 'component_or_upgradeable' THEN 'component' ELSE c.item_kind END),'unknown') AS kind,count(*)::int AS games,count(*) FILTER(WHERE won)::int AS wins
          FROM item_rows i LEFT JOIN build_intelligence.item_catalog c ON c.item_id=i.item_id AND c.patch=(SELECT patch FROM selected_context)
          GROUP BY i.item_id
        ), matchup_rows AS MATERIALIZED (
          SELECT a.won,o.champion_id,o.champion_name,o.normalized_role AS role FROM selected a JOIN observations o
            ON o.match_id=a.match_id AND o.participant_id=a.lane_opponent_participant_id
          WHERE a.team_id>0 AND o.team_id>0 AND o.team_id<>a.team_id AND o.participant_id<>a.participant_id AND o.normalized_role=a.normalized_role AND o.won<>a.won
        ), matchup_groups AS (
          SELECT champion_id,COALESCE(max(champion_name),'#'||champion_id::text) AS champion_name,role,
            count(*)::int AS games,count(*) FILTER(WHERE won)::int AS wins FROM matchup_rows GROUP BY champion_id,role
        )
        SELECT jsonb_build_object(
          'championId',@champion,'championName',COALESCE((SELECT max(champion_name) FROM selected),'#'||@champion::text),'role',@role,
          'games',(SELECT count(*) FROM selected),'wins',(SELECT count(*) FROM selected WHERE won),
          'distinctMatches',(SELECT count(DISTINCT match_id) FROM selected),
          'patch',(SELECT patch FROM selected_context),'queueId',(SELECT queue_id FROM selected_context),'region',@region,
          'runeObservations',(SELECT count(*) FROM rune_rows),
          'itemObservations',(SELECT count(DISTINCT (match_id,participant_id)) FROM item_rows),
          'matchupObservations',(SELECT count(*) FROM matchup_rows),
          'runes',COALESCE((SELECT jsonb_agg(jsonb_build_object('configuration',config,'games',games,'wins',wins)) FROM rune_groups),'[]'),
          'items',COALESCE((SELECT jsonb_agg(jsonb_build_object('itemId',item_id,'kind',kind,'games',games,'wins',wins)) FROM item_groups),'[]'),
          'matchups',COALESCE((SELECT jsonb_agg(jsonb_build_object('championId',champion_id,'championName',champion_name,'role',role,'games',games,'wins',wins)) FROM matchup_groups),'[]')
        )::text
        """;
    public async Task<ChampionInsightsData> ReadAsync(ChampionInsightsQuery query, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(Sql, connection) { CommandTimeout = 10 };
        command.Parameters.AddWithValue("champion", query.ChampionId);
        command.Parameters.AddWithValue("role", query.Role);
        command.Parameters.AddWithValue("patch", NpgsqlDbType.Text, (object?)query.Patch ?? DBNull.Value);
        command.Parameters.AddWithValue("queue", NpgsqlDbType.Integer, (object?)query.QueueId ?? DBNull.Value);
        command.Parameters.AddWithValue("region", NpgsqlDbType.Text, (object?)query.Region ?? DBNull.Value);
        var json = (string)(await command.ExecuteScalarAsync(cancellationToken))!;
        return JsonSerializer.Deserialize<ChampionInsightsData>(json, JsonOptions)!;
    }
}
