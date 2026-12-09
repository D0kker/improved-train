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
    public bool IsDetailComplete { get; init; } = true;
    public DateTimeOffset? GameCreation { get; init; }
    public DateTimeOffset? GameStartTimestamp { get; init; }
    public string? GameMode { get; init; }
    public string? GameType { get; init; }
    public int? MapId { get; init; }
    public bool IsCompatibleFiveVsFive => Participants.Count == 10
        && Participants.Select(x => x.Puuid).Distinct(StringComparer.Ordinal).Count() == 10
        && Participants.Select(x => x.ParticipantId).Distinct().Count() == 10
        && Participants.GroupBy(x => x.TeamId).Count() == 2
        && Participants.GroupBy(x => x.TeamId).All(team => team.Count() == 5);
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
    int? RoleBoundItemId)
{
    public string? ChampionName { get; init; }
    public string? GameName { get; init; }
    public string? TagLine { get; init; }
    public int? ProfileIconId { get; init; }
    public string? TeamPosition { get; init; }
    public string? IndividualPosition { get; init; }
    public IReadOnlyList<string> TeammatePuuids { get; init; } = [];
    public IReadOnlyList<string> OpponentPuuids { get; init; } = [];
    public string? LaneOpponentPuuid { get; init; }
}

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
    int? AfterItemId = null,
    long SourceOrder = 0);

public sealed record PurchaseSequenceStep(
    long TimestampMilliseconds,
    int ParticipantId,
    string Action,
    int? ItemId,
    int? RelatedItemId,
    IReadOnlyList<int> NetItems,
    bool IsPartial,
    long EffectiveOrder = 0);

public sealed record PurchaseSequenceResult(
    string? Patch,
    IReadOnlyList<PurchaseSequenceStep> Steps,
    IReadOnlyList<int> NetItems,
    bool IsComplete);
