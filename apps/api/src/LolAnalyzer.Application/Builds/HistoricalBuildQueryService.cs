using LolAnalyzer.Application.Riot;

namespace LolAnalyzer.Application.Builds;

public sealed class HistoricalBuildQueryService(
    IHistoricalBuildDataSource dataSource,
    IBuildPatchVersionProvider patchProvider,
    IRiotResponseCache cache,
    BuildApiOptions options)
{
    public async Task<HistoricalBuildApiResponse> QueryAsync(
        int championId,
        string? patch,
        string? role,
        int? queueId,
        int? minimumSampleSize,
        int? limit,
        string? cursor,
        HistoricalBuildView view,
        CancellationToken cancellationToken)
    {
        Validate(championId, patch, role, queueId, minimumSampleSize, limit, cursor);
        var requestedPatch = patch?.Trim() ?? "current";
        var effectivePatch = await ResolvePatchAsync(patch, cancellationToken).ConfigureAwait(false);
        var effectiveRole = role!.Trim().ToUpperInvariant();
        var effectiveQueue = queueId!.Value;
        var effectiveMinimum = minimumSampleSize ?? 10;
        var effectiveLimit = limit ?? Math.Min(options.MaxLimit, 20);
        if (!dataSource.CanCache)
            return await QueryUncachedAsync(new HistoricalBuildQuery(effectivePatch, championId, effectiveRole, effectiveQueue,
                effectiveMinimum, effectiveLimit, cursor, view), requestedPatch, cancellationToken).ConfigureAwait(false);
        var key = $"build-api-v1:{effectivePatch}:{championId}:{effectiveRole}:{effectiveQueue}:{effectiveMinimum}:{effectiveLimit}:{view}:{cursor ?? "first"}";
        var cached = await cache.GetOrCreateAsync<HistoricalBuildApiResponse>(key, TimeSpan.FromSeconds(options.CacheTtlSeconds), "historical-builds",
            async token => (HistoricalBuildApiResponse?)await QueryUncachedAsync(new HistoricalBuildQuery(effectivePatch, championId, effectiveRole, effectiveQueue,
                effectiveMinimum, effectiveLimit, cursor, view), requestedPatch, token).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
        return cached ?? throw new InvalidOperationException("Historical build query returned no response.");
    }

    public async Task<HistoricalBuildPatchesResponse> GetPatchesAsync(CancellationToken cancellationToken)
    {
        var available = await patchProvider.GetAvailableAsync(cancellationToken).ConfigureAwait(false);
        var current = await patchProvider.GetCurrentAsync(cancellationToken).ConfigureAwait(false);
        return new HistoricalBuildPatchesResponse(current?.Patch, available, current?.Source ?? "configured-provider");
    }

    private async Task<HistoricalBuildApiResponse> QueryUncachedAsync(HistoricalBuildQuery query, string requestedPatch, CancellationToken cancellationToken)
    {
        var page = await dataSource.QueryAsync(query, cancellationToken).ConfigureAwait(false);
        var observations = page.Records.Select(record => new BuildObservation(record.Patch, record.ChampionId, record.Role,
            record.QueueId, record.Win, record.FinalItemIds, record.Runes, record.SummonerSpell1Id,
            record.SummonerSpell2Id, record.PurchaseSequence)).ToArray();
        var report = BuildStatisticsEngine.Aggregate(observations,
            new BuildStatisticsQuery(query.Patch, query.ChampionId, query.Role, query.QueueId),
            new BuildStatisticsOptions(query.MinimumSampleSize));
        var timestamps = page.Records.Select(record => record.GameEndTimestamp).OrderBy(value => value).ToArray();
        return new HistoricalBuildApiResponse(requestedPatch, query.Patch,
            page.Records.Select(record => record.GameVersion).Where(version => !string.IsNullOrWhiteSpace(version)).Select(version => version!)
                .Distinct(StringComparer.Ordinal).OrderBy(version => version, StringComparer.Ordinal).ToArray(),
            DateTimeOffset.UtcNow, timestamps.Length == 0 ? null : timestamps[0], timestamps.Length == 0 ? null : timestamps[^1], report.SampleSize, report.Wins,
            report.WinRate, report.WilsonLower95, report.WilsonUpper95,
            new HistoricalBuildCoverage(page.Records.Count, page.Records.Count(record => record.TimelineComplete),
                page.Records.Count(record => !record.TimelineComplete), report.MeetsMinimumSample, page.NextCursor is not null),
            false,
            page.Source, query.View, report.ItemFrequency, report.RuneCombinationFrequency,
            report.SummonerSpellFrequency, report.PurchaseSequenceFrequency, page.NextCursor);
    }

    private async Task<string> ResolvePatchAsync(string? patch, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(patch)) return NormalizeRequiredPatch(patch);
        var configured = await patchProvider.GetCurrentAsync(cancellationToken).ConfigureAwait(false);
        var fallback = options.DefaultPatch ?? configured?.Patch;
        return NormalizeRequiredPatch(fallback ?? throw new InvalidOperationException("No historical build patch is configured."));
    }

    private void Validate(int championId, string? patch, string? role, int? queueId, int? minimumSampleSize, int? limit, string? cursor)
    {
        if (championId is < 1 or > 10000 || string.IsNullOrWhiteSpace(role) || role.Length > 32 || queueId is < 0 or > 10000
            || minimumSampleSize.HasValue && (minimumSampleSize.Value < 1 || minimumSampleSize.Value > options.MaxMinimumSampleSize)
            || limit.HasValue && (limit.Value < 1 || limit.Value > options.MaxLimit)
            || cursor is not null && cursor.Length > 2048)
            throw new ArgumentException("Historical build filters are invalid.");
        if (patch is not null && !string.Equals(patch, "current", StringComparison.OrdinalIgnoreCase)) NormalizeRequiredPatch(patch);
    }

    private static string NormalizeRequiredPatch(string patch) => MatchBuildNormalizer.NormalizePatch(patch) ?? throw new ArgumentException("Patch must use major.minor format.");
}
