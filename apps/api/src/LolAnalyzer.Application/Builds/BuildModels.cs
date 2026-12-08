namespace LolAnalyzer.Application.Builds;

public sealed record MatchBuildSnapshot(
    string SchemaVersion,
    string MatchId,
    string PlatformRegion,
    string? GameVersion,
    string? Patch,
    string? DataVersion,
    int? QueueId,
    DateTimeOffset GameEndTimestamp,
    int? DurationSeconds,
    IReadOnlyList<ParticipantBuildSnapshot> Participants,
    IReadOnlyList<PurchaseTimelineEvent> Timeline,
    bool IsTimelineComplete)
{
    public TimelineProcessingMetadata TimelineMetadata { get; init; } = new("missing", "timeline-not-provided", 0, 0);
}

public sealed record TimelineProcessingMetadata(
    string Status,
    string? Reason,
    int ObservedFrames,
    int ObservedEvents);

public sealed record ParticipantBuildSnapshot(
    string Puuid,
    int ParticipantId,
    int TeamId,
    int ChampionId,
    string? Role,
    string RoleSource,
    bool Win,
    int Kills,
    int Deaths,
    int Assists,
    int Cs,
    int GoldEarned,
    int TotalDamageDealtToChampions,
    int VisionScore,
    int? SummonerSpell1Id,
    int? SummonerSpell2Id,
    RuneSnapshot? Runes,
    IReadOnlyList<int?>? ItemIds,
    int? RoleBoundItemId);

public sealed record RuneSnapshot(
    string? PrimaryStyle,
    string? SecondaryStyle,
    IReadOnlyList<int> Selections,
    IReadOnlyList<int?> StatShards);

public sealed record PurchaseTimelineEvent(
    long TimestampMilliseconds,
    int ParticipantId,
    string EventType,
    int? ItemId,
    int? BeforeItemId,
    bool IsPartial,
    int? AfterItemId = null);

public sealed record PurchaseSequenceStep(
    long TimestampMilliseconds,
    int ParticipantId,
    string Action,
    int? ItemId,
    int? RelatedItemId,
    IReadOnlyList<int> NetItems,
    bool IsPartial);

public sealed record PurchaseSequenceResult(
    string? Patch,
    IReadOnlyList<PurchaseSequenceStep> Steps,
    IReadOnlyList<int> NetItems,
    bool IsComplete);
