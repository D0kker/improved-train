using LolAnalyzer.Application.Builds;

namespace LolAnalyzer.Application.Champions;

public sealed record TierListQuery(string Role = "ALL", string? Patch = null, int? QueueId = null,
    string? Region = null, int MinimumGames = 30, bool IncludeZeroWins = false, string SortBy = "wilson");
public sealed record ChampionAggregate(int ChampionId, string ChampionName, string Role, int Games, int Wins);
public sealed record TierListData(IReadOnlyList<ChampionAggregate> Entries, int DistinctMatches,
    string? Patch, int? QueueId, string? Region, IReadOnlyList<string> Patches, IReadOnlyList<int> Queues, IReadOnlyList<string> Regions);
public interface ITierListDataSource
{
    Task<TierListData> ReadAsync(TierListQuery query, CancellationToken cancellationToken);
}
public sealed record TierChampion(int ChampionId, string ChampionName, string Role, int Games, int Wins, int Losses,
    double WinRate, double WilsonLower95, double WilsonUpper95, string Tier, string SampleStatus);
public sealed record TierListContext(string Role, string? Patch, int? QueueId, string? Region, DateTimeOffset GeneratedAt,
    int MinimumGames, bool IncludeZeroWins, string SortBy, IReadOnlyList<string> AvailablePatches,
    IReadOnlyList<int> AvailableQueues, IReadOnlyList<string> AvailableRegions);
public sealed record TierListSummary(int TotalChampionRoleEntries, int VisibleEntries, int HiddenZeroWinEntries,
    int EligibleEntries, int ProvisionalEntries, int DistinctMatches);
public sealed record TierListReport(TierListContext Context, TierListSummary Summary, IReadOnlyList<TierChampion> Champions);

public static class TierListStatistics
{
    public static readonly string[] Tiers = ["S+", "S", "A", "B", "C", "D"];
    public static string Tier(double winRate) => winRate switch
    { >= 54 => "S+", >= 52 => "S", >= 50 => "A", >= 48 => "B", >= 46 => "C", _ => "D" };
    public static string NormalizeRole(string? role) => role?.Trim().ToUpperInvariant() switch
    { "TOP" => "TOP", "JUNGLE" => "JUNGLE", "MID" or "MIDDLE" => "MIDDLE", "ADC" or "BOTTOM" or "BOT" => "BOTTOM", "SUPPORT" or "UTILITY" => "UTILITY", "ALL" or null or "" => "ALL", _ => "UNKNOWN" };

    public static TierListReport Calculate(TierListData data, TierListQuery query, DateTimeOffset now)
    {
        var entries = data.Entries.Select(x =>
        {
            var rate = x.Games == 0 ? 0 : 100d * x.Wins / x.Games;
            var (lower, upper) = BuildStatisticsEngine.Wilson(x.Wins, x.Games);
            return new TierChampion(x.ChampionId, x.ChampionName, x.Role, x.Games, x.Wins, x.Games - x.Wins,
                rate, lower * 100, upper * 100, Tier(rate), x.Games < query.MinimumGames ? "PROVISIONAL" : "ELIGIBLE");
        }).ToArray();
        var visible = entries.Where(x => query.IncludeZeroWins || x.Wins > 0)
            .OrderBy(x => Array.IndexOf(Tiers, x.Tier))
            .ThenByDescending(x => query.SortBy == "winRate" ? x.WinRate : x.WilsonLower95)
            .ThenByDescending(x => x.WinRate).ThenByDescending(x => x.Games).ThenBy(x => x.ChampionId)
            .ThenBy(x => x.Role, StringComparer.Ordinal).ToArray();
        return new(new(query.Role, data.Patch, data.QueueId, data.Region, now, query.MinimumGames, query.IncludeZeroWins,
            query.SortBy, data.Patches, data.Queues, data.Regions),
            new(entries.Length, visible.Length, entries.Length - visible.Length, entries.Count(x => x.SampleStatus == "ELIGIBLE"),
                entries.Count(x => x.SampleStatus == "PROVISIONAL"), data.DistinctMatches), visible);
    }
}
