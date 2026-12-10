using LolAnalyzer.Application.Builds;

namespace LolAnalyzer.Infrastructure.Builds;

// Internal operational entry point. Deliberately not exposed as an anonymous HTTP endpoint.
public sealed class BuildCapturePrivacyService(IBuildSnapshotRepository repository, DurableBuildCaptureQueue queue)
{
    public async Task<BuildDeletionResult> DeleteByPuuidAsync(string puuid, CancellationToken token)
    {
        try { return await repository.DeleteByPuuidAsync(puuid, token).ConfigureAwait(false); }
        finally { await queue.PurgeByPuuidAsync(puuid, CancellationToken.None).ConfigureAwait(false); }
    }
}
