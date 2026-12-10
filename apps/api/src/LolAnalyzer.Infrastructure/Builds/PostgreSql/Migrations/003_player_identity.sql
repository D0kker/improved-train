ALTER TABLE build_intelligence.players
 ADD COLUMN riot_id_game_name text,
 ADD COLUMN riot_id_tagline text,
 ADD COLUMN updated_at timestamptz,
 ADD COLUMN last_seen_at timestamptz;
-- Legacy identities remain unknown until observed; no fabricated timestamps.
