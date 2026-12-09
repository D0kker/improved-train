namespace LolAnalyzer.Application.Builds;

public interface IBuildSnapshotRepository
{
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
