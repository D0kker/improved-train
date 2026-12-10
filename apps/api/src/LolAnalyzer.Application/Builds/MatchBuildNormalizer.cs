using System.Globalization;
using System.Text.Json;
using LolAnalyzer.Application.Riot;

namespace LolAnalyzer.Application.Builds;

public sealed partial class MatchBuildNormalizer
{
    public const string SchemaVersion = "build-v1";

    public static MatchBuildSnapshot Normalize(
        RiotMatchData match,
        string platformRegion,
        string? timelineJson = null,
        string? dataVersion = null)
    {
        ArgumentNullException.ThrowIfNull(match);
        ArgumentException.ThrowIfNullOrWhiteSpace(platformRegion);
        var normalized = match.Participants.Select(NormalizeParticipant).ToArray();
        var participants = AddRelationships(normalized);
        var knownParticipants = match.Participants.Select(item => item.ParticipantId).ToHashSet();
        var timeline = ParseTimeline(timelineJson, knownParticipants, out var complete, out var metadata);
        var (supplemental, frames) = ParseSupplementalTimeline(timelineJson, knownParticipants);
        return new MatchBuildSnapshot(SchemaVersion, match.RiotMatchId, platformRegion.Trim().ToLowerInvariant(),
            match.GameVersion, NormalizePatch(match.GameVersion), dataVersion, match.QueueId, match.GameEndTimestamp,
            match.GameDurationSeconds, participants, timeline, complete)
        {
            TimelineMetadata = metadata,
            SupplementalTimeline = supplemental,
            ParticipantFrames = frames,
            GameId = match.GameId,
            RegionalRouting = RegionalRouting(platformRegion),
            Teams = match.Teams,
            CapturedAt = DateTimeOffset.UtcNow,
            GameCreation = match.GameCreation,
            GameStartTimestamp = match.GameStartTimestamp,
            GameMode = match.GameMode,
            GameType = match.GameType,
            MapId = match.MapId
        };
    }

    private static string? RegionalRouting(string platform) => platform.Trim().ToUpperInvariant() switch
    {
        "BR1" or "LA1" or "LA2" or "NA1" => "americas",
        "EUN1" or "EUW1" or "TR1" or "RU" or "ME1" => "europe",
        "JP1" or "KR" => "asia",
        "OC1" or "PH2" or "SG2" or "TH2" or "TW2" or "VN2" => "sea",
        _ => null
    };

    public static string? NormalizePatch(string? gameVersion)
    {
        if (string.IsNullOrWhiteSpace(gameVersion)) return null;
        var parts = gameVersion.Split('.', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 2 && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var major)
            && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var minor)
            ? $"{major}.{minor}"
            : null;
    }

    public static RiotMatchData ToRiotMatchData(MatchBuildSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var participants = snapshot.Participants.Select(participant => new RiotMatchParticipantData(
            participant.Puuid, participant.GameName, participant.TagLine, participant.TeamId, participant.ParticipantId, participant.ChampionId,
            participant.ChampionName ?? "", participant.TeamPosition, participant.IndividualPosition,
            participant.Kills, participant.Deaths, participant.Assists, participant.Win, participant.GoldEarned,
            participant.TotalDamageDealtToChampions, participant.VisionScore, participant.Cs,
            participant.SummonerSpell1Id, participant.SummonerSpell2Id,
            participant.Runes is null ? null : new RiotPerksData(participant.Runes.PrimaryStyle, participant.Runes.SecondaryStyle,
                participant.Runes.DetailedSelections.Count > 0 ? participant.Runes.DetailedSelections
                    : participant.Runes.Selections.Select(perk => new RiotPerkSelection("", perk, null, null, null)).ToArray(),
                participant.Runes.StatShards.ElementAtOrDefault(0), participant.Runes.StatShards.ElementAtOrDefault(1),
                participant.Runes.StatShards.ElementAtOrDefault(2)), participant.ItemIds, participant.RoleBoundItemId)
        {
            ProfileIconId = participant.ProfileIconId,
            Lane = participant.Lane,
            OriginalRole = participant.OriginalRole,
            Performance = participant.Performance
        }).ToArray();
        return new RiotMatchData(snapshot.MatchId, snapshot.QueueId, snapshot.GameCreation, snapshot.GameStartTimestamp,
            snapshot.GameEndTimestamp, snapshot.DurationSeconds, snapshot.GameVersion, "", participants)
        { GameId = snapshot.GameId, Teams = snapshot.Teams, GameMode = snapshot.GameMode, GameType = snapshot.GameType, MapId = snapshot.MapId };
    }

    private static ParticipantBuildSnapshot NormalizeParticipant(RiotMatchParticipantData participant)
    {
        var role = !string.IsNullOrWhiteSpace(participant.TeamPosition) ? participant.TeamPosition.Trim().ToUpperInvariant()
            : !string.IsNullOrWhiteSpace(participant.IndividualPosition) ? participant.IndividualPosition.Trim().ToUpperInvariant() : null;
        var source = !string.IsNullOrWhiteSpace(participant.TeamPosition) ? "teamPosition"
            : !string.IsNullOrWhiteSpace(participant.IndividualPosition) ? "individualPosition" : "unknown";
        var perks = participant.Perks is null ? null : new RuneSnapshot(participant.Perks.PrimaryStyle,
            participant.Perks.SecondaryStyle, participant.Perks.Selections.Select(x => x.Perk).ToArray(),
            [participant.Perks.Offense, participant.Perks.Flex, participant.Perks.Defense])
        {
            Keystone = participant.Perks.Selections.FirstOrDefault(selection => selection.Description == "primaryStyle")?.Perk,
            DetailedSelections = participant.Perks.Selections
        };
        return new ParticipantBuildSnapshot(participant.Puuid, participant.ParticipantId, participant.TeamId,
            participant.ChampionId, role, source, participant.Win, participant.Kills, participant.Deaths,
            participant.Assists, participant.Cs, participant.GoldEarned, participant.TotalDamageDealtToChampions,
            participant.VisionScore, participant.SummonerSpell1Id, participant.SummonerSpell2Id, perks,
            participant.ItemIds, participant.RoleBoundItemId)
        {
            Lane = NormalizePosition(participant.Lane),
            OriginalRole = NormalizePosition(participant.OriginalRole),
            Performance = participant.Performance,
            ChampionName = participant.ChampionName,
            GameName = participant.GameName,
            TagLine = participant.TagLine,
            ProfileIconId = participant.ProfileIconId,
            TeamPosition = NormalizePosition(participant.TeamPosition),
            IndividualPosition = NormalizePosition(participant.IndividualPosition)
        };
    }

    private static ParticipantBuildSnapshot[] AddRelationships(ParticipantBuildSnapshot[] participants) => participants.Select(player =>
    {
        var teammates = participants.Where(other => other.TeamId == player.TeamId && other.ParticipantId != player.ParticipantId)
            .Select(other => other.Puuid).Order(StringComparer.Ordinal).ToArray();
        var opponents = participants.Where(other => other.TeamId != player.TeamId).Select(other => other.Puuid)
            .Order(StringComparer.Ordinal).ToArray();
        var samePosition = NormalizeLanePosition(player.TeamPosition) ?? NormalizeLanePosition(player.IndividualPosition);
        var ownPositionCount = samePosition is null ? 0 : participants.Count(other => other.TeamId == player.TeamId
            && string.Equals(NormalizeLanePosition(other.TeamPosition) ?? NormalizeLanePosition(other.IndividualPosition), samePosition, StringComparison.Ordinal));
        var candidates = samePosition is null || ownPositionCount != 1 ? [] : participants.Where(other => other.TeamId != player.TeamId
            && string.Equals(NormalizeLanePosition(other.TeamPosition) ?? NormalizeLanePosition(other.IndividualPosition), samePosition, StringComparison.Ordinal))
            .ToArray();
        return player with
        {
            TeammatePuuids = teammates,
            OpponentPuuids = opponents,
            LaneOpponentPuuid = candidates.Length == 1 ? candidates[0].Puuid : null
        };
    }).ToArray();

    private static string? NormalizePosition(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToUpperInvariant();

    private static string? NormalizeLanePosition(string? value) => NormalizePosition(value) switch
    {
        "TOP" => "TOP",
        "JUNGLE" => "JUNGLE",
        "MIDDLE" or "MID" => "MIDDLE",
        "BOTTOM" or "BOT" => "BOTTOM",
        "UTILITY" or "SUPPORT" => "UTILITY",
        _ => null
    };

    private static PurchaseTimelineEvent[] ParseTimeline(string? timelineJson, HashSet<int> knownParticipantIds, out bool complete, out TimelineProcessingMetadata metadata)
    {
        complete = false;
        if (string.IsNullOrWhiteSpace(timelineJson))
        {
            metadata = new TimelineProcessingMetadata("missing", "timeline-not-provided", 0, 0);
            return [];
        }
        try
        {
            using var document = JsonDocument.Parse(timelineJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object || !document.RootElement.TryGetProperty("info", out var info) || info.ValueKind != JsonValueKind.Object ||
                !info.TryGetProperty("frames", out var frames) || frames.ValueKind != JsonValueKind.Array)
            {
                metadata = new TimelineProcessingMetadata("invalid", "frames-not-found", 0, 0);
                return [];
            }
            var events = new List<PurchaseTimelineEvent>();
            var partial = false;
            long sourceOrder = 0;
            foreach (var frame in frames.EnumerateArray())
            {
                if (frame.ValueKind != JsonValueKind.Object || !frame.TryGetProperty("events", out var frameEvents) || frameEvents.ValueKind != JsonValueKind.Array)
                {
                    partial = true;
                    continue;
                }
                foreach (var item in frameEvents.EnumerateArray())
                {
                    var currentOrder = sourceOrder++;
                    if (item.ValueKind != JsonValueKind.Object) { partial = true; continue; }
                    var type = item.TryGetProperty("type", out var typeValue) && typeValue.ValueKind == JsonValueKind.String ? typeValue.GetString() : null;
                    if (type is not ("ITEM_PURCHASED" or "ITEM_SOLD" or "ITEM_UNDO" or "ITEM_DESTROYED" or "ITEM_TRANSFORM" or "ITEM_UPGRADE")) continue;
                    var timestamp = 0L;
                    var hasTimestamp = item.TryGetProperty("timestamp", out var timestampValue) && timestampValue.ValueKind == JsonValueKind.Number && timestampValue.TryGetInt64(out timestamp) && timestamp >= 0;
                    var participantId = 0;
                    var hasParticipant = item.TryGetProperty("participantId", out var participantValue) && participantValue.ValueKind == JsonValueKind.Number && participantValue.TryGetInt32(out participantId);
                    var itemId = item.TryGetProperty("itemId", out var itemValue) && itemValue.ValueKind == JsonValueKind.Number && itemValue.TryGetInt32(out var id) ? id : (int?)null;
                    var before = GetNullableInt(item, "beforeItem", "beforeId");
                    var after = GetNullableInt(item, "afterItem", "afterId");
                    var eventPartial = !hasTimestamp || !hasParticipant || (participantId != 0 && !knownParticipantIds.Contains(participantId))
                        || (type is not "ITEM_UNDO" && !itemId.HasValue)
                        || (type == "ITEM_UNDO" && before is not > 0 && after is not > 0 && itemId is not > 0)
                        || (type is "ITEM_TRANSFORM" or "ITEM_UPGRADE" && !before.HasValue && !after.HasValue);
                    partial |= eventPartial;
                    // Source participant zero is an unassigned/system event, persisted with SQL NULL.
                    // Missing timestamps are represented by incompleteness only; never fabricate t=0.
                    if (hasTimestamp && hasParticipant && (participantId == 0 || knownParticipantIds.Contains(participantId)))
                        events.Add(new PurchaseTimelineEvent(timestamp, participantId, type!, itemId, before, eventPartial, after, currentOrder));
                }
            }
            complete = !partial && frames.GetArrayLength() > 0;
            metadata = new TimelineProcessingMetadata(complete ? "complete" : "partial", complete ? null : "malformed-event-or-frame",
                frames.GetArrayLength(), events.Count);
            return TimelinePurchaseProcessor.AnnotateRevertedPurchases(events);
        }
        catch (JsonException)
        {
            metadata = new TimelineProcessingMetadata("invalid", "invalid-json", 0, 0);
            return [];
        }
    }

    private static int? GetNullableInt(JsonElement item, params string[] names) =>
        names.Select(name => item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var parsed) ? parsed : (int?)null)
            .FirstOrDefault(value => value.HasValue);
}
