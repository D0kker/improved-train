\timing on
-- Run ONLY in improved_train_test, inside transaction so fixtures are removed.
DO $$ BEGIN IF current_database() NOT LIKE '%\_test' THEN RAISE EXCEPTION 'Dedicated test database required'; END IF; END $$;
BEGIN;
INSERT INTO build_intelligence.matches(match_id,platform_region,schema_version,detail_complete,timeline_complete,captured_at,expires_at,snapshot)
SELECT 'TESTVOLUME-'||g,'la1','test',true,true,now(),now()+interval '30 days',jsonb_build_object('patch','16.24','gameType','MATCHED_GAME','queueId',420,'gameEndTimestamp',now()) FROM generate_series(1,1000) g;
INSERT INTO build_intelligence.players(puuid,puuid_hash) SELECT 'volume-'||g,'volume-'||g FROM generate_series(1,10) g;
INSERT INTO build_intelligence.teams SELECT 'TESTVOLUME-'||g,t,'{}'::jsonb FROM generate_series(1,1000) g CROSS JOIN (VALUES(100),(200)) t(t);
INSERT INTO build_intelligence.participants(match_id,participant_id,puuid,team_id,champion_id,role,won,performance,runes,inventory)
SELECT 'TESTVOLUME-'||g,p,'volume-'||p,CASE WHEN p<=5 THEN 100 ELSE 200 END,p,'TOP',p<=5,'{"kills":3,"deaths":2,"assists":4}', '{}','[1001,2003,0,0,0,0,3340]' FROM generate_series(1,1000) g CROSS JOIN generate_series(1,10) p;
INSERT INTO build_intelligence.timeline_events SELECT 'TESTVOLUME-'||g,e,e*1000,(e%10)+1,'ITEM_PURCHASED',1001,NULL,NULL,'{}' FROM generate_series(1,1000) g CROSS JOIN generate_series(1,100) e;
ANALYZE build_intelligence.matches; ANALYZE build_intelligence.participants;
EXPLAIN (ANALYZE,BUFFERS) SELECT * FROM build_intelligence.v_champion_winrate;
EXPLAIN (ANALYZE,BUFFERS) SELECT * FROM build_intelligence.participants WHERE match_id='TESTVOLUME-1';
SELECT relname,pg_total_relation_size(relid) AS bytes FROM pg_catalog.pg_statio_user_tables WHERE schemaname='build_intelligence';
ROLLBACK;
