using System.Globalization;

namespace LolAnalyzer.Application.Builds;

public sealed record BuildStatisticsOptions(int MinimumSampleSize = 10)
{
    public void Validate() => ArgumentOutOfRangeException.ThrowIfLessThan(MinimumSampleSize, 1);
}

public sealed record BuildStatisticsQuery(string Patch, int ChampionId, string Role, int QueueId)
{
    public string DimensionKey => $"{Patch}|{ChampionId.ToString(CultureInfo.InvariantCulture)}|{Role.Trim().ToUpperInvariant()}|{QueueId.ToString(CultureInfo.InvariantCulture)}";
}

public sealed record BuildObservation(
    string Patch,
    int ChampionId,
    string Role,
    int QueueId,
    bool Win,
    IReadOnlyList<int?>? FinalItemIds,
    RuneSnapshot? Runes,
    int? SummonerSpell1Id,
    int? SummonerSpell2Id,
    PurchaseSequenceResult? PurchaseSequence);

public sealed record BuildStatisticsReport(
    BuildStatisticsQuery Query,
    int SampleSize,
    int Wins,
    double WinRate,
    double WilsonLower95,
    double WilsonUpper95,
    bool MeetsMinimumSample,
    IReadOnlyDictionary<int, int> ItemFrequency,
    IReadOnlyDictionary<string, int> RuneCombinationFrequency,
    IReadOnlyDictionary<string, int> SummonerSpellFrequency,
    IReadOnlyDictionary<string, int> PurchaseSequenceFrequency);

public sealed class BuildStatisticsEngine
{
    private const double Z95 = 1.959963984540054;

    public static BuildStatisticsReport Aggregate(IEnumerable<BuildObservation> observations, BuildStatisticsQuery query, BuildStatisticsOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(observations);
        ArgumentNullException.ThrowIfNull(query);
        options ??= new BuildStatisticsOptions();
        options.Validate();
        var selected = observations.Where(observation => Matches(observation, query)).ToArray();
        var sampleSize = selected.Length;
        var wins = selected.Count(observation => observation.Win);
        var (lower, upper) = Wilson(wins, sampleSize);
        return new BuildStatisticsReport(query, sampleSize, wins, sampleSize == 0 ? 0 : (double)wins / sampleSize,
            lower, upper, sampleSize >= options.MinimumSampleSize,
            CountItems(selected), CountRunes(selected), CountSpells(selected), CountSequences(selected));
    }

    private static bool Matches(BuildObservation observation, BuildStatisticsQuery query) =>
        string.Equals(observation.Patch, query.Patch, StringComparison.Ordinal)
        && observation.ChampionId == query.ChampionId
        && string.Equals(observation.Role.Trim(), query.Role.Trim(), StringComparison.OrdinalIgnoreCase)
        && observation.QueueId == query.QueueId;

    private static Dictionary<int, int> CountItems(IEnumerable<BuildObservation> observations) => observations
        .SelectMany(observation => observation.FinalItemIds ?? [])
        .Where(item => item is > 0).Select(item => item!.Value)
        .GroupBy(item => item).ToDictionary(group => group.Key, group => group.Count());

    private static Dictionary<string, int> CountRunes(IEnumerable<BuildObservation> observations) => observations
        .Where(observation => observation.Runes is not null)
        .GroupBy(observation => $"{observation.Runes!.PrimaryStyle ?? "?"}/{observation.Runes.SecondaryStyle ?? "?"}/{string.Join(',', observation.Runes.Selections)}")
        .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);

    private static Dictionary<string, int> CountSpells(IEnumerable<BuildObservation> observations) => observations
        .GroupBy(observation => $"{observation.SummonerSpell1Id?.ToString(CultureInfo.InvariantCulture) ?? "?"}/{observation.SummonerSpell2Id?.ToString(CultureInfo.InvariantCulture) ?? "?"}")
        .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);

    private static Dictionary<string, int> CountSequences(IEnumerable<BuildObservation> observations) => observations
        .Where(observation => observation.PurchaseSequence is not null)
        .GroupBy(observation => string.Join('>', observation.PurchaseSequence!.Steps.Select(step => $"{step.Action}:{step.ItemId?.ToString(CultureInfo.InvariantCulture) ?? "?"}")))
        .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);

    public static (double Lower, double Upper) Wilson(int successes, int trials)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(trials);
        if (successes < 0 || successes > trials) throw new ArgumentOutOfRangeException(nameof(successes));
        if (trials == 0) return (0, 0);
        var proportion = (double)successes / trials;
        var denominator = 1 + (Z95 * Z95 / trials);
        var center = (proportion + (Z95 * Z95 / (2d * trials))) / denominator;
        var margin = Z95 * Math.Sqrt((proportion * (1 - proportion) / trials) + (Z95 * Z95 / (4d * trials * trials))) / denominator;
        return (Math.Max(0, center - margin), Math.Min(1, center + margin));
    }
}
