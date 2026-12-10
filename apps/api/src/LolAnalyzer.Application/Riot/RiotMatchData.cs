namespace LolAnalyzer.Application.Riot;

public sealed record RiotMatchData(
    string RiotMatchId,
    int? QueueId,
    DateTimeOffset? GameCreation,
    DateTimeOffset? GameStartTimestamp,
    DateTimeOffset GameEndTimestamp,
    int? GameDurationSeconds,
    string? GameVersion,
    string RawJson,
    IReadOnlyList<RiotMatchParticipantData> Participants)
{
    public long? GameId { get; init; }
    public IReadOnlyList<RiotMatchTeamData> Teams { get; init; } = [];
    public string? GameMode { get; init; }
    public string? GameType { get; init; }
    public int? MapId { get; init; }
}

public sealed record RiotMatchParticipantData(
    string Puuid,
    string? GameName,
    string? TagLine,
    int TeamId,
    int ParticipantId,
    int ChampionId,
    string ChampionName,
    string? TeamPosition,
    string? IndividualPosition,
    int Kills,
    int Deaths,
    int Assists,
    bool Win,
    int GoldEarned,
    int TotalDamageDealtToChampions,
    int VisionScore,
    int Cs,
    int? SummonerSpell1Id = null,
    int? SummonerSpell2Id = null,
    RiotPerksData? Perks = null,
    IReadOnlyList<int?>? ItemIds = null,
    int? RoleBoundItemId = null)
{
    public int? ProfileIconId { get; init; }
    public string? Lane { get; init; }
    public string? OriginalRole { get; init; }
    public RiotParticipantPerformance? Performance { get; init; }
    public IReadOnlyList<int>? CompleteItemIds => ItemIds is { Count: 7 } items && items.All(item => item is >= 0 and <= 99999)
        ? items.Select(item => item!.Value).ToArray()
        : null;
}

public sealed record RiotPerksData(
    string? PrimaryStyle,
    string? SecondaryStyle,
    IReadOnlyList<RiotPerkSelection> Selections,
    int? Offense,
    int? Flex,
    int? Defense);

public sealed record RiotPerkSelection(string Description, int Perk, int? Var1, int? Var2, int? Var3);

// Only reviewed numeric gameplay fields are retained. Unavailable fields stay null;
// unknown challenges and identifiers outside PUUID never enter this projection.
public sealed record RiotParticipantPerformance
{
    public int? Kills { get; init; }
    public int? Deaths { get; init; }
    public int? Assists { get; init; }
    public bool? Win { get; init; }
    public int? GoldEarned { get; init; }
    public int? TotalDamageDealtToChampions { get; init; }
    public int? VisionScore { get; init; }
    public int? Cs { get; init; }
    public int? ChampionLevel { get; init; }
    public int? GoldSpent { get; init; }
    public int? TotalMinionsKilled { get; init; }
    public int? NeutralMinionsKilled { get; init; }
    public int? TotalDamageDealt { get; init; }
    public int? PhysicalDamageDealt { get; init; }
    public int? MagicDamageDealt { get; init; }
    public int? TrueDamageDealt { get; init; }
    public int? PhysicalDamageDealtToChampions { get; init; }
    public int? MagicDamageDealtToChampions { get; init; }
    public int? TrueDamageDealtToChampions { get; init; }
    public int? TotalDamageTaken { get; init; }
    public int? PhysicalDamageTaken { get; init; }
    public int? MagicDamageTaken { get; init; }
    public int? TrueDamageTaken { get; init; }
    public int? TotalHeal { get; init; }
    public int? TotalHealsOnTeammates { get; init; }
    public int? TotalDamageShieldedOnTeammates { get; init; }
    public int? DamageSelfMitigated { get; init; }
    public int? WardsPlaced { get; init; }
    public int? WardsKilled { get; init; }
    public int? VisionWardsBoughtInGame { get; init; }
    public int? TotalTimeCrowdControlDealt { get; init; }
    public int? TimeCcIngOthers { get; init; }
    public int? DamageDealtToObjectives { get; init; }
    public int? DamageDealtToBuildings { get; init; }
    public int? DamageDealtToTurrets { get; init; }
    public int? TurretKills { get; init; }
    public int? InhibitorKills { get; init; }
    public int? DragonKills { get; init; }
    public int? BaronKills { get; init; }
    public bool? FirstBloodKill { get; init; }
    public bool? FirstBloodAssist { get; init; }
    public IReadOnlyDictionary<string, double> Challenges { get; init; } = new Dictionary<string, double>();
}

public sealed record RiotMatchTeamData(int TeamId, bool? Win, IReadOnlyDictionary<string, RiotObjectiveData> Objectives);
public sealed record RiotObjectiveData(int? Kills, bool? First);
