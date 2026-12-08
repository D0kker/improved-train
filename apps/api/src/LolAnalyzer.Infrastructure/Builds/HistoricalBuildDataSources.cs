using LolAnalyzer.Application.Builds;

namespace LolAnalyzer.Infrastructure.Builds;

public sealed class DisabledHistoricalBuildDataSource : IHistoricalBuildDataSource
{
    public Task<HistoricalBuildDataPage> QueryAsync(HistoricalBuildQuery query, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("Historical build persistence is not configured.");
}

public sealed class ConfiguredBuildPatchVersionProvider(BuildApiOptions options) : IBuildPatchVersionProvider
{
    public Task<BuildPatchVersion?> GetCurrentAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(options.DefaultPatch is { } patch
            ? new BuildPatchVersion(patch, "configured-provider", DateTimeOffset.UtcNow)
            : null);
    }

    public Task<IReadOnlyList<BuildPatchVersion>> GetAvailableAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<BuildPatchVersion> patches = options.DefaultPatch is { } patch
            ? [new BuildPatchVersion(patch, "configured-provider", DateTimeOffset.UtcNow)]
            : [];
        return Task.FromResult(patches);
    }
}

public sealed class DynamoDbHistoricalBuildDataSource(DynamoDbBuildRepository repository) : IHistoricalBuildDataSource
{
    public bool CanCache => false; // Do not retain aggregates past source TTL boundaries.
    public async Task<HistoricalBuildDataPage> QueryAsync(HistoricalBuildQuery query, CancellationToken cancellationToken)
    {
        var page = await repository.QueryByDimensionAsync(query.Patch, query.ChampionId, query.Role, query.QueueId,
            query.Limit, query.Cursor, cancellationToken).ConfigureAwait(false);
        var records = page.Items.Select(item => new HistoricalBuildRecord(item.MatchId, item.GameVersion, item.Patch ?? query.Patch,
            item.ChampionId, item.Role ?? query.Role, item.QueueId ?? query.QueueId, item.Win,
            DateTimeOffset.FromUnixTimeMilliseconds(item.GameEndTimestamp), item.FinalItemIds, item.Runes,
            item.SummonerSpell1Id, item.SummonerSpell2Id,
            item.PurchaseSequence.Count == 0 ? null : new PurchaseSequenceResult(item.Patch ?? query.Patch,
                item.PurchaseSequence.Select((value, index) => new PurchaseSequenceStep(index, 0, value, null, null, [], false)).ToArray(), [], item.TimelineComplete),
            item.TimelineComplete)).ToArray();
        return new HistoricalBuildDataPage(records, page.NextCursor, "dynamodb-gsi", true);
    }
}
