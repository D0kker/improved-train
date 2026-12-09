namespace LolAnalyzer.Application.Builds;

public enum HistoricalBuildView
{
    Summary,
    Items,
    Runes,
    SummonerSpells,
    PurchaseOrder
}

public sealed record HistoricalBuildQuery(
    string Patch,
    int ChampionId,
    string Role,
    int QueueId,
    int MinimumSampleSize,
    int Limit,
    string? Cursor,
    HistoricalBuildView View);

public sealed record HistoricalBuildRecord(
    string MatchId,
    string? GameVersion,
    string Patch,
    int ChampionId,
    string Role,
    int QueueId,
    bool Win,
    DateTimeOffset GameEndTimestamp,
    IReadOnlyList<int?> FinalItemIds,
    RuneSnapshot? Runes,
    int? SummonerSpell1Id,
    int? SummonerSpell2Id,
    PurchaseSequenceResult? PurchaseSequence,
    bool TimelineComplete);

public sealed record HistoricalBuildDataPage(
    IReadOnlyList<HistoricalBuildRecord> Records,
    string? NextCursor,
    string Source,
    bool IsEventuallyConsistent);

public interface IHistoricalBuildDataSource
{
    bool CanCache => true;
    Task<HistoricalBuildDataPage> QueryAsync(HistoricalBuildQuery query, CancellationToken cancellationToken);
}

public sealed record BuildPatchVersion(string Patch, string Source, DateTimeOffset ObservedAt);

public interface IBuildPatchVersionProvider
{
    Task<BuildPatchVersion?> GetCurrentAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<BuildPatchVersion>> GetAvailableAsync(CancellationToken cancellationToken);
}

public sealed record HistoricalBuildCoverage(
    int RecordsReturned,
    int CompleteTimelines,
    int PartialTimelines,
    bool MeetsMinimumSample,
    bool IsSampleLimited);

public sealed record HistoricalBuildApiResponse(
    string RequestedPatch,
    string EffectivePatch,
    IReadOnlyList<string> IncludedGameVersions,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? AnalyzedFrom,
    DateTimeOffset? AnalyzedTo,
    int SampleSize,
    int Wins,
    double WinRate,
    double WilsonLower95,
    double WilsonUpper95,
    HistoricalBuildCoverage Coverage,
    bool IsFallback,
    string Source,
    HistoricalBuildView View,
    IReadOnlyDictionary<int, int> ItemFrequency,
    IReadOnlyDictionary<string, int> RuneCombinationFrequency,
    IReadOnlyDictionary<string, int> SummonerSpellFrequency,
    IReadOnlyDictionary<string, int> PurchaseSequenceFrequency,
    string? NextCursor);

public sealed record HistoricalBuildPatchesResponse(
    string? CurrentPatch,
    IReadOnlyList<BuildPatchVersion> Available,
    string Source);
