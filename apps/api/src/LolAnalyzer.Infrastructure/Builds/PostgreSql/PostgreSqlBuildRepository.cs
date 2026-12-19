using System.Security.Cryptography;
using System.Text;
using LolAnalyzer.Application.Riot;
using System.Text.Json;
using LolAnalyzer.Application.Builds;
using Npgsql;

namespace LolAnalyzer.Infrastructure.Builds;

public sealed class PostgreSqlBuildOptions
{
    public const string SectionName = "BuildIntelligence:PostgreSql";
    public string ConnectionString { get; set; } = "";
    public string? PasswordFile { get; set; }
    // Read-only previews disable startup writers and default every session to read only.
    public bool ReadOnly { get; set; }
    // Zero disables only the persistence quota; Riot request limits remain independent.
    public int DailyNewMatchLimit { get; set; } = 100;
    public int? RetentionDays { get; set; } = 30;
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(ConnectionString) || DailyNewMatchLimit < 0 || RetentionDays is < 1 or > 30)
            throw new InvalidOperationException("PostgreSQL Build Intelligence configuration is invalid.");
    }
}

public interface IBuildCaptureJobStore
{
    Task RecordAsync(string matchId, string state, int attempts, CancellationToken cancellationToken);
}

public sealed class PostgreSqlBuildRepository(NpgsqlDataSource dataSource, PostgreSqlBuildOptions options) : IBuildSnapshotRepository, IBuildCaptureJobStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private sealed record StoredParticipantDetails(string RoleSource, int Kills, int Deaths, int Assists, int Cs, int GoldEarned,
        int TotalDamageDealtToChampions, int VisionScore, int? SummonerSpell1Id, int? SummonerSpell2Id, int? RoleBoundItemId,
        string? Lane, string? OriginalRole, LolAnalyzer.Application.Riot.RiotParticipantPerformance? Performance,
        string? ChampionName, string? TeamPosition, string? IndividualPosition);

    public async Task<bool> TryAdmitAsync(string matchId, CancellationToken cancellationToken)
    {
        await using var c = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var tx = await c.BeginTransactionAsync(cancellationToken);
        await using (var quotaLock = new NpgsqlCommand("SELECT pg_advisory_xact_lock(hashtext('build-intelligence-daily-quota'))", c, tx))
            await quotaLock.ExecuteNonQueryAsync(cancellationToken);
        await using (var existing = new NpgsqlCommand("SELECT detail_complete AND timeline_complete FROM build_intelligence.matches WHERE match_id=@id", c, tx))
        {
            existing.Parameters.AddWithValue("id", matchId);
            var complete = await existing.ExecuteScalarAsync(cancellationToken);
            if (complete is true) { await tx.CommitAsync(cancellationToken); return true; }
        }
        await using (var admission = new NpgsqlCommand("INSERT INTO build_intelligence.capture_admissions(match_id,quota_day) VALUES(@id,(now() AT TIME ZONE 'UTC')::date) ON CONFLICT DO NOTHING", c, tx))
        {
            admission.Parameters.AddWithValue("id", matchId);
            if (await admission.ExecuteNonQueryAsync(cancellationToken) == 0) { await tx.CommitAsync(cancellationToken); return true; }
        }
        if (options.DailyNewMatchLimit > 0)
        {
            await using var count = new NpgsqlCommand("SELECT count(*) FROM build_intelligence.capture_admissions WHERE quota_day=(now() AT TIME ZONE 'UTC')::date", c, tx);
            if (Convert.ToInt64(await count.ExecuteScalarAsync(cancellationToken), System.Globalization.CultureInfo.InvariantCulture) > options.DailyNewMatchLimit)
            {
                // Roll back only this attempted reservation; existing admissions remain intact.
                await tx.RollbackAsync(cancellationToken);
                return false;
            }
        }
        await tx.CommitAsync(cancellationToken); return true;
    }

    public async Task<BuildPersistenceResult> SaveAsync(MatchBuildSnapshot snapshot, CancellationToken cancellationToken)
    {
        var captured = snapshot.CapturedAt ?? DateTimeOffset.UtcNow;
        var expires = options.RetentionDays is > 0 ? captured.AddDays(options.RetentionDays.Value) : (DateTimeOffset?)null;
        await using var c = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var tx = await c.BeginTransactionAsync(cancellationToken);
        await using (var matchLock = new NpgsqlCommand("SELECT pg_advisory_xact_lock(hashtext('build-intelligence-match:'||@id))", c, tx))
        { matchLock.Parameters.AddWithValue("id", snapshot.MatchId); await matchLock.ExecuteNonQueryAsync(cancellationToken); }
        var detailComplete = snapshot.IsDetailComplete;
        var timelineComplete = snapshot.IsTimelineComplete;
        await using (var previous = new NpgsqlCommand("SELECT detail_complete,timeline_complete FROM build_intelligence.matches WHERE match_id=@id FOR UPDATE", c, tx))
        {
            previous.Parameters.AddWithValue("id", snapshot.MatchId);
            await using var reader = await previous.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken)) { detailComplete |= reader.GetBoolean(0); timelineComplete |= reader.GetBoolean(1); }
        }
        await using (var cmd = new NpgsqlCommand("INSERT INTO build_intelligence.matches(match_id,platform_region,schema_version,detail_complete,timeline_complete,captured_at,expires_at,snapshot) VALUES(@id,@region,@schema,@detail,@timeline,@captured,@expires,@snapshot::jsonb) ON CONFLICT(match_id) DO UPDATE SET platform_region=excluded.platform_region,schema_version=excluded.schema_version,detail_complete=excluded.detail_complete,timeline_complete=excluded.timeline_complete,captured_at=excluded.captured_at,expires_at=excluded.expires_at,snapshot=excluded.snapshot", c, tx))
        {
            cmd.Parameters.AddWithValue("id", snapshot.MatchId); cmd.Parameters.AddWithValue("region", snapshot.PlatformRegion); cmd.Parameters.AddWithValue("schema", snapshot.SchemaVersion);
            cmd.Parameters.AddWithValue("detail", detailComplete); cmd.Parameters.AddWithValue("timeline", timelineComplete); cmd.Parameters.AddWithValue("captured", captured);
            cmd.Parameters.AddWithValue("expires", (object?)expires ?? DBNull.Value);
            var metadata = snapshot with { IsDetailComplete = detailComplete, IsTimelineComplete = timelineComplete, Participants = [], Timeline = [], Teams = [], SupplementalTimeline = [], ParticipantFrames = [] };
            cmd.Parameters.AddWithValue("snapshot", JsonSerializer.Serialize(metadata, JsonOptions)); await cmd.ExecuteNonQueryAsync(cancellationToken);
        }
        foreach (var team in snapshot.Teams)
        {
            await using var cmd = new NpgsqlCommand("INSERT INTO build_intelligence.teams(match_id,team_id,objectives) VALUES(@m,@t,@j::jsonb) ON CONFLICT(match_id,team_id) DO UPDATE SET objectives=excluded.objectives", c, tx);
            cmd.Parameters.AddWithValue("m", snapshot.MatchId); cmd.Parameters.AddWithValue("t", team.TeamId); cmd.Parameters.AddWithValue("j", JsonSerializer.Serialize(team, JsonOptions)); await cmd.ExecuteNonQueryAsync(cancellationToken);
        }
        foreach (var p in snapshot.Participants)
        {
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(p.Puuid))).ToLowerInvariant();
            await using (var cmd = new NpgsqlCommand("INSERT INTO build_intelligence.players(puuid,puuid_hash,riot_id_game_name,riot_id_tagline,updated_at,last_seen_at) VALUES(@p,@h,@name,@tag,now(),now()) ON CONFLICT(puuid) DO UPDATE SET riot_id_game_name=COALESCE(excluded.riot_id_game_name,players.riot_id_game_name),riot_id_tagline=COALESCE(excluded.riot_id_tagline,players.riot_id_tagline),updated_at=CASE WHEN (COALESCE(excluded.riot_id_game_name,players.riot_id_game_name),COALESCE(excluded.riot_id_tagline,players.riot_id_tagline)) IS DISTINCT FROM (players.riot_id_game_name,players.riot_id_tagline) THEN now() ELSE players.updated_at END,last_seen_at=now()", c, tx))
            { cmd.Parameters.AddWithValue("p", p.Puuid); cmd.Parameters.AddWithValue("h", hash); cmd.Parameters.AddWithValue("name", NpgsqlTypes.NpgsqlDbType.Text, string.IsNullOrWhiteSpace(p.GameName) ? DBNull.Value : p.GameName); cmd.Parameters.AddWithValue("tag", NpgsqlTypes.NpgsqlDbType.Text, string.IsNullOrWhiteSpace(p.TagLine) ? DBNull.Value : p.TagLine); await cmd.ExecuteNonQueryAsync(cancellationToken); }
            await using var participant = new NpgsqlCommand("INSERT INTO build_intelligence.participants(match_id,participant_id,puuid,team_id,champion_id,role,won,performance,runes,inventory,lane_opponent_participant_id) VALUES(@m,@i,@p,@t,@ch,@r,@w,@perf::jsonb,@runes::jsonb,@inv::jsonb,@lane) ON CONFLICT(match_id,participant_id) DO UPDATE SET puuid=excluded.puuid,team_id=excluded.team_id,champion_id=excluded.champion_id,role=excluded.role,won=excluded.won,performance=excluded.performance,runes=excluded.runes,inventory=excluded.inventory,lane_opponent_participant_id=excluded.lane_opponent_participant_id", c, tx);
            participant.Parameters.AddWithValue("m", snapshot.MatchId); participant.Parameters.AddWithValue("i", p.ParticipantId); participant.Parameters.AddWithValue("p", p.Puuid); participant.Parameters.AddWithValue("t", p.TeamId); participant.Parameters.AddWithValue("ch", p.ChampionId); participant.Parameters.AddWithValue("r", (object?)p.Role ?? DBNull.Value); participant.Parameters.AddWithValue("w", p.Win); var relationId = p.LaneOpponentPuuid is null ? (int?)null : snapshot.Participants.FirstOrDefault(x => x.Puuid == p.LaneOpponentPuuid)?.ParticipantId;
            var details = new StoredParticipantDetails(p.RoleSource, p.Kills, p.Deaths, p.Assists, p.Cs, p.GoldEarned,
                p.TotalDamageDealtToChampions, p.VisionScore, p.SummonerSpell1Id, p.SummonerSpell2Id, p.RoleBoundItemId,
                p.Lane, p.OriginalRole, p.Performance, p.ChampionName, p.TeamPosition, p.IndividualPosition);
            participant.Parameters.AddWithValue("perf", JsonSerializer.Serialize(details, JsonOptions)); participant.Parameters.AddWithValue("runes", JsonSerializer.Serialize(p.Runes, JsonOptions)); participant.Parameters.AddWithValue("inv", JsonSerializer.Serialize(p.ItemIds, JsonOptions)); participant.Parameters.AddWithValue("lane", (object?)relationId ?? DBNull.Value); await participant.ExecuteNonQueryAsync(cancellationToken);
        }
        // Replace only a fully validated timeline, atomically with the completion flag.
        // This also reconciles legacy fallback event IDs when source order zero is present.
        if (snapshot.IsTimelineComplete)
        {
            await using var clear = new NpgsqlCommand("DELETE FROM build_intelligence.timeline_events WHERE match_id=@m", c, tx);
            clear.Parameters.AddWithValue("m", snapshot.MatchId);
            await clear.ExecuteNonQueryAsync(cancellationToken);
        }
        var timelineRows = snapshot.Timeline.Select(e => (TimestampMilliseconds: e.TimestampMilliseconds, ParticipantId: e.ParticipantId, EventType: e.EventType, ItemId: e.ItemId, BeforeItemId: e.BeforeItemId, AfterItemId: e.AfterItemId, SourceOrder: e.SourceOrder, Details: JsonSerializer.Serialize(e, JsonOptions)))
            .Concat(snapshot.SupplementalTimeline.Select(e => (TimestampMilliseconds: e.TimestampMilliseconds, ParticipantId: e.ParticipantId ?? 0, EventType: e.EventType, ItemId: (int?)null, BeforeItemId: (int?)null, AfterItemId: (int?)null, SourceOrder: e.SourceOrder, Details: JsonSerializer.Serialize(e, JsonOptions))))
            .OrderBy(e => e.TimestampMilliseconds).ThenBy(e => e.SourceOrder).ToArray();
        var maxSourceOrder = timelineRows.Select(e => e.SourceOrder).DefaultIfEmpty(0).Max();
        var usedEventIds = new HashSet<long>();
        var fallbackEventId = maxSourceOrder;
        foreach (var e in timelineRows)
        {
            var eventId = e.SourceOrder;
            if (eventId < 0 || !usedEventIds.Add(eventId))
            {
                do { eventId = ++fallbackEventId; } while (!usedEventIds.Add(eventId));
            }
            await using var cmd = new NpgsqlCommand("INSERT INTO build_intelligence.timeline_events(match_id,event_id,timestamp_ms,participant_id,event_type,item_id,before_item_id,after_item_id,details) VALUES(@m,@id,@ts,@p,@type,@item,@before,@after,@details::jsonb) ON CONFLICT(match_id,event_id) DO UPDATE SET timestamp_ms=excluded.timestamp_ms,participant_id=excluded.participant_id,event_type=excluded.event_type,item_id=excluded.item_id,before_item_id=excluded.before_item_id,after_item_id=excluded.after_item_id,details=excluded.details", c, tx);
            cmd.Parameters.AddWithValue("m", snapshot.MatchId); cmd.Parameters.AddWithValue("id", eventId); cmd.Parameters.AddWithValue("ts", e.TimestampMilliseconds); cmd.Parameters.AddWithValue("p", e.ParticipantId == 0 ? DBNull.Value : e.ParticipantId); cmd.Parameters.AddWithValue("type", e.EventType); cmd.Parameters.AddWithValue("item", (object?)e.ItemId ?? DBNull.Value); cmd.Parameters.AddWithValue("before", (object?)e.BeforeItemId ?? DBNull.Value); cmd.Parameters.AddWithValue("after", (object?)e.AfterItemId ?? DBNull.Value); cmd.Parameters.AddWithValue("details", e.Details); await cmd.ExecuteNonQueryAsync(cancellationToken);
        }
        foreach (var f in snapshot.ParticipantFrames)
        {
            await using var cmd = new NpgsqlCommand("INSERT INTO build_intelligence.participant_frames(match_id,participant_id,timestamp_ms,frame) VALUES(@m,@p,@t,@j::jsonb) ON CONFLICT(match_id,participant_id,timestamp_ms) DO UPDATE SET frame=excluded.frame", c, tx);
            cmd.Parameters.AddWithValue("m", snapshot.MatchId); cmd.Parameters.AddWithValue("p", f.ParticipantId); cmd.Parameters.AddWithValue("t", f.TimestampMilliseconds); cmd.Parameters.AddWithValue("j", JsonSerializer.Serialize(f, JsonOptions)); await cmd.ExecuteNonQueryAsync(cancellationToken);
        }
        await using (var job = new NpgsqlCommand("INSERT INTO build_intelligence.capture_jobs(match_id,state,participant_hashes) VALUES(@m,@state,'[]'::jsonb) ON CONFLICT(match_id) DO UPDATE SET state=excluded.state,updated_at=now(),participant_hashes='[]'::jsonb", c, tx))
        { job.Parameters.AddWithValue("m", snapshot.MatchId); job.Parameters.AddWithValue("state", snapshot.IsDetailComplete && snapshot.IsTimelineComplete ? "complete" : "partial"); await job.ExecuteNonQueryAsync(cancellationToken); }
        await tx.CommitAsync(cancellationToken);
        return new BuildPersistenceResult(snapshot.Participants.Count + snapshot.Timeline.Count + snapshot.ParticipantFrames.Count + 1, 0);
    }

    public async Task<BuildCompletionStatus?> GetCompletionStatusAsync(string platformRegion, string matchId, CancellationToken cancellationToken)
    {
        await using var c = await dataSource.OpenConnectionAsync(cancellationToken); await using var cmd = new NpgsqlCommand("SELECT detail_complete,timeline_complete FROM build_intelligence.matches WHERE match_id=@m AND platform_region=@r AND (expires_at IS NULL OR expires_at>now())", c);
        cmd.Parameters.AddWithValue("m", matchId); cmd.Parameters.AddWithValue("r", platformRegion); await using var rd = await cmd.ExecuteReaderAsync(cancellationToken); return await rd.ReadAsync(cancellationToken) ? new(rd.GetBoolean(0), rd.GetBoolean(1)) : null;
    }
    public async Task<MatchBuildSnapshot?> GetSnapshotAsync(string platformRegion, string matchId, CancellationToken cancellationToken)
    {
        await using var c = await dataSource.OpenConnectionAsync(cancellationToken);
        await using (var metaCommand = new NpgsqlCommand("SELECT snapshot FROM build_intelligence.matches WHERE match_id=@m AND platform_region=@r AND detail_complete AND (expires_at IS NULL OR expires_at>now())", c))
        {
            metaCommand.Parameters.AddWithValue("m", matchId); metaCommand.Parameters.AddWithValue("r", platformRegion);
            var json = await metaCommand.ExecuteScalarAsync(cancellationToken) as string;
            if (json is null) return null;
            var metadata = JsonSerializer.Deserialize<MatchBuildSnapshot>(json, JsonOptions);
            if (metadata is null) return null;
            var rows = new List<(ParticipantBuildSnapshot Participant, int Team, int? LaneOpponent)>();
            await using (var command = new NpgsqlCommand("SELECT p.participant_id,p.puuid,p.team_id,p.champion_id,p.role,p.won,p.lane_opponent_participant_id,p.performance::text,p.runes::text,p.inventory::text,pl.riot_id_game_name,pl.riot_id_tagline FROM build_intelligence.participants p JOIN build_intelligence.players pl USING(puuid) WHERE p.match_id=@m ORDER BY p.participant_id", c))
            {
                command.Parameters.AddWithValue("m", matchId);
                await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    var details = JsonSerializer.Deserialize<StoredParticipantDetails>(reader.GetString(7), JsonOptions);
                    if (details is null) continue;
                    var participant = new ParticipantBuildSnapshot(reader.GetString(1), reader.GetInt32(0), reader.GetInt32(2), reader.GetInt32(3),
                        reader.IsDBNull(4) ? null : reader.GetString(4), details.RoleSource, reader.GetBoolean(5), details.Kills, details.Deaths,
                        details.Assists, details.Cs, details.GoldEarned, details.TotalDamageDealtToChampions, details.VisionScore,
                        details.SummonerSpell1Id, details.SummonerSpell2Id,
                        reader.IsDBNull(8) ? null : JsonSerializer.Deserialize<RuneSnapshot>(reader.GetString(8), JsonOptions),
                        reader.IsDBNull(9) ? null : JsonSerializer.Deserialize<IReadOnlyList<int?>>(reader.GetString(9), JsonOptions), details.RoleBoundItemId)
                    {
                        GameName = reader.IsDBNull(10) ? null : reader.GetString(10),
                        TagLine = reader.IsDBNull(11) ? null : reader.GetString(11),
                        Lane = details.Lane,
                        OriginalRole = details.OriginalRole,
                        Performance = details.Performance,
                        ChampionName = details.ChampionName,
                        TeamPosition = details.TeamPosition,
                        IndividualPosition = details.IndividualPosition
                    };
                    rows.Add((participant, participant.TeamId, reader.IsDBNull(6) ? null : reader.GetInt32(6)));
                }
            }
            if (rows.Count != 10) return null;
            var byId = rows.ToDictionary(row => row.Participant.ParticipantId, row => row.Participant.Puuid);
            var participants = rows.Select(row => row.Participant with
            {
                TeammatePuuids = rows.Where(other => other.Team == row.Team && other.Participant.ParticipantId != row.Participant.ParticipantId).Select(other => other.Participant.Puuid).ToArray(),
                OpponentPuuids = rows.Where(other => other.Team != row.Team).Select(other => other.Participant.Puuid).ToArray(),
                LaneOpponentPuuid = row.LaneOpponent.HasValue && byId.TryGetValue(row.LaneOpponent.Value, out var opponent) ? opponent : null
            }).ToArray();
            var teams = new List<RiotMatchTeamData>();
            await using (var command = new NpgsqlCommand("SELECT objectives::text FROM build_intelligence.teams WHERE match_id=@m ORDER BY team_id", c))
            {
                command.Parameters.AddWithValue("m", matchId); await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                { var team = JsonSerializer.Deserialize<RiotMatchTeamData>(reader.GetString(0), JsonOptions); if (team is not null) teams.Add(team); }
            }
            var purchases = new List<PurchaseTimelineEvent>(); var observations = new List<MatchTimelineObservation>();
            await using (var command = new NpgsqlCommand("SELECT event_type,details::text FROM build_intelligence.timeline_events WHERE match_id=@m ORDER BY timestamp_ms,event_id", c))
            {
                command.Parameters.AddWithValue("m", matchId); await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    if (reader.GetString(0).StartsWith("ITEM_", StringComparison.Ordinal))
                    { var item = JsonSerializer.Deserialize<PurchaseTimelineEvent>(reader.GetString(1), JsonOptions); if (item is not null) purchases.Add(item); }
                    else { var observation = JsonSerializer.Deserialize<MatchTimelineObservation>(reader.GetString(1), JsonOptions); if (observation is not null) observations.Add(observation); }
                }
            }
            var frames = new List<ParticipantTimelineFrame>();
            await using (var command = new NpgsqlCommand("SELECT frame::text FROM build_intelligence.participant_frames WHERE match_id=@m ORDER BY timestamp_ms,participant_id", c))
            {
                command.Parameters.AddWithValue("m", matchId); await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                { var frame = JsonSerializer.Deserialize<ParticipantTimelineFrame>(reader.GetString(0), JsonOptions); if (frame is not null) frames.Add(frame); }
            }
            return metadata with { Participants = participants, Teams = teams, Timeline = purchases, SupplementalTimeline = observations, ParticipantFrames = frames };
        }
    }
    public async Task<BuildDeletionResult> DeleteByPuuidAsync(string puuid, CancellationToken cancellationToken)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(puuid))).ToLowerInvariant();
        await using var c = await dataSource.OpenConnectionAsync(cancellationToken); await using var tx = await c.BeginTransactionAsync(cancellationToken);
        var matchIds = new List<string>();
        await using (var matches = new NpgsqlCommand("SELECT DISTINCT match_id FROM build_intelligence.participants WHERE puuid=@p", c, tx))
        {
            matches.Parameters.AddWithValue("p", puuid); await using var reader = await matches.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken)) matchIds.Add(reader.GetString(0));
        }
        await using (var matches = new NpgsqlCommand("DELETE FROM build_intelligence.matches WHERE match_id=ANY(@ids)", c, tx))
        { matches.Parameters.AddWithValue("ids", matchIds.ToArray()); await matches.ExecuteNonQueryAsync(cancellationToken); }
        await using (var jobs = new NpgsqlCommand("DELETE FROM build_intelligence.capture_jobs WHERE match_id=ANY(@ids)", c, tx))
        { jobs.Parameters.AddWithValue("ids", matchIds.ToArray()); await jobs.ExecuteNonQueryAsync(cancellationToken); }
        await using (var admissions = new NpgsqlCommand("DELETE FROM build_intelligence.capture_admissions WHERE match_id=ANY(@ids)", c, tx))
        { admissions.Parameters.AddWithValue("ids", matchIds.ToArray()); await admissions.ExecuteNonQueryAsync(cancellationToken); }
        await using var player = new NpgsqlCommand("DELETE FROM build_intelligence.players WHERE puuid_hash=@h", c, tx); player.Parameters.AddWithValue("h", hash); await player.ExecuteNonQueryAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken); return new BuildDeletionResult(matchIds.Count, matchIds.Count, true, true);
    }

    public async Task RecordAsync(string matchId, string state, int attempts, CancellationToken cancellationToken)
    {
        await using var c = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var cmd = new NpgsqlCommand("INSERT INTO build_intelligence.capture_jobs(match_id,state,attempts) VALUES(@m,@s,@a) ON CONFLICT(match_id) DO UPDATE SET state=excluded.state,attempts=excluded.attempts,updated_at=now()", c);
        cmd.Parameters.AddWithValue("m", matchId); cmd.Parameters.AddWithValue("s", state); cmd.Parameters.AddWithValue("a", attempts);
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }
}
