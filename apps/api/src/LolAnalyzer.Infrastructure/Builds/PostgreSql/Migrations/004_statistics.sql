ALTER TABLE build_intelligence.matches ADD COLUMN is_synthetic boolean NOT NULL DEFAULT false;
UPDATE build_intelligence.matches SET is_synthetic=true WHERE match_id LIKE 'QA-%';
CREATE INDEX ix_matches_expiry ON build_intelligence.matches(expires_at) WHERE expires_at IS NOT NULL;
CREATE VIEW build_intelligence.v_observations AS
 SELECT p.*, m.snapshot->>'patch' AS patch, m.snapshot->>'gameType' AS game_type,
 (m.snapshot->>'queueId')::integer AS queue_id, (m.snapshot->>'gameEndTimestamp')::timestamptz AS played_at,
 m.timeline_complete, (p.performance->>'kills')::integer AS kills,
 (p.performance->>'deaths')::integer AS deaths, (p.performance->>'assists')::integer AS assists
 FROM build_intelligence.participants p JOIN build_intelligence.matches m USING(match_id)
 WHERE NOT m.is_synthetic AND m.match_id NOT LIKE 'QA-%' AND m.detail_complete
 AND (m.expires_at IS NULL OR m.expires_at>now());
CREATE VIEW build_intelligence.v_champion_winrate AS SELECT champion_id,patch,game_type,queue_id, count(*) AS sample_size, count(*) FILTER(WHERE won) AS wins, count(*) FILTER(WHERE NOT won) AS losses, avg(won::int)*100 AS winrate, avg((kills+assists)::numeric/nullif(deaths,0)) AS kda, avg(timeline_complete::int) AS timeline_coverage FROM build_intelligence.v_observations GROUP BY champion_id,patch,game_type,queue_id;
CREATE VIEW build_intelligence.v_champion_role_winrate AS SELECT champion_id,role,patch,game_type,queue_id, count(*) AS sample_size, count(*) FILTER(WHERE won) AS wins, count(*) FILTER(WHERE NOT won) AS losses, avg(won::int)*100 AS winrate, avg((kills+assists)::numeric/nullif(deaths,0)) AS kda, avg(timeline_complete::int) AS timeline_coverage FROM build_intelligence.v_observations GROUP BY champion_id,role,patch,game_type,queue_id;
CREATE VIEW build_intelligence.v_player_stats AS SELECT puuid,champion_id,role,patch,game_type,queue_id, count(*) AS sample_size, count(*) FILTER(WHERE won) AS wins, count(*) FILTER(WHERE NOT won) AS losses, avg(won::int)*100 AS winrate, avg((kills+assists)::numeric/nullif(deaths,0)) AS kda, avg(timeline_complete::int) AS timeline_coverage FROM build_intelligence.v_observations GROUP BY puuid,champion_id,role,patch,game_type,queue_id;
CREATE VIEW build_intelligence.v_champion_matchups AS
 SELECT a.champion_id,a.role,a.patch,a.game_type,a.queue_id,b.champion_id AS opponent_champion_id,
 count(*) AS sample_size,avg(a.won::int)*100 AS winrate,avg(a.timeline_complete::int) AS timeline_coverage
 FROM build_intelligence.v_observations a JOIN build_intelligence.v_observations b
 ON a.match_id=b.match_id AND a.lane_opponent_participant_id=b.participant_id
 GROUP BY a.champion_id,a.role,a.patch,a.game_type,a.queue_id,b.champion_id;
CREATE VIEW build_intelligence.v_champion_items AS
 SELECT champion_id,role,patch,game_type,queue_id,item.value AS item_id,count(*) AS sample_size,avg(won::int)*100 AS winrate
 FROM build_intelligence.v_observations CROSS JOIN LATERAL
 (SELECT DISTINCT value FROM jsonb_array_elements_text(inventory) WHERE value <> '0') item
 GROUP BY champion_id,role,patch,game_type,queue_id,item.value;
CREATE VIEW build_intelligence.v_champion_runes AS
 SELECT champion_id,role,patch,game_type,queue_id,runes,count(*) AS sample_size,avg(won::int)*100 AS winrate
 FROM build_intelligence.v_observations WHERE runes IS NOT NULL
 GROUP BY champion_id,role,patch,game_type,queue_id,runes;
CREATE VIEW build_intelligence.v_champion_builds AS
 SELECT champion_id,role,patch,game_type,queue_id,inventory,count(*) AS sample_size,avg(won::int)*100 AS winrate
 FROM build_intelligence.v_observations GROUP BY champion_id,role,patch,game_type,queue_id,inventory;
CREATE VIEW build_intelligence.v_champion_build_order AS
 SELECT o.match_id,o.participant_id,o.champion_id,o.role,o.patch,o.queue_id,o.game_type,e.event_id,e.timestamp_ms,
 e.item_id,e.event_type,e.before_item_id,e.after_item_id,
 count(*) FILTER(WHERE e.event_type='ITEM_PURCHASED') OVER(PARTITION BY o.match_id,o.participant_id ORDER BY e.timestamp_ms,e.event_id) AS acquisition_order
 FROM build_intelligence.v_observations o JOIN build_intelligence.timeline_events e USING(match_id,participant_id)
 WHERE o.timeline_complete AND e.event_type IN ('ITEM_PURCHASED','ITEM_SOLD','ITEM_UNDO','ITEM_DESTROYED');
CREATE VIEW build_intelligence.v_player_synergies AS SELECT a.puuid,b.puuid AS other_puuid,a.patch,a.game_type,a.queue_id,
 count(*) AS sample_size,avg(a.won::int)*100 AS winrate FROM build_intelligence.v_observations a
 JOIN build_intelligence.v_observations b ON a.match_id=b.match_id AND a.participant_id<>b.participant_id AND a.team_id=b.team_id
 GROUP BY a.puuid,b.puuid,a.patch,a.game_type,a.queue_id;
CREATE VIEW build_intelligence.v_player_rivals AS SELECT a.puuid,b.puuid AS other_puuid,a.patch,a.game_type,a.queue_id,
 count(*) AS sample_size,avg(a.won::int)*100 AS winrate FROM build_intelligence.v_observations a
 JOIN build_intelligence.v_observations b ON a.match_id=b.match_id AND a.participant_id<>b.participant_id AND a.team_id<>b.team_id
 GROUP BY a.puuid,b.puuid,a.patch,a.game_type,a.queue_id;
CREATE VIEW build_intelligence.v_capture_status AS SELECT m.match_id,m.detail_complete,m.timeline_complete,
 m.captured_at,m.expires_at,j.state,j.attempts,j.updated_at,
 (SELECT count(*) FROM build_intelligence.participants p WHERE p.match_id=m.match_id) AS participants,
 (SELECT count(*) FROM build_intelligence.timeline_events e WHERE e.match_id=m.match_id) AS events
 FROM build_intelligence.matches m LEFT JOIN build_intelligence.capture_jobs j USING(match_id)
 WHERE NOT m.is_synthetic AND m.match_id NOT LIKE 'QA-%';
