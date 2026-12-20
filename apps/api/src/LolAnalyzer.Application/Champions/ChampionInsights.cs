namespace LolAnalyzer.Application.Champions;

public sealed record ChampionInsightsQuery(int ChampionId, string Role, string? Patch = null, int? QueueId = null, string? Region = null);
public sealed record ChampionInsightFilterRole(string Role, int Observations);
public sealed record ChampionInsightFilterContext(string? Patch, int? QueueId, string? Region, int Observations,
    bool HasLaneRoles, IReadOnlyList<ChampionInsightFilterRole> Roles);
public sealed record ChampionInsightFilterOptions(int ChampionId, IReadOnlyList<ChampionInsightFilterContext> Contexts);
public interface IChampionInsightFilterOptionsDataSource
{
    Task<ChampionInsightFilterOptions> ReadAsync(int championId, CancellationToken cancellationToken);
}
public sealed record RuneConfiguration(int? PrimaryStyle, int? SecondaryStyle, int? Keystone, IReadOnlyList<int> Selections, IReadOnlyList<int?> StatShards);
public sealed record RuneAggregate(RuneConfiguration Configuration, int Games, int Wins);
public sealed record ItemAggregate(int ItemId, string Kind, int Games, int Wins);
public sealed record MatchupAggregate(int ChampionId, string ChampionName, string Role, int Games, int Wins);
public sealed record SummonerSpellAggregate(int FirstSpellId, int SecondSpellId, int Games, int Wins);
public sealed record ChampionInsightsData(int ChampionId, string ChampionName, string Role, int Games, int Wins, int DistinctMatches,
    string? Patch, int? QueueId, string? Region, int RuneObservations, int ItemObservations, int MatchupObservations,
    IReadOnlyList<RuneAggregate> Runes, IReadOnlyList<ItemAggregate> Items, IReadOnlyList<MatchupAggregate> Matchups)
{
    public EquipmentData? Equipment { get; init; }
    public SkillOrderData? SkillOrder { get; init; }
    public int EligibleMatches { get; init; }
    public int ChampionValidRoleAppearances { get; init; }
    /// <summary>Mean participant KDA, where each observation is (kills + assists) / max(deaths, 1).</summary>
    public double? AverageKda { get; init; }
    public int? MedianDurationSeconds { get; init; }
    public int ValidSpellObservations { get; init; }
    public IReadOnlyList<SummonerSpellAggregate> SummonerSpells { get; init; } = [];
}
public interface IChampionInsightsDataSource
{
    Task<ChampionInsightsData> ReadAsync(ChampionInsightsQuery query, CancellationToken cancellationToken);
}
public sealed record InsightsContext(int ChampionId, string Role, string? Patch, int? QueueId, string? Region, DateTimeOffset GeneratedAt);
public sealed record InsightResults(int Games, int Wins, int Losses, double WinRate, double WilsonLower95, double WilsonUpper95);
public sealed record RuneInsight(RuneConfiguration Configuration, InsightResults Results);
public sealed record ItemInsight(int ItemId, string Kind, InsightResults Results);
public sealed record MatchupInsight(int ChampionId, string ChampionName, string Role, InsightResults Results, double LossRate);
public sealed record SummonerSpellInsight(int FirstSpellId, int SecondSpellId, double PickRate, double WinRate);
public sealed record InsightsCoverage(int Observations, int TotalObservations, int Groups, bool Complete);
public sealed record InsightsSection<T>(string Status, InsightsCoverage Coverage, IReadOnlyList<T> Entries);
public sealed record ChampionInsightsReport(InsightsContext Context, TierChampion Summary, int DistinctMatches,
    InsightsSection<RuneInsight> Runes, InsightsSection<ItemInsight> Items, InsightsSection<MatchupInsight> Matchups)
{
    public PurchaseOrderInsight? PurchaseBuild { get; init; }
    public IReadOnlyList<SituationalSlotInsight> SituationalItemsBySlot { get; init; } = [];
    public EquipmentSection<TimedEquipmentInsight>? Elixirs { get; init; }
    public SkillOrderReport SkillOrder { get; init; } = null!;
    public double? PickRate { get; init; }
    public double? RoleRate { get; init; }
    public double? AverageKda { get; init; }
    public int? MedianDurationSeconds { get; init; }
    public IReadOnlyList<SummonerSpellInsight> SummonerSpells { get; init; } = [];
    public int StartingWindowSeconds { get; init; } = 120;
    public EquipmentSection<StartingBuildInsight> StartingBuilds { get; init; } = null!;
    public EquipmentSection<EquipmentItemInsight> Boots { get; init; } = null!;
    public EquipmentSection<EquipmentItemInsight> Trinkets { get; init; } = null!;
    public EquipmentSection<EquipmentItemInsight> FinalItems { get; init; } = null!;
}

public static class ChampionInsightsStatistics
{
    public static string RuneKey(RuneConfiguration config) => $"{config.PrimaryStyle}/{config.SecondaryStyle}/{config.Keystone}/{string.Join(',', config.Selections)}/{string.Join(',', config.StatShards)}";
    public static ChampionInsightsReport Calculate(ChampionInsightsData data, DateTimeOffset generatedAt)
    {
        // Summary and all subgroup intervals use the exact same engine as Tier List.
        TierChampion Champion(int games, int wins) => TierListStatistics.CalculateChampion(new(data.ChampionId, data.ChampionName, data.Role, games, wins));
        InsightResults Results(int games, int wins)
        {
            var result = Champion(games, wins);
            return new(result.Games, result.Wins, result.Losses, result.WinRate, result.WilsonLower95, result.WilsonUpper95);
        }
        InsightsSection<T> Section<T>(T[] entries, int observations, int groups) => new(observations == 0 ? "empty" : "available", new(observations, data.Games, groups, data.Games > 0 && observations == data.Games), entries);
        var runes = data.Runes.Select(x => new RuneInsight(x.Configuration, Results(x.Games, x.Wins)))
            .OrderByDescending(x => x.Results.WilsonLower95).ThenByDescending(x => x.Results.WinRate).ThenByDescending(x => x.Results.Games)
            .ThenBy(x => RuneKey(x.Configuration), StringComparer.Ordinal).Take(3).ToArray();
        var items = data.Items.Select(x => new ItemInsight(x.ItemId, x.Kind, Results(x.Games, x.Wins)))
            .OrderByDescending(x => x.Results.WilsonLower95).ThenByDescending(x => x.Results.WinRate).ThenByDescending(x => x.Results.Games)
            .ThenBy(x => x.ItemId).Take(5).ToArray();
        var matchups = data.Matchups.Select(x => new MatchupInsight(x.ChampionId, x.ChampionName, x.Role, Results(x.Games, x.Wins), x.Games == 0 ? 0 : 100d * (x.Games - x.Wins) / x.Games))
            .Where(x => x.Results.WinRate < 50).OrderBy(x => x.Results.WilsonUpper95).ThenBy(x => x.Results.WinRate)
            .ThenByDescending(x => x.Results.Games).ThenBy(x => x.ChampionId).ThenBy(x => x.Role, StringComparer.Ordinal).Take(5).ToArray();
        var equipment = ChampionEquipmentStatistics.Calculate(data.Equipment, data.Patch, data.Games);
        var purchases = ChampionPurchaseOrder.Analyze(data.Equipment, data.Patch, data.Games);
        var spells = data.SummonerSpells.OrderByDescending(x => x.Games).ThenBy(x => x.FirstSpellId).ThenBy(x => x.SecondSpellId).Take(3)
            .Select(x => new SummonerSpellInsight(x.FirstSpellId, x.SecondSpellId,
                data.ValidSpellObservations == 0 ? 0 : 100d * x.Games / data.ValidSpellObservations,
                x.Games == 0 ? 0 : 100d * x.Wins / x.Games)).ToArray();
        return new(new(data.ChampionId, data.Role, data.Patch, data.QueueId, data.Region, generatedAt), Champion(data.Games, data.Wins), data.DistinctMatches,
            Section(runes, data.RuneObservations, data.Runes.Count), Section(items, data.ItemObservations, data.Items.Count),
            Section(matchups, data.MatchupObservations, data.Matchups.Count))
        {
            StartingWindowSeconds = equipment.StartingWindowSeconds,
            StartingBuilds = equipment.StartingBuilds,
            Boots = equipment.Boots,
            Trinkets = equipment.Trinkets,
            FinalItems = equipment.FinalItems,
            PurchaseBuild = purchases.PurchaseBuild,
            SituationalItemsBySlot = purchases.SituationalItemsBySlot,
            Elixirs = purchases.Elixirs,
            SkillOrder = ChampionSkillOrderStatistics.Calculate(data.SkillOrder, data.ChampionId, data.Games, data.Patch),
            PickRate = data.EligibleMatches == 0 ? null : 100d * data.DistinctMatches / data.EligibleMatches,
            RoleRate = data.ChampionValidRoleAppearances == 0 || data.Role is not ("TOP" or "JUNGLE" or "MIDDLE" or "BOTTOM" or "UTILITY")
                ? null : 100d * data.Games / data.ChampionValidRoleAppearances,
            AverageKda = data.AverageKda,
            MedianDurationSeconds = data.MedianDurationSeconds,
            SummonerSpells = spells
        };
    }
}
