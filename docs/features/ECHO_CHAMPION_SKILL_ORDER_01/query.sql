-- Canonical Champion Insights query, source snapshot for this feature.
-- Npgsql parameters: @champion int, @role text, @patch text?, @queue int?, @region text?, @window int milliseconds.

        WITH contexts AS MATERIALIZED (
          SELECT match_id, NULLIF(snapshot->>'patch','') AS patch,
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
        ), observations AS MATERIALIZED (
          SELECT p.match_id,p.participant_id,p.team_id,p.lane_opponent_participant_id,p.runes,p.inventory,p.champion_id,p.won,NULLIF(p.performance->>'championName','') AS champion_name,
            CASE upper(trim(p.role)) WHEN 'MID' THEN 'MIDDLE' WHEN 'ADC' THEN 'BOTTOM'
              WHEN 'BOT' THEN 'BOTTOM' WHEN 'SUPPORT' THEN 'UTILITY'
              WHEN 'TOP' THEN 'TOP' WHEN 'JUNGLE' THEN 'JUNGLE' WHEN 'MIDDLE' THEN 'MIDDLE'
              WHEN 'BOTTOM' THEN 'BOTTOM' WHEN 'UTILITY' THEN 'UTILITY' ELSE 'UNKNOWN' END AS normalized_role
          FROM build_intelligence.participants p JOIN contexts m USING(match_id) CROSS JOIN selected_context s
          WHERE p.won IS NOT NULL AND m.patch IS NOT DISTINCT FROM s.patch
            AND m.queue_id IS NOT DISTINCT FROM s.queue_id AND (@region IS NULL OR m.region=@region)

        )

        , selected AS MATERIALIZED (
          SELECT o.*,m.timeline_complete AS equipment_timeline_complete
          FROM observations o JOIN build_intelligence.matches m USING(match_id)
          WHERE champion_id=@champion AND normalized_role=@role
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
        , equipment_catalog AS MATERIALIZED (
          SELECT c.* FROM build_intelligence.item_catalog c WHERE c.patch=(SELECT patch FROM selected_context)
        ), equipment_frames AS (
          SELECT a.match_id,a.participant_id,min(f.timestamp_ms)=0 AND max(f.timestamp_ms)>=@window AS initial_covered
          FROM selected a JOIN build_intelligence.participant_frames f USING(match_id,participant_id)
          GROUP BY a.match_id,a.participant_id
        ), equipment_events AS MATERIALIZED (
          SELECT e.* FROM selected a JOIN build_intelligence.timeline_events e USING(match_id,participant_id)
          WHERE e.event_type IN ('ITEM_PURCHASED','ITEM_SOLD','ITEM_UNDO','ITEM_DESTROYED','ITEM_TRANSFORM','ITEM_UPGRADE')
        ), equipment_event_groups AS (
          SELECT e.match_id,e.participant_id,
            COALESCE(jsonb_agg(jsonb_build_object(
              'timestampMilliseconds',e.timestamp_ms,'eventId',e.event_id,'eventType',e.event_type,
              'itemId',e.item_id,'beforeItemId',e.before_item_id,'afterItemId',e.after_item_id,
              'isPartial',COALESCE(e.details->>'isPartial','true')<>'false') ORDER BY e.timestamp_ms,e.event_id)
              FILTER(WHERE e.timestamp_ms BETWEEN 0 AND @window),'[]') AS initial_events,
            bool_and(CASE WHEN e.event_type='ITEM_PURCHASED'
              THEN e.details ? 'revertedBySourceOrder' AND COALESCE(e.details->>'isPartial','true')='false'
              ELSE true END) AS purchases_verified,
            COALESCE(jsonb_agg(DISTINCT e.item_id) FILTER(WHERE e.event_type='ITEM_PURCHASED' AND e.item_id>0
              AND e.details ? 'revertedBySourceOrder' AND e.details->>'revertedBySourceOrder' IS NULL
              AND COALESCE(e.details->>'isPartial','true')='false'),'[]') AS purchased_ids,
            COALESCE(jsonb_agg(DISTINCT e.item_id) FILTER(WHERE e.item_id>0
              AND COALESCE(e.details->>'isPartial','true')='false' AND
              (e.event_type IN ('ITEM_SOLD','ITEM_DESTROYED','ITEM_TRANSFORM','ITEM_UPGRADE') OR
                (e.event_type='ITEM_PURCHASED' AND e.details ? 'revertedBySourceOrder' AND e.details->>'revertedBySourceOrder' IS NULL))),'[]') AS observed_ids,
            COALESCE(jsonb_agg(DISTINCT e.before_item_id) FILTER(WHERE e.before_item_id>0
              AND e.event_type IN ('ITEM_TRANSFORM','ITEM_UPGRADE') AND COALESCE(e.details->>'isPartial','true')='false'),'[]') AS observed_before_ids,
            COALESCE(jsonb_agg(DISTINCT e.after_item_id) FILTER(WHERE e.after_item_id>0
              AND e.event_type IN ('ITEM_TRANSFORM','ITEM_UPGRADE') AND COALESCE(e.details->>'isPartial','true')='false'),'[]') AS observed_after_ids
          FROM equipment_events e GROUP BY e.match_id,e.participant_id
        )
        , skill_event_groups AS MATERIALIZED (
          SELECT e.match_id,e.participant_id,
            jsonb_agg(jsonb_build_object(
              'timestampMilliseconds',e.timestamp_ms,'eventId',e.event_id,
              'sourceOrder',CASE WHEN e.details->>'sourceOrder' ~ '^[0-9]{1,18}$'
                AND e.details->>'participantId'=e.participant_id::text
                THEN (e.details->>'sourceOrder')::bigint END,
              'skillSlot',CASE WHEN e.details->>'skillSlot' ~ '^[1-4]$' THEN (e.details->>'skillSlot')::int END,
              'levelUpType',e.details->>'levelUpType')
              ORDER BY e.timestamp_ms,
                CASE WHEN e.details->>'sourceOrder' ~ '^[0-9]{1,18}$' THEN (e.details->>'sourceOrder')::bigint END,
                e.event_id) AS events
          FROM selected a JOIN build_intelligence.timeline_events e USING(match_id,participant_id)
          WHERE e.event_type='SKILL_LEVEL_UP'
          GROUP BY e.match_id,e.participant_id
        )
        SELECT jsonb_build_object(
          'championId',@champion,'championName',COALESCE((SELECT max(champion_name) FROM selected),'#'||@champion::text),'role',@role,
          'games',(SELECT count(*) FROM selected),'wins',(SELECT count(*) FROM selected WHERE won),
          'distinctMatches',(SELECT count(DISTINCT match_id) FROM selected),
          'patch',(SELECT patch FROM selected_context),'queueId',(SELECT queue_id FROM selected_context),'region',@region,
          'skillOrder',jsonb_build_object('observations',COALESCE((
            SELECT jsonb_agg(jsonb_build_object('won',a.won,
              'timelineComplete',a.equipment_timeline_complete,
              'finalLevel',CASE WHEN p.performance#>>'{performance,championLevel}' ~ '^(1[0-8]|[1-9])$'
                THEN (p.performance#>>'{performance,championLevel}')::int END,
              'events',COALESCE(s.events,'[]'::jsonb)))
            FROM selected a JOIN build_intelligence.participants p USING(match_id,participant_id)
            LEFT JOIN skill_event_groups s USING(match_id,participant_id)),'[]'::jsonb)),
          'equipment',jsonb_build_object(
            'startingWindowSeconds',@window/1000,
            'catalog',COALESCE((SELECT jsonb_agg(jsonb_build_object('itemId',c.item_id,'name',c.item_name,
              'dataVersion',c.data_version,'kind',c.item_kind,'componentIds',COALESCE((SELECT jsonb_agg(value::int)
                FROM jsonb_array_elements_text(CASE WHEN jsonb_typeof(c.component_ids)='array' THEN c.component_ids ELSE '[]' END) x(value)
                WHERE value ~ '^[1-9][0-9]{0,4}$'),'[]')) ORDER BY c.item_id) FROM equipment_catalog c),'[]'),
            'observations',COALESCE((SELECT jsonb_agg(jsonb_build_object('won',a.won,
              'timelineComplete',a.equipment_timeline_complete,'hasInitialFrames',COALESCE(f.initial_covered,false),
              'purchaseHistoryVerified',COALESCE(e.purchases_verified,true),'inventory',a.inventory,
              'initialEvents',COALESCE(e.initial_events,'[]'),'purchasedItemIds',COALESCE(e.purchased_ids,'[]'),
              'observedItemIds',COALESCE(e.observed_ids,'[]')||COALESCE(e.observed_before_ids,'[]')||COALESCE(e.observed_after_ids,'[]')))
              FROM selected a LEFT JOIN equipment_frames f USING(match_id,participant_id)
              LEFT JOIN equipment_event_groups e USING(match_id,participant_id)),'[]')),
          'runeObservations',(SELECT count(*) FROM rune_rows),
          'itemObservations',(SELECT count(DISTINCT (match_id,participant_id)) FROM item_rows),
          'matchupObservations',(SELECT count(*) FROM matchup_rows),
          'runes',COALESCE((SELECT jsonb_agg(jsonb_build_object('configuration',config,'games',games,'wins',wins)) FROM rune_groups),'[]'),
          'items',COALESCE((SELECT jsonb_agg(jsonb_build_object('itemId',item_id,'kind',kind,'games',games,'wins',wins)) FROM item_groups),'[]'),
          'matchups',COALESCE((SELECT jsonb_agg(jsonb_build_object('championId',champion_id,'championName',champion_name,'role',role,'games',games,'wins',wins)) FROM matchup_groups),'[]')
        )::text
        ;
