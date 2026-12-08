namespace LolAnalyzer.Application.Builds;

public interface IBuildSnapshotRepository
{
    Task<BuildPersistenceResult> SaveAsync(MatchBuildSnapshot snapshot, CancellationToken cancellationToken);
}

public sealed record BuildPersistenceResult(
    int Written,
    int AlreadyPresent,
    int Failed = 0,
    IReadOnlyList<string>? FailedRecords = null)
{
    public bool IsPartial => Failed > 0;
}
