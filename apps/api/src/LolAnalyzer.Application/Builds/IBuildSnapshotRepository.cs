namespace LolAnalyzer.Application.Builds;

public interface IBuildSnapshotRepository
{
    Task<bool> TryAdmitAsync(string matchId, CancellationToken cancellationToken) => Task.FromResult(true);
    Task<BuildDeletionResult> DeleteByPuuidAsync(string puuid, CancellationToken cancellationToken) =>
        Task.FromResult(new BuildDeletionResult(0, 0, false));

    Task<BuildPersistenceResult> SaveAsync(MatchBuildSnapshot snapshot, CancellationToken cancellationToken);

    Task<BuildCompletionStatus?> GetCompletionStatusAsync(string platformRegion, string matchId, CancellationToken cancellationToken) =>
        Task.FromResult<BuildCompletionStatus?>(null);

    Task<MatchBuildSnapshot?> GetSnapshotAsync(string platformRegion, string matchId, CancellationToken cancellationToken) =>
        Task.FromResult<MatchBuildSnapshot?>(null);
}

public sealed record BuildCompletionStatus(bool DetailComplete, bool TimelineComplete);

public sealed record BuildPersistenceResult(
    int Written,
    int AlreadyPresent,
    int Failed = 0,
    IReadOnlyList<string>? FailedRecords = null)
{
    public bool IsPartial => Failed > 0;
}

// Verified covers rows registered by the inverse PUUID index. Legacy data
// predating that index requires a separately inventoried migration or purge.
public sealed record BuildDeletionResult(int MatchesDeleted, int RecordsDeleted, bool Verified, bool LegacyCoverageComplete = false);

public sealed class BuildParticipantSuppressedException() : InvalidOperationException("Capture is suppressed by a deletion request.");
