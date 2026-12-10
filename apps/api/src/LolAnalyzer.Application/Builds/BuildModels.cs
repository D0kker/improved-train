using LolAnalyzer.Application.Riot;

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
    public DateTimeOffset? CapturedAt { get; init; }
    public long? GameId { get; init; }
    public string? RegionalRouting { get; init; }
    public IReadOnlyList<RiotMatchTeamData> Teams { get; init; } = [];
    public IReadOnlyList<MatchTimelineObservation> SupplementalTimeline { get; init; } = [];
    public IReadOnlyList<ParticipantTimelineFrame> ParticipantFrames { get; init; } = [];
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
    public string? Lane { get; init; }
    public string? OriginalRole { get; init; }
    public RiotParticipantPerformance? Performance { get; init; }
    // Nullable source projection prevents legacy UI defaults from becoming
    // historical facts. Deathless KDA is mathematically undefined, not fabricated.
    public double? Kda => Performance is { } performance
        ? performance.Deaths is > 0 && performance.Kills.HasValue && performance.Assists.HasValue
            ? (performance.Kills.Value + performance.Assists.Value) / (double)performance.Deaths.Value : null
        : Deaths > 0 ? (Kills + Assists) / (double)Deaths : null;
    public int? TrinketId => ItemIds?.ElementAtOrDefault(6);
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
    IReadOnlyList<int?> StatShards)
{
    public int? Keystone { get; init; }
    public IReadOnlyList<RiotPerkSelection> DetailedSelections { get; init; } = [];
}

public sealed record PurchaseTimelineEvent(
    long TimestampMilliseconds,
    int ParticipantId,
    string EventType,
    int? ItemId,
    int? BeforeItemId,
    bool IsPartial,
    int? AfterItemId = null,
    long SourceOrder = 0)
{
    public long? RevertedBySourceOrder { get; init; }
}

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

// SourceOrder is the original global event position, shared with purchase events.
// It stays unique when timestamps coincide and survives chronological sorting.
public sealed record MatchTimelineObservation(long TimestampMilliseconds, long SourceOrder, string EventType)
{
    public int? ParticipantId { get; init; }
    public int? TeamId { get; init; }
    public int? KillerId { get; init; }
    public int? VictimId { get; init; }
    public IReadOnlyList<int>? AssistingParticipantIds { get; init; }
    public int? SkillSlot { get; init; }
    public string? LevelUpType { get; init; }
    public string? MonsterType { get; init; }
    public string? MonsterSubType { get; init; }
    public string? BuildingType { get; init; }
    public string? TowerType { get; init; }
    public string? LaneType { get; init; }
    public string? WardType { get; init; }
    public int? PositionX { get; init; }
    public int? PositionY { get; init; }
}

public sealed record ParticipantTimelineFrame(long TimestampMilliseconds, int ParticipantId)
{
    public int? CurrentGold { get; init; }
    public int? TotalGold { get; init; }
    public int? Xp { get; init; }
    public int? Level { get; init; }
    public int? MinionsKilled { get; init; }
    public int? JungleMinionsKilled { get; init; }
    public int? PositionX { get; init; }
    public int? PositionY { get; init; }
}
