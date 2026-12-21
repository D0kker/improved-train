using LolAnalyzer.Application.Builds;

namespace LolAnalyzer.Application.Champions;

public sealed record TierListQuery(string Role = "ALL", string? Patch = null, int? QueueId = null,
    string? Region = null, bool IncludeZeroWins = false);
public sealed record ChampionAggregate(int ChampionId, string ChampionName, string Role, int Games, int Wins);
public sealed record TierListData(IReadOnlyList<ChampionAggregate> Entries, int DistinctMatches,
    string? Patch, int? QueueId, string? Region, IReadOnlyList<string> Patches, IReadOnlyList<int> Queues,
    IReadOnlyList<string> Regions, IReadOnlyList<string>? AvailableRoles = null);
public interface ITierListDataSource
{
    Task<TierListData> ReadAsync(TierListQuery query, CancellationToken cancellationToken);
}
public sealed record TierChampion(int ChampionId, string ChampionName, string Role, int Games, int Wins, int Losses,
    double WinRate, double WilsonLower95, double WilsonUpper95, string Tier);
public sealed record TierListContext(string Role, string? Patch, int? QueueId, string? Region, DateTimeOffset GeneratedAt,
    bool IncludeZeroWins, IReadOnlyList<string> AvailablePatches,
    IReadOnlyList<int> AvailableQueues, IReadOnlyList<string> AvailableRegions,
    IReadOnlyList<string> AvailableRoles);
public sealed record TierListSummary(int TotalChampionRoleEntries, int VisibleEntries, int HiddenZeroWinEntries,
    int DistinctMatches, int HiddenBelowWilsonCutEntries = 0);
public sealed record TierListReport(TierListContext Context, TierListSummary Summary, IReadOnlyList<TierChampion> Champions);

public static class TierListStatistics
{
    public const double MinimumWilsonLower95 = 25d;
    public static readonly string[] Tiers = ["S+", "S", "A", "B", "C", "D"];
    public static string Tier(double wilsonLower95) => wilsonLower95 switch
    { >= 54 => "S+", >= 52 => "S", >= 50 => "A", >= 48 => "B", >= 46 => "C", _ => "D" };
    public static string NormalizeRole(string? role) => role?.Trim().ToUpperInvariant() switch
    { "TOP" => "TOP", "JUNGLE" => "JUNGLE", "MID" or "MIDDLE" => "MIDDLE", "ADC" or "BOTTOM" or "BOT" => "BOTTOM", "SUPPORT" or "UTILITY" => "UTILITY", "ALL" or null or "" => "ALL", _ => "UNKNOWN" };

    public static TierChampion CalculateChampion(ChampionAggregate observation)
    {
        var rate = observation.Games == 0 ? 0 : 100d * observation.Wins / observation.Games;
        var (lower, upper) = BuildStatisticsEngine.Wilson(observation.Wins, observation.Games);
        return new(observation.ChampionId, observation.ChampionName, observation.Role, observation.Games,
            observation.Wins, observation.Games - observation.Wins, rate, lower * 100, upper * 100, Tier(lower * 100));
    }

    public static TierListReport Calculate(TierListData data, TierListQuery query, DateTimeOffset now)
    {
        var entries = data.Entries.Select(CalculateChampion).ToArray();
        // Keep the filter in this shared application layer so API consumers and both UI views agree.
        // Compare the raw percentage, never a rounded display value. IncludeZeroWins remains in the
        // request contract for compatibility, but a zero-win entry cannot pass this lower-bound cut.
        var visible = entries.Where(IsVisible)
            .OrderBy(x => Array.IndexOf(Tiers, x.Tier))
            .ThenByDescending(x => x.WilsonLower95)
            .ThenByDescending(x => x.WinRate).ThenByDescending(x => x.Games).ThenBy(x => x.ChampionId)
            .ThenBy(x => x.Role, StringComparer.Ordinal).ToArray();
        var hiddenWilson = entries.Count(x => !IsVisible(x));
        return new(new(query.Role, data.Patch, data.QueueId, data.Region, now, query.IncludeZeroWins, data.Patches, data.Queues, data.Regions,
                data.AvailableRoles ?? []),
            new(entries.Length, visible.Length, entries.Count(x => x.Wins == 0), data.DistinctMatches, hiddenWilson), visible);
    }

    public static bool IsVisible(TierChampion champion) => champion.WilsonLower95 >= MinimumWilsonLower95;
}
