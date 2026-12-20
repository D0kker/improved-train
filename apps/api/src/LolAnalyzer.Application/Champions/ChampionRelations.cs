using LolAnalyzer.Application.Builds;

namespace LolAnalyzer.Application.Champions;

public sealed record RelationAggregate(int ChampionId, string ChampionName, string Role, int Games, int Wins, int BaselineGames, int BaselineWins);
public sealed record ChampionRelationsData(string? Patch, int? QueueId, int Games, int Wins, int DirectObservations,
    IReadOnlyList<RelationAggregate> Rivals, IReadOnlyList<RelationAggregate> Allies);
public sealed record RelationEvidence(int Games, int Wins, int Losses, double WinRate, double BaseWinRate,
    double ReferenceWinRate, double? AllyBaseWinRate, double? ExpectedWinRate, double DifferencePoints,
    double RegularizedDifferencePoints,
    double WilsonLower95, double WilsonUpper95, double DifferenceLower95, double DifferenceUpper95,
    int AdditionalGamesToMinimum, string Support);
public sealed record ChampionRelation(int ChampionId, string ChampionName, string Role, RelationEvidence Evidence);
public sealed record SynergyRole(string Role, int Observations, int Pairs, IReadOnlyList<ChampionRelation> Entries);
public sealed record RelationsCoverage(int Observations, int DirectObservations, double DirectCoveragePercent,
    int RivalPairs, int InsufficientRivalPairs);
public sealed record ChampionRelationsReport(string Availability, InsightsContext Context, IReadOnlyList<ChampionRelation> FavorableMatchups,
    IReadOnlyList<ChampionRelation> EvenMatchups, IReadOnlyList<ChampionRelation> UnfavorableMatchups,
    IReadOnlyList<SynergyRole> TeamSynergies, RelationsCoverage Coverage, string MethodologyVersion);

public sealed class ChampionRelationOptions
{
    public int MinimumGames { get; set; } = 10;
    public int MinimumReferenceGames { get; set; } = 10;
    public double PriorGames { get; set; } = 12;
    public double RelevantDifferencePoints { get; set; } = 3;
    public double ConfidenceMarginPoints { get; set; }
}

public static class ChampionRelationsStatistics
{
    private static readonly string[] Roles = ["TOP", "JUNGLE", "MIDDLE", "BOTTOM", "UTILITY"];

    public static ChampionRelationsReport Calculate(ChampionInsightsQuery query, ChampionRelationsData data, ChampionRelationOptions options, DateTimeOffset generatedAt)
    {
        var minimum = Math.Max(2, options.MinimumGames);
        var minimumReference = Math.Max(2, options.MinimumReferenceGames);
        var prior = Math.Clamp(options.PriorGames, 1, 1000);
        var relevant = Math.Clamp(options.RelevantDifferencePoints / 100, .001, .5);
        var margin = Math.Clamp(options.ConfidenceMarginPoints / 100, 0, .5);
        var baseRate = data.Games > 0 ? (double)data.Wins / data.Games : .5;
        var rivals = data.Rivals.Select(row => Analyze(row, ally: false)).ToArray();
        var allyRoles = Roles.Where(role => role != query.Role && Roles.Contains(query.Role)).Select(role =>
        {
            var pairs = data.Allies.Where(row => row.Role == role).ToArray();
            return new SynergyRole(role, pairs.Sum(row => row.Games), pairs.Length,
                pairs.Select(row => Analyze(row, ally: true)).Where(x => x.Evidence.Support == "favorable")
                    .OrderByDescending(x => x.Evidence.RegularizedDifferencePoints).ThenByDescending(x => x.Evidence.Games)
                    .ThenBy(x => x.ChampionId).Take(5).ToArray());
        }).ToArray();

        var favorable = Ranked("favorable", x => -x.RegularizedDifferencePoints);
        var even = Ranked("even", x => Math.Abs(x.RegularizedDifferencePoints));
        var unfavorable = Ranked("unfavorable", x => x.RegularizedDifferencePoints);
        var availability = favorable.Length + even.Length + unfavorable.Length + allyRoles.Sum(x => x.Entries.Count) > 0
            ? "available" : "insufficient";
        return new(availability, new(query.ChampionId, query.Role, data.Patch, data.QueueId, query.Region, generatedAt),
            favorable, even, unfavorable, allyRoles,
            new(data.Games, data.DirectObservations, data.Games == 0 ? 0 : 100d * data.DirectObservations / data.Games,
                rivals.Length, rivals.Count(x => x.Evidence.Support == "insufficient")), "historical-relations-v1");

        ChampionRelation[] Ranked(string category, Func<RelationEvidence, double> order) =>
            rivals.Where(x => x.Evidence.Support == category).OrderBy(x => order(x.Evidence))
                .ThenByDescending(x => x.Evidence.Games).ThenBy(x => x.ChampionId).Take(5).ToArray();

        ChampionRelation Analyze(RelationAggregate row, bool ally)
        {
            var otherGames = data.Games - row.Games;
            var otherWins = data.Wins - row.Wins;
            var allyGames = row.BaselineGames - row.Games;
            var allyWins = row.BaselineWins - row.Wins;
            var supportedReference = otherGames >= minimumReference && (!ally || allyGames >= minimumReference);
            var reference = otherGames > 0 ? JeffreysRate(otherWins, otherGames) : JeffreysRate(data.Wins, data.Games);
            var allyRate = allyGames > 0 ? JeffreysRate(allyWins, allyGames) : .5;
            var expected = ally ? (reference + allyRate) / 2 : reference;
            var observed = (double)row.Wins / row.Games;
            var regularized = (row.Wins + prior * expected) / (row.Games + prior) - expected;
            var (lo, hi) = BuildStatisticsEngine.Wilson(row.Wins, row.Games);
            var (referenceLo, referenceHi) = otherGames > 0 ? BuildStatisticsEngine.Wilson(otherWins, otherGames) : (0d, 1d);
            // A conservative envelope for synergies avoids assuming that the two
            // reference cohorts (which can share matches) are independent.
            var (allyLo, allyHi) = allyGames > 0 ? BuildStatisticsEngine.Wilson(allyWins, allyGames) : (0d, 1d);
            var low = ally ? lo - (referenceHi + allyHi) / 2 : observed - reference - Norm(observed - lo, referenceHi - reference);
            var high = ally ? hi - (referenceLo + allyLo) / 2 : observed - reference + Norm(hi - observed, reference - referenceLo);
            var support = row.Games < minimum || !supportedReference ? "insufficient"
                : regularized >= relevant && low > margin ? "favorable"
                : regularized <= -relevant && high < -margin ? "unfavorable"
                : low >= -relevant && high <= relevant ? "even" : "insufficient";
            return new(row.ChampionId, row.ChampionName, row.Role,
                new(row.Games, row.Wins, row.Games - row.Wins, 100 * observed, 100 * baseRate,
                    100 * reference, ally && allyGames > 0 ? 100 * allyRate : null,
                    ally && supportedReference ? 100 * expected : null,
                    100 * (observed - expected), 100 * regularized, 100 * lo, 100 * hi,
                    100 * low, 100 * high, Math.Max(0, minimum - row.Games), support));
        }
    }

    private static double Norm(double x, double y) => Math.Sqrt(x * x + y * y);
    private static double JeffreysRate(int wins, int games) => (wins + .5) / (games + 1d);
}
