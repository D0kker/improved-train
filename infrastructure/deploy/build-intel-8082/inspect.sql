-- Totales
SELECT count(*) AS matches FROM build_intelligence.matches;
SELECT count(*) AS participants FROM build_intelligence.participants;

-- Partidas recientes
SELECT match_id, platform_region, schema_version, detail_complete, timeline_complete,
       captured_at, expires_at
FROM build_intelligence.matches ORDER BY captured_at DESC LIMIT 20;

-- Compras ordenadas por minuto/segundo/evento (identidad PUUID omitida)
SELECT e.match_id, e.participant_id, p.champion_id,
       e.timestamp_ms / 60000 AS minute, (e.timestamp_ms / 1000) % 60 AS second,
       e.event_type, e.item_id, e.before_item_id, e.after_item_id, e.event_id
FROM build_intelligence.timeline_events e
LEFT JOIN build_intelligence.participants p USING (match_id, participant_id)
WHERE e.item_id IS NOT NULL
ORDER BY e.match_id, e.participant_id, e.timestamp_ms, e.event_id;

-- Runas e inventario final por participante
SELECT match_id, participant_id, team_id, champion_id, role, won,
       runes, inventory, performance
FROM build_intelligence.participants ORDER BY match_id, participant_id;

-- Relaciones derivadas por equipo: hashes abreviados, sin PUUID ni nombres
SELECT a.match_id, a.participant_id AS participant_a, b.participant_id AS participant_b,
       a.team_id, left(pa.puuid_hash, 12) AS player_a, left(pb.puuid_hash, 12) AS player_b
FROM build_intelligence.participants a
JOIN build_intelligence.participants b ON a.match_id=b.match_id AND a.team_id=b.team_id
  AND a.participant_id < b.participant_id
JOIN build_intelligence.players pa ON pa.puuid=a.puuid
JOIN build_intelligence.players pb ON pb.puuid=b.puuid
ORDER BY a.match_id, a.team_id, a.participant_id, b.participant_id;

-- Trabajos activos y recientes
SELECT match_id, state, attempts, updated_at
FROM build_intelligence.capture_jobs
WHERE state IN ('queued','processing','parked','partial')
ORDER BY updated_at DESC;
