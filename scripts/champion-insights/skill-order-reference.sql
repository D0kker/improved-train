-- Independent read-only audit for the verified 16.24 profiles 45/99/804.
-- Parameters follow the same champion/role/patch/queue/region context.
WITH cohort AS MATERIALIZED (
  SELECT p.match_id,p.participant_id,p.won,m.timeline_complete,
    CASE WHEN p.performance#>>'{performance,championLevel}' ~ '^(1[0-8]|[1-9])$'
      THEN (p.performance#>>'{performance,championLevel}')::int END final_level
  FROM build_intelligence.matches m JOIN build_intelligence.participants p USING(match_id)
  WHERE m.detail_complete AND NOT COALESCE(m.is_synthetic,false)
    AND m.match_id NOT LIKE 'QA-%' AND (m.expires_at IS NULL OR m.expires_at>now())
    AND m.snapshot->>'patch'=@patch AND (m.snapshot->>'queueId')::int=@queue
    AND (@region IS NULL OR m.platform_region=@region)
    AND p.champion_id=@champion AND p.won IS NOT NULL
    AND CASE upper(trim(p.role)) WHEN 'MID' THEN 'MIDDLE' WHEN 'ADC' THEN 'BOTTOM'
      WHEN 'BOT' THEN 'BOTTOM' WHEN 'SUPPORT' THEN 'UTILITY'
      WHEN 'TOP' THEN 'TOP' WHEN 'JUNGLE' THEN 'JUNGLE' WHEN 'MIDDLE' THEN 'MIDDLE'
      WHEN 'BOTTOM' THEN 'BOTTOM' WHEN 'UTILITY' THEN 'UTILITY' ELSE 'UNKNOWN' END=@role
), raw_events AS (
  SELECT c.match_id,c.participant_id,e.timestamp_ms,e.event_id,e.details,
    CASE WHEN e.details->>'sourceOrder' ~ '^[0-9]{1,18}$' THEN (e.details->>'sourceOrder')::bigint END source_order,
    CASE WHEN e.details->>'skillSlot' ~ '^[1-4]$' THEN (e.details->>'skillSlot')::int END slot
  FROM cohort c JOIN build_intelligence.timeline_events e USING(match_id,participant_id)
  WHERE e.event_type='SKILL_LEVEL_UP'
), ordered_events AS (
  SELECT match_id,participant_id,source_order,min(event_id) event_id,
    min(timestamp_ms) timestamp_ms,min(slot) slot,
    (array_agg(details ORDER BY event_id))[1] details,
    count(DISTINCT jsonb_build_array(timestamp_ms,slot,details->>'levelUpType',details->>'participantId'))=1 source_valid
  FROM raw_events GROUP BY match_id,participant_id,source_order
), sequences AS (
  SELECT c.match_id,c.participant_id,c.won,c.timeline_complete,c.final_level,
    array_agg(e.slot ORDER BY e.timestamp_ms,e.source_order,e.event_id)
      FILTER(WHERE e.details->>'levelUpType'='NORMAL') seq,
    count(*)FILTER(WHERE e.details->>'levelUpType'='NORMAL' AND e.slot=1) q,
    count(*)FILTER(WHERE e.details->>'levelUpType'='NORMAL' AND e.slot=2) w,
    count(*)FILTER(WHERE e.details->>'levelUpType'='NORMAL' AND e.slot=3) e,
    count(*)FILTER(WHERE e.details->>'levelUpType'='NORMAL' AND e.slot=4) r,
    bool_and(e.event_id>=0 AND e.source_order IS NOT NULL AND e.source_valid AND e.timestamp_ms>=0
      AND e.details->>'participantId'=c.participant_id::text
      AND e.details->>'levelUpType' IN('NORMAL','EVOLVE')
      AND (e.details->>'levelUpType'<>'NORMAL' OR e.slot IS NOT NULL)) provenance_valid,
    count(e.event_id)=count(DISTINCT e.source_order) distinct_sources
  FROM cohort c LEFT JOIN ordered_events e USING(match_id,participant_id)
  GROUP BY c.match_id,c.participant_id,c.won,c.timeline_complete,c.final_level
), valid AS MATERIALIZED (
  SELECT * FROM sequences WHERE @patch='16.24' AND @champion IN(45,99,804)
    AND timeline_complete AND provenance_valid AND distinct_sources
    AND cardinality(seq)=final_level
    AND greatest(q,w,e)<=least(5,(final_level+1)/2)
    AND r<=CASE WHEN final_level<6 THEN 0 WHEN final_level<11 THEN 1 WHEN final_level<16 THEN 2 ELSE 3 END
    AND (final_level<18 OR (q=5 AND w=5 AND e=5 AND r=3))
), configurations AS (
  SELECT horizon,v.seq[1:horizon] prefix,count(*) observations,count(*)FILTER(WHERE won) wins
  FROM valid v CROSS JOIN generate_series(1,18) horizon WHERE cardinality(v.seq)>=horizon
  GROUP BY horizon,v.seq[1:horizon] HAVING count(*)>=2
), selected AS (
  SELECT *, (SELECT count(*) FROM valid v WHERE cardinality(v.seq)>=horizon) eligible
  FROM configurations ORDER BY horizon DESC,observations DESC,array_to_string(prefix,',') COLLATE "C" LIMIT 1
)
SELECT jsonb_build_object(
  'totalObservations',(SELECT count(*) FROM cohort),
  'timelineObservations',(SELECT count(*) FROM cohort WHERE timeline_complete),
  'validObservations',(SELECT count(*) FROM valid),
  'completeObservations',(SELECT count(*) FROM valid WHERE cardinality(seq)=18),
  'prefix',(SELECT to_jsonb(prefix) FROM selected),
  'prefixLength',(SELECT horizon FROM selected),
  'observations',(SELECT observations FROM selected),
  'wins',(SELECT wins FROM selected),
  'eligibleObservations',(SELECT eligible FROM selected),
  'winRate',(SELECT 100.0*wins/observations FROM selected),
  'pickRate',(SELECT 100.0*observations/eligible FROM selected)
);
