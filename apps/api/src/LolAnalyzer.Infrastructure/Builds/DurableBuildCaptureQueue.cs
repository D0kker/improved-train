using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LolAnalyzer.Application.Builds;
using LolAnalyzer.Application.Riot;

namespace LolAnalyzer.Infrastructure.Builds;

public sealed class BuildCaptureQueueOptions
{
    public const string SectionName = "BuildIntelligence:AutoCapture";
    public bool Enabled { get; set; }
    public bool RealDataAuthorized { get; set; }
    public bool SyntheticDataOnly { get; set; } = true;
    public string Directory { get; set; } = "";
    public int Capacity { get; set; } = 100;
    public int MaxAttempts { get; set; } = 4;
    public int RetentionDays { get; set; } = 1;
    public int RetrySeconds { get; set; } = 30;
    public void Validate(bool development)
    {
        if (!Enabled) return;
        if (string.IsNullOrWhiteSpace(Directory) || !Path.IsPathFullyQualified(Directory)
            || Capacity is < 1 or > 10000 || MaxAttempts is < 1 or > 10 || RetentionDays is < 1 or > 30
            || RetrySeconds is < 1 or > 3600 || (!RealDataAuthorized && !SyntheticDataOnly)
            || (SyntheticDataOnly && !development))
            throw new InvalidOperationException("Invalid build capture configuration or authorization.");
    }
}

// A private persistent volume is required. One process owns the spool, including across restarts.
// Only normalized, evaluated fields are stored; raw Riot payloads and credentials never enter the spool.
[System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Justification = "Durable bounded work queue.")]
public sealed class DurableBuildCaptureQueue : IBuildCaptureDispatcher, IDisposable
{
    private readonly BuildCaptureQueueOptions options;
    private readonly BuildCaptureMetrics metrics;
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly FileStream ownership;
    private readonly IBuildCaptureJobStore? jobStore;
    public DurableBuildCaptureQueue(BuildCaptureQueueOptions options, BuildCaptureMetrics metrics, IBuildCaptureJobStore? jobStore = null)
    {
        this.options = options;
        this.metrics = metrics;
        this.jobStore = jobStore;
        System.IO.Directory.CreateDirectory(options.Directory);
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(options.Directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        ownership = new FileStream(Path.Combine(options.Directory, ".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        // Atomic rename commits a job. Uncommitted temporary files are never acknowledged.
        foreach (var temporary in System.IO.Directory.EnumerateFiles(options.Directory, "*.tmp")) File.Delete(temporary);
        foreach (var path in System.IO.Directory.EnumerateFiles(options.Directory, "*.json"))
        {
            CaptureJob? job;
            try { job = JsonSerializer.Deserialize<CaptureJob>(File.ReadAllText(path)); }
            catch (JsonException) { Quarantine(path); continue; }
            if (job is not null && job.Attempts >= options.MaxAttempts && job.NextAttemptAt != DateTimeOffset.MaxValue)
            {
                File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(job with { Attempts = 0, NextAttemptAt = DateTimeOffset.UtcNow }));
                if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(path + ".tmp", UnixFileMode.UserRead | UnixFileMode.UserWrite);
                File.Move(path + ".tmp", path, true);
                metrics.Record("resumed_parked");
            }
        }
        RefreshPending();
    }

    public async Task ObserveAsync(RiotMatchData match, string platformRegion, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        metrics.Record("consulted");
        if (!options.Enabled || !BuildCaptureEligibility.Allows(match)
            || (options.SyntheticDataOnly && !match.RiotMatchId.StartsWith("QA-", StringComparison.Ordinal))) return;
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (match.Participants.Any(participant => File.Exists(SuppressionPath(participant.Puuid))))
            { metrics.Record("suppressed"); return; }
            var path = JobPath(match.RiotMatchId);
            if (File.Exists(path))
            {
                var pending = JsonSerializer.Deserialize<CaptureJob>(await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false));
                if (pending is not null && pending.Attempts >= options.MaxAttempts && pending.NextAttemptAt <= DateTimeOffset.UtcNow)
                {
                    await WriteAsync(path, pending with { Attempts = 0, NextAttemptAt = DateTimeOffset.UtcNow }, cancellationToken).ConfigureAwait(false);
                    metrics.Record("resumed_parked");
                }
                metrics.Record("duplicate_pending"); return;
            }
            if (System.IO.Directory.EnumerateFiles(options.Directory, "*.json").Take(options.Capacity).Count() >= options.Capacity)
            { metrics.Record("rejected_capacity"); return; }
            var snapshot = MatchBuildNormalizer.Normalize(match with { RawJson = "" }, platformRegion, null);
            var job = new CaptureJob(snapshot, DateTimeOffset.UtcNow, 0, DateTimeOffset.UtcNow);
            await WriteAsync(path, job, cancellationToken).ConfigureAwait(false);
            await RecordJobAsync(match.RiotMatchId, "queued", 0, cancellationToken).ConfigureAwait(false);
            metrics.Record("enqueued");
            RefreshPending();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        { metrics.Record("enqueue_error"); }
        finally
        {
            gate.Release();
            metrics.Duration("admission", Stopwatch.GetElapsedTime(started));
        }
    }

    public async Task<bool> ProcessNextAsync(Func<MatchBuildSnapshot, CancellationToken, Task<bool>> capture, CancellationToken token)
    {
        if (!options.Enabled) return false;
        string? path = null;
        CaptureJob? job = null;
        await gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            foreach (var invalid in System.IO.Directory.EnumerateFiles(options.Directory, "*.invalid"))
                if (File.GetLastWriteTimeUtc(invalid).AddDays(options.RetentionDays) <= DateTime.UtcNow)
                { File.Delete(invalid); metrics.Record("expired_corrupt_job"); }
            foreach (var candidate in System.IO.Directory.EnumerateFiles(options.Directory, "*.json").Order(StringComparer.Ordinal))
            {
                CaptureJob? item;
                try { item = JsonSerializer.Deserialize<CaptureJob>(await File.ReadAllTextAsync(candidate, token).ConfigureAwait(false)); }
                catch (JsonException) { Quarantine(candidate); continue; }
                if (item is null) { Quarantine(candidate); continue; }
                if (item.CreatedAt.AddDays(options.RetentionDays) <= DateTimeOffset.UtcNow)
                { File.Delete(candidate); metrics.Record("expired_job"); continue; }
                if ((options.SyntheticDataOnly && !item.Snapshot.MatchId.StartsWith("QA-", StringComparison.Ordinal))
                    || !BuildCaptureEligibility.Allows(MatchBuildNormalizer.ToRiotMatchData(item.Snapshot)))
                { metrics.Record("blocked_job"); continue; }
                if (item.NextAttemptAt > DateTimeOffset.UtcNow || item.Attempts >= options.MaxAttempts) continue;
                path = candidate;
                job = item;
                break;
            }
            RefreshPending();
        }
        finally { gate.Release(); }
        if (job is null || path is null) return false;
        await RecordJobAsync(job.Snapshot.MatchId, "processing", job.Attempts, token).ConfigureAwait(false);
        var started = Stopwatch.GetTimestamp();
        bool complete;
        DateTimeOffset? deferredUntil = null;
        var authorizationRejected = false;
        try { complete = await capture(job.Snapshot, token).ConfigureAwait(false); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (BuildCaptureDeferredException deferred) { deferredUntil = deferred.RetryAt; complete = false; }
        catch (BuildCaptureAuthorizationException) { authorizationRejected = true; complete = false; }
        catch (Exception) { metrics.Record("persistence_error"); complete = false; }
        await gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            if (!File.Exists(path)) return true; // An explicit privacy purge may remove an active job.
            if (complete)
            {
                await RecordJobAsync(job.Snapshot.MatchId, "complete", job.Attempts, token).ConfigureAwait(false);
                File.Delete(path);
            }
            else if (deferredUntil.HasValue)
            {
                await RecordJobAsync(job.Snapshot.MatchId, "queued", job.Attempts, token).ConfigureAwait(false);
                await WriteAsync(path, job with { NextAttemptAt = deferredUntil.Value }, token).ConfigureAwait(false);
            }
            else
            {
                metrics.Record("retry");
                var attempts = authorizationRejected ? options.MaxAttempts : job.Attempts + 1;
                if (attempts >= options.MaxAttempts) metrics.Record("parked_job");
                await RecordJobAsync(job.Snapshot.MatchId, attempts >= options.MaxAttempts ? "parked" : "queued", attempts, token).ConfigureAwait(false);
                await WriteAsync(path, job with
                {
                    Attempts = attempts,
                    NextAttemptAt = authorizationRejected ? DateTimeOffset.MaxValue : DateTimeOffset.UtcNow.AddSeconds(options.RetrySeconds * Math.Pow(2, attempts - 1) * (0.75 + Random.Shared.NextDouble() * 0.5))
                }, token).ConfigureAwait(false);
            }
            RefreshPending();
        }
        finally { gate.Release(); metrics.Duration("capture", Stopwatch.GetElapsedTime(started)); }
        return true;
    }

    private async Task RecordJobAsync(string matchId, string state, int attempts, CancellationToken token)
    {
        if (jobStore is null) return;
        try { await jobStore.RecordAsync(matchId, state, attempts, token).ConfigureAwait(false); }
        catch (Exception) when (!token.IsCancellationRequested) { metrics.Record("job_ledger_error"); }
    }

    // Call through BuildCapturePrivacyService so DynamoDB suppression is committed first.
    public async Task<int> PurgeByPuuidAsync(string puuid, CancellationToken token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(puuid);
        await gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            await using (var suppression = new FileStream(SuppressionPath(puuid), FileMode.Create, FileAccess.Write, FileShare.None, 1, FileOptions.WriteThrough))
            { suppression.Flush(true); }
            var deleted = 0;
            foreach (var path in System.IO.Directory.EnumerateFiles(options.Directory, "*.json"))
            {
                CaptureJob? job;
                try { job = JsonSerializer.Deserialize<CaptureJob>(await File.ReadAllTextAsync(path, token).ConfigureAwait(false)); }
                catch (JsonException) { Quarantine(path); continue; }
                if (job?.Snapshot.Participants.Any(participant => participant.Puuid == puuid) == true)
                { File.Delete(path); deleted++; }
            }
            // Corrupt records cannot be attributed safely; remove only this spool's quarantined jobs.
            foreach (var path in System.IO.Directory.EnumerateFiles(options.Directory, "*.invalid")) File.Delete(path);
            metrics.Record("privacy_jobs_removed", deleted);
            RefreshPending();
            return deleted;
        }
        finally { gate.Release(); }
    }

    private void Quarantine(string path)
    {
        File.Move(path, path + ".invalid", true);
        metrics.Record("corrupt_job");
    }

    private string SuppressionPath(string puuid) => Path.Combine(options.Directory, "SUPPRESSED-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(puuid))));
    private string JobPath(string matchId) => Path.Combine(options.Directory, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(matchId))) + ".json");
    private static async Task WriteAsync(string path, CaptureJob job, CancellationToken token)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(job);
        if (bytes.Length > 1024 * 1024) throw new IOException("Normalized capture job exceeds limit.");
        await using (var stream = new FileStream(path + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
        {
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(path + ".tmp", UnixFileMode.UserRead | UnixFileMode.UserWrite);
            await stream.WriteAsync(bytes, token).ConfigureAwait(false);
            stream.Flush(true);
        }
        File.Move(path + ".tmp", path, true);
    }
    private void RefreshPending() => metrics.Pending(System.IO.Directory.EnumerateFiles(options.Directory, "*.json").LongCount());
    public void Dispose() { ownership.Dispose(); gate.Dispose(); }
    public sealed record CaptureJob(MatchBuildSnapshot Snapshot, DateTimeOffset CreatedAt, int Attempts, DateTimeOffset NextAttemptAt);
}

public sealed class BuildCaptureAuthorizationException : Exception;
