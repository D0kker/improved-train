namespace LolAnalyzer.Infrastructure.Champions;

public static class ChampionObservationSql
{
    public const string ContextPrefix = """
        WITH contexts AS MATERIALIZED (
          SELECT match_id, NULLIF(snapshot->>'patch','') AS patch,
                 CASE WHEN snapshot->>'durationSeconds' ~ '^[1-9][0-9]{0,5}$' THEN (snapshot->>'durationSeconds')::integer END AS duration_seconds,
                 NULLIF(snapshot->>'queueId','')::integer AS queue_id, platform_region AS region
          FROM build_intelligence.matches m
          WHERE (expires_at IS NULL OR expires_at > now())
            AND COALESCE((to_jsonb(m)->>'is_synthetic')::boolean,false)=false
            AND m.detail_complete AND m.match_id NOT LIKE 'QA-%'
        ), selected_patch AS (
          SELECT CASE WHEN @patch='unknown' THEN NULL ELSE COALESCE(@patch,
            (SELECT patch FROM contexts ORDER BY string_to_array(patch,'.')::int[] DESC NULLS LAST LIMIT 1)) END AS patch
        ), selected_context AS (
          SELECT s.patch, COALESCE(@queue,(SELECT min(queue_id) FROM contexts c
            WHERE c.patch IS NOT DISTINCT FROM s.patch)) AS queue_id FROM selected_patch s
        )
        """;
    public const string Prefix = ContextPrefix + """
        , observations AS MATERIALIZED (
          SELECT p.match_id,p.participant_id,p.team_id,p.lane_opponent_participant_id,p.runes,p.inventory,p.champion_id,p.won,m.duration_seconds,NULLIF(p.performance->>'championName','') AS champion_name,
            CASE upper(trim(p.role)) WHEN 'MID' THEN 'MIDDLE' WHEN 'ADC' THEN 'BOTTOM'
              WHEN 'BOT' THEN 'BOTTOM' WHEN 'SUPPORT' THEN 'UTILITY'
              WHEN 'TOP' THEN 'TOP' WHEN 'JUNGLE' THEN 'JUNGLE' WHEN 'MIDDLE' THEN 'MIDDLE'
              WHEN 'BOTTOM' THEN 'BOTTOM' WHEN 'UTILITY' THEN 'UTILITY' ELSE 'UNKNOWN' END AS normalized_role
          FROM build_intelligence.participants p JOIN contexts m USING(match_id) CROSS JOIN selected_context s
          WHERE p.won IS NOT NULL AND m.patch IS NOT DISTINCT FROM s.patch
            AND m.queue_id IS NOT DISTINCT FROM s.queue_id AND (@region IS NULL OR m.region=@region)

        )
        """;
}
