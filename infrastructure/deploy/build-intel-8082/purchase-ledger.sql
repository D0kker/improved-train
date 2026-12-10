-- Ledger: includes reversals and component removals; final inventory is separate.
SELECT b.match_id, b.participant_id,
 concat_ws('#',pl.riot_id_game_name,pl.riot_id_tagline) AS player_name,
 p.performance->>'championName' AS champion, p.role,
 CASE WHEN p.won THEN 'Victoria' ELSE 'Derrota' END AS result,
 b.item_id,b.item_name,b.item_kind,b.component_ids,b.upgrade_ids,b.item_data_version,b.event_type,b.event_sequence,b.acquisition_order,b.timestamp_ms,
 b.minute,b.second,b.before_item_id,b.after_item_id,b.purchase_reverted,
 b.reverted_by_source_order,p.inventory AS final_inventory
FROM build_intelligence.v_champion_build_order b
JOIN build_intelligence.participants p USING(match_id,participant_id)
JOIN build_intelligence.players pl USING(puuid)
ORDER BY b.match_id,b.participant_id,b.timestamp_ms,b.event_id;
-- Observed progression, including positions; missing fields stay unknown.
SELECT match_id,participant_id,timestamp_ms,frame->>'totalGold' AS gold,
 frame->>'xp' AS xp,frame->>'level' AS level,frame->>'minionsKilled' AS farm,
 frame->>'positionX' AS x,frame->>'positionY' AS y
FROM build_intelligence.participant_frames ORDER BY match_id,participant_id,timestamp_ms;
