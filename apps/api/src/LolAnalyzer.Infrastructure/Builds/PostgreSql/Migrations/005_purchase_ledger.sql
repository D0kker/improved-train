CREATE TABLE build_intelligence.item_catalog (
 patch text NOT NULL, item_id integer NOT NULL, data_version text NOT NULL,
 item_name text NOT NULL, component_ids jsonb NOT NULL, upgrade_ids jsonb NOT NULL,
 item_kind text NOT NULL, PRIMARY KEY(patch,item_id));
-- Preserve the existing view contract and append explicit ledger fields.
CREATE OR REPLACE VIEW build_intelligence.v_champion_build_order AS
 SELECT o.match_id,o.participant_id,o.champion_id,o.role,o.patch,o.queue_id,o.game_type,e.event_id,e.timestamp_ms,
 e.item_id,e.event_type,e.before_item_id,e.after_item_id,
 count(*) FILTER(WHERE e.event_type='ITEM_PURCHASED') OVER(PARTITION BY o.match_id,o.participant_id ORDER BY e.timestamp_ms,e.event_id) AS acquisition_order,
 (e.details->>'revertedBySourceOrder')::bigint AS reverted_by_source_order,
 CASE WHEN e.event_type='ITEM_PURCHASED' AND e.details ? 'revertedBySourceOrder' THEN e.details->>'revertedBySourceOrder' IS NOT NULL ELSE NULL END AS purchase_reverted,
 e.timestamp_ms/60000 AS minute, (e.timestamp_ms/1000)%60 AS second,
 row_number() OVER(PARTITION BY o.match_id,o.participant_id ORDER BY e.timestamp_ms,e.event_id) AS event_sequence,
 c.item_name,c.item_kind,c.component_ids,c.upgrade_ids,c.data_version AS item_data_version
 FROM build_intelligence.v_observations o JOIN build_intelligence.timeline_events e USING(match_id,participant_id)
 LEFT JOIN build_intelligence.item_catalog c ON c.patch=o.patch AND c.item_id=e.item_id
 WHERE o.timeline_complete AND e.event_type IN ('ITEM_PURCHASED','ITEM_SOLD','ITEM_UNDO','ITEM_DESTROYED','ITEM_TRANSFORM','ITEM_UPGRADE');
