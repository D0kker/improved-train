using System.Text.Json;

namespace LolAnalyzer.Application.Builds;

public sealed partial class MatchBuildNormalizer
{
    // Sampling is explicit: at most one observed frame per five-minute bucket
    // for each participant. A sample keeps its real timestamp; no interpolation.
    public const long ParticipantFrameSampleIntervalMilliseconds = 300_000;

    private static (MatchTimelineObservation[], ParticipantTimelineFrame[]) ParseSupplementalTimeline(
        string? json, HashSet<int> knownParticipants)
    {
        if (string.IsNullOrWhiteSpace(json)) return ([], []);
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object || !document.RootElement.TryGetProperty("info", out var info) || info.ValueKind != JsonValueKind.Object
                || !info.TryGetProperty("frames", out var frames) || frames.ValueKind != JsonValueKind.Array) return ([], []);
            var observations = new List<MatchTimelineObservation>();
            var samples = new List<ParticipantTimelineFrame>();
            var sampled = new HashSet<(int ParticipantId, long Bucket)>();
            long sourceOrder = 0;
            foreach (var frame in frames.EnumerateArray())
            {
                if (frame.ValueKind != JsonValueKind.Object) continue;
                if (Long(frame, "timestamp") is >= 0 and var frameTime && frame.TryGetProperty("participantFrames", out var participantFrames)
                    && participantFrames.ValueKind == JsonValueKind.Object)
                {
                    foreach (var entry in participantFrames.EnumerateObject())
                    {
                        var value = entry.Value;
                        if (Int(value, "participantId") is not { } participantId || !knownParticipants.Contains(participantId)
                            || !sampled.Add((participantId, frameTime / ParticipantFrameSampleIntervalMilliseconds))) continue;
                        samples.Add(new ParticipantTimelineFrame(frameTime, participantId)
                        {
                            CurrentGold = Int(value, "currentGold"),
                            TotalGold = Int(value, "totalGold"),
                            Xp = Int(value, "xp"),
                            Level = Int(value, "level"),
                            MinionsKilled = Int(value, "minionsKilled"),
                            JungleMinionsKilled = Int(value, "jungleMinionsKilled")
                        });
                    }
                }
                if (!frame.TryGetProperty("events", out var events) || events.ValueKind != JsonValueKind.Array) continue;
                foreach (var item in events.EnumerateArray())
                {
                    var order = sourceOrder++;
                    var type = Text(item, "type");
                    if (type is not ("SKILL_LEVEL_UP" or "CHAMPION_KILL" or "ELITE_MONSTER_KILL"
                        or "BUILDING_KILL" or "WARD_PLACED" or "WARD_KILL") || Long(item, "timestamp") is not (>= 0 and var timestamp)) continue;
                    var participant = Known(Int(item, "participantId") ?? Int(item, "creatorId"), knownParticipants);
                    observations.Add(new MatchTimelineObservation(timestamp, order, type)
                    {
                        ParticipantId = participant,
                        TeamId = Int(item, "teamId"),
                        KillerId = Known(Int(item, "killerId"), knownParticipants),
                        VictimId = Known(Int(item, "victimId"), knownParticipants),
                        AssistingParticipantIds = item.TryGetProperty("assistingParticipantIds", out var assists) && assists.ValueKind == JsonValueKind.Array
                            ? assists.EnumerateArray().Where(value => value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var id) && knownParticipants.Contains(id))
                                .Select(value => value.GetInt32()).Distinct().ToArray() : null,
                        SkillSlot = Int(item, "skillSlot"),
                        LevelUpType = Text(item, "levelUpType"),
                        MonsterType = Text(item, "monsterType"),
                        MonsterSubType = Text(item, "monsterSubType"),
                        BuildingType = Text(item, "buildingType"),
                        TowerType = Text(item, "towerType"),
                        LaneType = Text(item, "laneType"),
                        WardType = Text(item, "wardType")
                    });
                }
            }
            return (observations.OrderBy(item => item.TimestampMilliseconds).ThenBy(item => item.SourceOrder).ToArray(),
                samples.OrderBy(item => item.TimestampMilliseconds).ThenBy(item => item.ParticipantId).ToArray());
        }
        catch (JsonException) { return ([], []); }
    }

    private static int? Known(int? value, HashSet<int> known) => value.HasValue && known.Contains(value.Value) ? value : null;
    private static string? Text(JsonElement element, string key) => element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    private static int? Int(JsonElement element, string key) => element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : null;
    private static long? Long(JsonElement element, string key) => element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number) ? number : null;
}
