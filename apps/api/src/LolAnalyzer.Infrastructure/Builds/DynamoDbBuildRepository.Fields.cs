using System.Text.Json;
using Amazon.DynamoDBv2.Model;
using LolAnalyzer.Application.Builds;
using LolAnalyzer.Application.Riot;

namespace LolAnalyzer.Infrastructure.Builds;

public sealed partial class DynamoDbBuildRepository
{
    private static void EnrichParticipant(Dictionary<string, AttributeValue> item, ParticipantBuildSnapshot participant)
    {
        item["lane"] = Optional(participant.Lane);
        item["originalRole"] = Optional(participant.OriginalRole);
        if (participant.Performance is { } performance)
        {
            item["performance"] = S(JsonSerializer.Serialize(performance));
            item["kills"] = Optional(performance.Kills);
            item["deaths"] = Optional(performance.Deaths);
            item["assists"] = Optional(performance.Assists);
            item["win"] = performance.Win.HasValue ? B(performance.Win.Value) : new AttributeValue { NULL = true };
            item["goldEarned"] = Optional(performance.GoldEarned);
            item["totalDamageDealtToChampions"] = Optional(performance.TotalDamageDealtToChampions);
            item["visionScore"] = Optional(performance.VisionScore);
            item["cs"] = Optional(performance.Cs);
        }
        if (participant.Runes is not null) item["runeDetails"] = S(JsonSerializer.Serialize(participant.Runes));
    }

    private static void EnrichMeta(Dictionary<string, AttributeValue> item, MatchBuildSnapshot snapshot)
    {
        item["gameId"] = Optional(snapshot.GameId);
        item["regionalRouting"] = Optional(snapshot.RegionalRouting);
        item["capturedAt"] = Optional(snapshot.CapturedAt?.ToUnixTimeMilliseconds());
        item["timelineMetadata"] = S(JsonSerializer.Serialize(snapshot.TimelineMetadata));
        if (snapshot.Teams.Count > 0) item["teams"] = S(JsonSerializer.Serialize(snapshot.Teams));
        item["participantFrameSampleIntervalMilliseconds"] = N(MatchBuildNormalizer.ParticipantFrameSampleIntervalMilliseconds);
    }

    private static ParticipantBuildSnapshot ReadParticipantExtras(ParticipantBuildSnapshot participant, Dictionary<string, AttributeValue> item) => participant with
    {
        Lane = GetString(item, "lane"),
        OriginalRole = GetString(item, "originalRole"),
        Performance = ReadJson<RiotParticipantPerformance>(item, "performance"),
        Runes = ReadJson<RuneSnapshot>(item, "runeDetails") ?? participant.Runes
    };

    private static MatchBuildSnapshot ReadMetaExtras(MatchBuildSnapshot snapshot, Dictionary<string, AttributeValue> item) => snapshot with
    {
        TimelineMetadata = ReadJson<TimelineProcessingMetadata>(item, "timelineMetadata") ?? snapshot.TimelineMetadata,
        GameId = item.TryGetValue("gameId", out var value) && long.TryParse(value.N, out var id) ? id : null,
        RegionalRouting = GetString(item, "regionalRouting"),
        CapturedAt = GetDateTime(item, "capturedAt"),
        Teams = ReadJson<RiotMatchTeamData[]>(item, "teams") ?? []
    };

    private IEnumerable<PutItemRequest> BuildAdditionalRequests(MatchBuildSnapshot snapshot)
    {
        var expiry = options.RetentionDays is { } days ? snapshot.GameEndTimestamp.AddDays(days).ToUnixTimeSeconds() : (long?)null;
        foreach (var observation in snapshot.SupplementalTimeline)
            yield return PutWithExpiry(AdditionalRow(snapshot, "supplemental", $"EVENT#{observation.SourceOrder:D10}",
                JsonSerializer.Serialize(observation)), expiry);
        foreach (var sample in snapshot.ParticipantFrames)
            yield return PutWithExpiry(AdditionalRow(snapshot, "frame", $"FRAME#{sample.TimestampMilliseconds:D13}#{sample.ParticipantId:D2}",
                JsonSerializer.Serialize(sample)), expiry);
    }

    private static Dictionary<string, AttributeValue> AdditionalRow(MatchBuildSnapshot snapshot, string entity, string sortKey, string json) => new()
    {
        ["pk"] = S($"MATCH#{snapshot.MatchId}"),
        ["sk"] = S(sortKey),
        ["entity"] = S(entity),
        ["schemaVersion"] = S(snapshot.SchemaVersion),
        ["matchId"] = S(snapshot.MatchId),
        ["projection"] = S(json),
        ["recordComplete"] = B(snapshot.IsTimelineComplete),
        ["detailComplete"] = B(snapshot.IsDetailComplete),
        ["timelineComplete"] = B(snapshot.IsTimelineComplete)
    };

    private static MatchBuildSnapshot ReadAdditionalRows(MatchBuildSnapshot snapshot, IEnumerable<Dictionary<string, AttributeValue>> rows) => snapshot with
    {
        SupplementalTimeline = rows.Where(row => GetString(row, "entity") == "supplemental")
            .Select(row => ReadJson<MatchTimelineObservation>(row, "projection")).OfType<MatchTimelineObservation>()
            .OrderBy(item => item.TimestampMilliseconds).ThenBy(item => item.SourceOrder).ToArray(),
        ParticipantFrames = rows.Where(row => GetString(row, "entity") == "frame")
            .Select(row => ReadJson<ParticipantTimelineFrame>(row, "projection")).OfType<ParticipantTimelineFrame>()
            .OrderBy(item => item.TimestampMilliseconds).ThenBy(item => item.ParticipantId).ToArray()
    };

    private static T? ReadJson<T>(Dictionary<string, AttributeValue> item, string name) where T : class =>
        GetString(item, name) is { } json ? JsonSerializer.Deserialize<T>(json) : null;
}
