-- Agregados de cobertura para PR 4. No devuelve identidades de jugadores.
-- Ejecutar contra el PostgreSQL de validación existente; no hay DDL.
BEGIN TRANSACTION READ ONLY;

WITH contexts AS (
  SELECT match_id,
         NULLIF(snapshot->>'patch', '') AS patch,
         NULLIF(snapshot->>'queueId', '')::integer AS queue_id,
         platform_region AS region
  FROM build_intelligence.matches
  WHERE (expires_at IS NULL OR expires_at > now())
    AND COALESCE(is_synthetic, false) = false
    AND detail_complete
    AND match_id NOT LIKE 'QA-%'
), raw_participants AS (
  SELECT p.match_id, p.participant_id, p.team_id, p.champion_id,
         p.lane_opponent_participant_id, p.won,
         c.patch, c.queue_id, c.region,
         CASE upper(trim(p.role))
           WHEN 'MID' THEN 'MIDDLE'
           WHEN 'ADC' THEN 'BOTTOM'
           WHEN 'BOT' THEN 'BOTTOM'
           WHEN 'SUPPORT' THEN 'UTILITY'
           ELSE upper(trim(p.role))
         END AS role
  FROM build_intelligence.participants p
  JOIN contexts c USING (match_id)
  WHERE p.won IS NOT NULL AND p.team_id > 0
), participants AS (
  SELECT rp.*,
         count(*) OVER (PARTITION BY match_id, team_id, role) AS role_count
  FROM raw_participants rp
  WHERE role IN ('TOP', 'JUNGLE', 'MIDDLE', 'BOTTOM', 'UTILITY')
), direct AS (
  SELECT a.match_id, a.participant_id, a.champion_id, a.role,
         a.lane_opponent_participant_id, a.patch, a.queue_id, a.region
  FROM participants a
  JOIN participants r
    ON r.match_id = a.match_id
   AND r.participant_id = a.lane_opponent_participant_id
  JOIN participants reciprocal
    ON reciprocal.match_id = a.match_id
   AND reciprocal.participant_id = r.lane_opponent_participant_id
  WHERE a.role_count = 1
    AND a.lane_opponent_participant_id IS NOT NULL
    AND r.team_id <> a.team_id
    AND r.role = a.role
    AND r.role_count = 1
    AND reciprocal.participant_id = a.participant_id
)
SELECT 'corpus_matches' AS metric, count(*)::text AS value FROM contexts
UNION ALL SELECT 'eligible_role_participants', count(*)::text FROM participants
UNION ALL SELECT 'participants_with_opponent_reference', count(*)::text
  FROM participants WHERE lane_opponent_participant_id IS NOT NULL
UNION ALL SELECT 'valid_reciprocal_direct_rivals', count(*)::text FROM direct
UNION ALL SELECT 'valid_direct_percent_of_referenced',
  round(100.0 * (SELECT count(*) FROM direct) /
    NULLIF((SELECT count(*) FROM participants WHERE lane_opponent_participant_id IS NOT NULL), 0), 2)::text
UNION ALL SELECT 'distinct_patch_queue_region_contexts',
  count(DISTINCT (patch, queue_id, region))::text FROM contexts;

WITH contexts AS (
  SELECT match_id, NULLIF(snapshot->>'patch', '') AS patch,
         NULLIF(snapshot->>'queueId', '')::integer AS queue_id, platform_region AS region
  FROM build_intelligence.matches
  WHERE (expires_at IS NULL OR expires_at > now())
    AND COALESCE(is_synthetic, false) = false AND detail_complete AND match_id NOT LIKE 'QA-%'
), participants AS (
  SELECT p.match_id, p.participant_id, p.team_id, p.champion_id, p.won,
         p.lane_opponent_participant_id, c.patch, c.queue_id, c.region,
         CASE upper(trim(p.role)) WHEN 'MID' THEN 'MIDDLE' WHEN 'ADC' THEN 'BOTTOM'
           WHEN 'BOT' THEN 'BOTTOM' WHEN 'SUPPORT' THEN 'UTILITY' ELSE upper(trim(p.role)) END AS role
  FROM build_intelligence.participants p JOIN contexts c USING (match_id)
  WHERE p.won IS NOT NULL AND p.team_id > 0
)
SELECT 'patch' AS dimension, COALESCE(patch, 'unknown') AS value,
       count(DISTINCT match_id) AS matches, count(*) AS participants
FROM participants GROUP BY patch
UNION ALL
SELECT 'queue', COALESCE(queue_id::text, 'unknown'), count(DISTINCT match_id), count(*)
FROM participants GROUP BY queue_id
UNION ALL
SELECT 'region', COALESCE(region, 'unknown'), count(DISTINCT match_id), count(*)
FROM participants GROUP BY region
UNION ALL
SELECT 'role', role, count(DISTINCT match_id), count(*)
FROM participants WHERE role IN ('TOP', 'JUNGLE', 'MIDDLE', 'BOTTOM', 'UTILITY') GROUP BY role
ORDER BY dimension, value;

WITH contexts AS (
  SELECT match_id, NULLIF(snapshot->>'patch', '') AS patch,
         NULLIF(snapshot->>'queueId', '')::integer AS queue_id, platform_region AS region
  FROM build_intelligence.matches
  WHERE (expires_at IS NULL OR expires_at > now())
    AND COALESCE(is_synthetic, false) = false AND detail_complete AND match_id NOT LIKE 'QA-%'
), raw_participants AS (
  SELECT p.match_id, p.participant_id, p.team_id, p.champion_id, p.won,
         p.lane_opponent_participant_id,
         CASE upper(trim(p.role)) WHEN 'MID' THEN 'MIDDLE' WHEN 'ADC' THEN 'BOTTOM'
           WHEN 'BOT' THEN 'BOTTOM' WHEN 'SUPPORT' THEN 'UTILITY' ELSE upper(trim(p.role)) END AS role
  FROM build_intelligence.participants p JOIN contexts c USING (match_id)
  WHERE p.won IS NOT NULL AND p.team_id > 0
), participants AS (
  SELECT rp.*, count(*) OVER (PARTITION BY match_id, team_id, role) AS role_count
  FROM raw_participants rp
  WHERE role IN ('TOP', 'JUNGLE', 'MIDDLE', 'BOTTOM', 'UTILITY')
), refs(champion_id, role) AS (
  VALUES (804, 'BOTTOM'), (99, 'UTILITY'), (45, 'MIDDLE'), (86, 'TOP'), (64, 'JUNGLE')
), anchors AS (
  SELECT p.* FROM participants p JOIN refs r USING (champion_id, role)
  WHERE role_count = 1
    AND (SELECT count(*) FROM participants duplicate
         WHERE duplicate.match_id = p.match_id
           AND duplicate.champion_id = p.champion_id AND duplicate.role = p.role) = 1
), direct AS (
  SELECT a.match_id, a.champion_id AS anchor_champion, a.role AS anchor_role,
         r.champion_id AS related_champion, r.role AS related_role
  FROM anchors a
  JOIN participants r ON r.match_id = a.match_id AND r.participant_id = a.lane_opponent_participant_id
  JOIN participants reciprocal ON reciprocal.match_id = a.match_id
    AND reciprocal.participant_id = r.lane_opponent_participant_id
  WHERE a.lane_opponent_participant_id IS NOT NULL
    AND r.team_id <> a.team_id AND r.role = a.role AND r.role_count = 1
    AND reciprocal.participant_id = a.participant_id
), allies AS (
  SELECT a.match_id, a.champion_id AS anchor_champion, a.role AS anchor_role,
         t.champion_id AS related_champion, t.role AS related_role
  FROM anchors a JOIN participants t ON t.match_id = a.match_id AND t.team_id = a.team_id
  WHERE t.participant_id <> a.participant_id AND t.role <> a.role AND t.role_count = 1
    AND t.champion_id > 0
), pairs AS (
  SELECT 'rival' AS relation, anchor_champion, anchor_role, related_champion, related_role,
         count(*)::integer AS games
  FROM direct GROUP BY 1, 2, 3, 4, 5
  UNION ALL
  SELECT 'ally', anchor_champion, anchor_role, related_champion, related_role,
         count(*)::integer
  FROM allies GROUP BY 1, 2, 3, 4, 5
)
SELECT relation, anchor_champion, anchor_role, related_role,
       count(*) AS pairs,
       count(*) FILTER (WHERE games >= 3) AS pairs_ge_3,
       count(*) FILTER (WHERE games >= 5) AS pairs_ge_5,
       count(*) FILTER (WHERE games >= 10) AS pairs_ge_10,
       count(*) FILTER (WHERE games >= 20) AS pairs_ge_20,
       count(*) FILTER (WHERE games >= 30) AS pairs_ge_30,
       min(games) AS min_games,
       percentile_cont(0.5) WITHIN GROUP (ORDER BY games) AS median_games,
       max(games) AS max_games
FROM pairs
GROUP BY relation, anchor_champion, anchor_role, related_role
ORDER BY relation, anchor_champion, related_role;

ROLLBACK;
