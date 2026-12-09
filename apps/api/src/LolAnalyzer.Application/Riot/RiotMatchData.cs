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

public sealed record RiotPerkSelection(string Description, int Perk, int Var1, int Var2, int Var3);
