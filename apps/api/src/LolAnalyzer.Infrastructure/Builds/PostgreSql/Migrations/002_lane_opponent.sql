ALTER TABLE build_intelligence.participants
    ADD COLUMN IF NOT EXISTS lane_opponent_participant_id integer;
ALTER TABLE build_intelligence.participants
    ADD CONSTRAINT fk_participants_lane_opponent
    FOREIGN KEY (match_id, lane_opponent_participant_id)
    REFERENCES build_intelligence.participants(match_id, participant_id)
    DEFERRABLE INITIALLY DEFERRED;
