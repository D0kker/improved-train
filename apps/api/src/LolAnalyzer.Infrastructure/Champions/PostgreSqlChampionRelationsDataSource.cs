using System.Text.Json;
using LolAnalyzer.Application.Champions;
using Npgsql;
using NpgsqlTypes;

namespace LolAnalyzer.Infrastructure.Champions;

public sealed class PostgreSqlChampionRelationsDataSource(NpgsqlDataSource source)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public const string Sql = ChampionObservationSql.ContextPrefix + """
        , participants AS MATERIALIZED (
          SELECT p.match_id,p.participant_id,p.team_id,p.champion_id,p.won,p.lane_opponent_participant_id,
            m.patch,m.queue_id,m.region,
            CASE upper(trim(p.role)) WHEN 'MID' THEN 'MIDDLE' WHEN 'ADC' THEN 'BOTTOM' WHEN 'BOT' THEN 'BOTTOM'
              WHEN 'SUPPORT' THEN 'UTILITY' ELSE upper(trim(p.role)) END AS role
          FROM build_intelligence.participants p JOIN contexts m USING(match_id) CROSS JOIN selected_context s
          WHERE m.patch IS NOT DISTINCT FROM s.patch AND m.queue_id IS NOT DISTINCT FROM s.queue_id
            AND (@region IS NULL OR m.region=@region)
        ), numbered AS MATERIALIZED (
          SELECT p.*,count(*) OVER(PARTITION BY match_id,team_id,role) AS role_count FROM participants p
          WHERE role IN ('TOP','JUNGLE','MIDDLE','BOTTOM','UTILITY') AND team_id>0
        ), rosters AS MATERIALIZED (
          SELECT p.*,
            count(*) FILTER(WHERE champion_id=@champion AND role=@role) OVER team_match AS anchor_count,
            max(participant_id) FILTER(WHERE champion_id=@champion AND role=@role AND role_count=1 AND won IS NOT NULL)
              OVER team_match AS anchor_id,
            max(team_id) FILTER(WHERE champion_id=@champion AND role=@role) OVER team_match AS anchor_team,
            max(lane_opponent_participant_id) FILTER(WHERE champion_id=@champion AND role=@role) OVER team_match AS anchor_opponent,
            bool_or(won) FILTER(WHERE champion_id=@champion AND role=@role) OVER team_match AS anchor_won
          FROM numbered p WINDOW team_match AS (PARTITION BY match_id)
        ), rivals AS MATERIALIZED (
          SELECT champion_id,role,count(*)::int AS games,count(*) FILTER(WHERE anchor_won)::int AS wins
          FROM rosters WHERE anchor_count=1 AND anchor_id IS NOT NULL AND role_count=1 AND champion_id>0
            AND participant_id=anchor_opponent AND lane_opponent_participant_id=anchor_id
            AND team_id<>anchor_team AND role=@role AND won<>anchor_won
          GROUP BY champion_id,role
        ), allies AS (
          SELECT champion_id,role,count(*)::int AS games,count(*) FILTER(WHERE anchor_won)::int AS wins
          FROM rosters WHERE anchor_count=1 AND anchor_id IS NOT NULL AND role_count=1 AND champion_id>0
            AND participant_id<>anchor_id AND team_id=anchor_team AND role<>@role AND won=anchor_won
          GROUP BY champion_id,role
        ), ally_baselines AS MATERIALIZED (
          SELECT champion_id,role,count(*)::int AS games,count(*) FILTER(WHERE won)::int AS wins
          FROM numbered WHERE role_count=1 AND won IS NOT NULL
          GROUP BY champion_id,role
        ), anchor_results AS MATERIALIZED (
          SELECT DISTINCT match_id,anchor_won FROM rosters
          WHERE anchor_count=1 AND anchor_id IS NOT NULL AND anchor_won IS NOT NULL
        )
        SELECT jsonb_build_object(
          'patch',(SELECT patch FROM selected_context),'queueId',(SELECT queue_id FROM selected_context),
          'games',(SELECT count(*) FROM anchor_results),
          'wins',(SELECT count(*) FILTER(WHERE anchor_won) FROM anchor_results),
          'directObservations',(SELECT COALESCE(sum(games),0) FROM rivals),
          'rivals',COALESCE((SELECT jsonb_agg(jsonb_build_object('championId',champion_id,'championName','#'||champion_id,
            'role',role,'games',games,'wins',wins,'baselineGames',0,'baselineWins',0)) FROM rivals),'[]'),
          'allies',COALESCE((SELECT jsonb_agg(jsonb_build_object('championId',a.champion_id,'championName','#'||a.champion_id,
            'role',a.role,'games',a.games,'wins',a.wins,'baselineGames',b.games,'baselineWins',b.wins))
            FROM allies a JOIN ally_baselines b USING(champion_id,role)),'[]'))::text
        """;

    public async Task<ChampionRelationsData> ReadAsync(ChampionInsightsQuery query, CancellationToken cancellationToken)
    {
        await using var command = source.CreateCommand(Sql);
        command.CommandTimeout = 10;
        command.Parameters.AddWithValue("champion", query.ChampionId);
        command.Parameters.AddWithValue("role", query.Role);
        command.Parameters.AddWithValue("patch", NpgsqlDbType.Text, (object?)query.Patch ?? DBNull.Value);
        command.Parameters.AddWithValue("queue", NpgsqlDbType.Integer, (object?)query.QueueId ?? DBNull.Value);
        command.Parameters.AddWithValue("region", NpgsqlDbType.Text, (object?)query.Region ?? DBNull.Value);
        var json = (string)(await command.ExecuteScalarAsync(cancellationToken))!;
        return JsonSerializer.Deserialize<ChampionRelationsData>(json, JsonOptions)!;
    }
}
