using System.Globalization;
using System.Text.Json;
using LolAnalyzer.Application.Riot;

namespace LolAnalyzer.Application.Builds;

public sealed class MatchBuildNormalizer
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
        var participants = match.Participants.Select(NormalizeParticipant).ToArray();
        var timeline = ParseTimeline(timelineJson, out var complete, out var metadata);
        return new MatchBuildSnapshot(SchemaVersion, match.RiotMatchId, platformRegion.Trim().ToLowerInvariant(),
            match.GameVersion, NormalizePatch(match.GameVersion), dataVersion, match.QueueId, match.GameEndTimestamp,
            match.GameDurationSeconds, participants, timeline, complete) { TimelineMetadata = metadata };
    }

    public static string? NormalizePatch(string? gameVersion)
    {
        if (string.IsNullOrWhiteSpace(gameVersion)) return null;
        var parts = gameVersion.Split('.', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 2 && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var major)
            && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var minor)
            ? $"{major}.{minor}"
            : null;
    }

    private static ParticipantBuildSnapshot NormalizeParticipant(RiotMatchParticipantData participant)
    {
        var role = !string.IsNullOrWhiteSpace(participant.TeamPosition) ? participant.TeamPosition.Trim().ToUpperInvariant()
            : !string.IsNullOrWhiteSpace(participant.IndividualPosition) ? participant.IndividualPosition.Trim().ToUpperInvariant() : null;
        var source = !string.IsNullOrWhiteSpace(participant.TeamPosition) ? "teamPosition"
            : !string.IsNullOrWhiteSpace(participant.IndividualPosition) ? "individualPosition" : "unknown";
        var perks = participant.Perks is null ? null : new RuneSnapshot(participant.Perks.PrimaryStyle,
            participant.Perks.SecondaryStyle, participant.Perks.Selections.Select(x => x.Perk).ToArray(),
            [participant.Perks.Offense, participant.Perks.Flex, participant.Perks.Defense]);
        return new ParticipantBuildSnapshot(participant.Puuid, participant.ParticipantId, participant.TeamId,
            participant.ChampionId, role, source, participant.Win, participant.Kills, participant.Deaths,
            participant.Assists, participant.Cs, participant.GoldEarned, participant.TotalDamageDealtToChampions,
            participant.VisionScore, participant.SummonerSpell1Id, participant.SummonerSpell2Id, perks,
            participant.ItemIds, participant.RoleBoundItemId);
    }

    private static PurchaseTimelineEvent[] ParseTimeline(string? timelineJson, out bool complete, out TimelineProcessingMetadata metadata)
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
            if (!document.RootElement.TryGetProperty("info", out var info) ||
                !info.TryGetProperty("frames", out var frames) || frames.ValueKind != JsonValueKind.Array)
            {
                metadata = new TimelineProcessingMetadata("invalid", "frames-not-found", 0, 0);
                return [];
            }
            var events = new List<PurchaseTimelineEvent>();
            var partial = false;
            foreach (var frame in frames.EnumerateArray())
            {
                if (!frame.TryGetProperty("events", out var frameEvents) || frameEvents.ValueKind != JsonValueKind.Array)
                {
                    partial = true;
                    continue;
                }
                foreach (var item in frameEvents.EnumerateArray())
                {
                    var type = item.TryGetProperty("type", out var typeValue) ? typeValue.GetString() : null;
                    if (type is not ("ITEM_PURCHASED" or "ITEM_SOLD" or "ITEM_UNDO" or "ITEM_DESTROYED" or "ITEM_TRANSFORM" or "ITEM_UPGRADE")) continue;
                    var timestamp = 0L;
                    var hasTimestamp = item.TryGetProperty("timestamp", out var timestampValue) && timestampValue.TryGetInt64(out timestamp);
                    var participantId = 0;
                    var hasParticipant = item.TryGetProperty("participantId", out var participantValue) && participantValue.TryGetInt32(out participantId);
                    var itemId = item.TryGetProperty("itemId", out var itemValue) && itemValue.TryGetInt32(out var id) ? id : (int?)null;
                    var before = GetNullableInt(item, "beforeItem", "beforeId");
                    var after = GetNullableInt(item, "afterItem", "afterId");
                    var eventPartial = !hasTimestamp || !hasParticipant
                        || (type is not "ITEM_UNDO" && !itemId.HasValue)
                        || (type == "ITEM_UNDO" && !before.HasValue && !after.HasValue && !itemId.HasValue)
                        || (type is "ITEM_TRANSFORM" or "ITEM_UPGRADE" && !before.HasValue && !after.HasValue);
                    partial |= eventPartial;
                    events.Add(new PurchaseTimelineEvent(timestamp, participantId, type!, itemId, before, eventPartial, after));
                }
            }
            complete = !partial && frames.GetArrayLength() > 0;
            metadata = new TimelineProcessingMetadata(complete ? "complete" : "partial", complete ? null : "malformed-event-or-frame",
                frames.GetArrayLength(), events.Count);
            return events.OrderBy(x => x.TimestampMilliseconds).ThenBy(x => x.ParticipantId).ThenBy(x => x.EventType, StringComparer.Ordinal)
                .ThenBy(x => x.ItemId ?? int.MinValue).ThenBy(x => x.BeforeItemId ?? int.MinValue).ToArray();
        }
        catch (JsonException)
        {
            metadata = new TimelineProcessingMetadata("invalid", "invalid-json", 0, 0);
            return [];
        }
    }

    private static int? GetNullableInt(JsonElement item, params string[] names) =>
        names.Select(name => item.TryGetProperty(name, out var value) && value.TryGetInt32(out var parsed) ? parsed : (int?)null)
            .FirstOrDefault(value => value.HasValue);
}
