-- Independent read-only verification for the five published contexts.
-- The normalizer stores an explicit NULL reversal marker on settled purchases.
BEGIN READ ONLY;
WITH targets(champion_id, role) AS (
    VALUES (804,'BOTTOM'), (99,'UTILITY'), (45,'MIDDLE'), (86,'TOP'), (64,'JUNGLE')
), valid_elixirs(id, name) AS (
    VALUES (2138,'Elixir of Iron'), (2139,'Elixir of Sorcery'), (2140,'Elixir of Wrath')
), matches AS (
    SELECT match_id
    FROM build_intelligence.matches
    WHERE detail_complete AND timeline_complete AND NOT is_synthetic
      AND (expires_at IS NULL OR expires_at > now()) AND match_id NOT LIKE 'QA-%'
      AND snapshot->>'patch'='16.24' AND snapshot->>'queueId'='420' AND platform_region='la1'
), candidates AS (
    SELECT p.champion_id,p.match_id,p.participant_id,p.won
    FROM build_intelligence.participants p JOIN matches m USING(match_id)
    JOIN targets t ON t.champion_id=p.champion_id AND t.role=CASE upper(trim(p.role))
        WHEN 'ADC' THEN 'BOTTOM' WHEN 'BOT' THEN 'BOTTOM' WHEN 'MID' THEN 'MIDDLE'
        WHEN 'SUPPORT' THEN 'UTILITY' ELSE upper(trim(p.role)) END
    WHERE p.won IS NOT NULL
), first_purchases AS (
    SELECT p.champion_id,p.match_id,p.participant_id,p.won,e.item_id,min(e.timestamp_ms) AS timestamp_ms
    FROM candidates p JOIN build_intelligence.timeline_events e USING(match_id,participant_id)
    JOIN build_intelligence.item_catalog c ON c.patch='16.24' AND c.item_id=e.item_id AND c.item_kind='consumable'
    JOIN valid_elixirs v ON v.id=c.item_id AND v.name=c.item_name
    WHERE e.event_type='ITEM_PURCHASED' AND e.details->>'isPartial'='false'
      AND e.details ? 'revertedBySourceOrder' AND e.details->>'revertedBySourceOrder' IS NULL
      AND NOT EXISTS (
          SELECT 1 FROM build_intelligence.timeline_events u
          WHERE (u.match_id,u.participant_id)=(p.match_id,p.participant_id) AND u.event_type='ITEM_PURCHASED'
            AND (NOT u.details ? 'revertedBySourceOrder' OR u.details->>'isPartial' IS DISTINCT FROM 'false'))
    GROUP BY p.champion_id,p.match_id,p.participant_id,p.won,e.item_id
), denominators AS (
    SELECT champion_id,count(DISTINCT (match_id,participant_id)) AS eligible FROM first_purchases GROUP BY champion_id
)
SELECT f.champion_id,f.item_id,d.eligible,count(*) AS observations,count(*) FILTER(WHERE f.won) AS wins,
       percentile_cont(.5) WITHIN GROUP(ORDER BY f.timestamp_ms / 1000.0) AS median_seconds
FROM first_purchases f JOIN denominators d USING(champion_id)
GROUP BY f.champion_id,f.item_id,d.eligible ORDER BY f.champion_id,f.item_id;
ROLLBACK;
