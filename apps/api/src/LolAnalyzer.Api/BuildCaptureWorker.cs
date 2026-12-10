using LolAnalyzer.Application.Builds;
using LolAnalyzer.Application.Riot;
using LolAnalyzer.Infrastructure.Builds;

namespace LolAnalyzer.Api;

public sealed partial class BuildCaptureWorker(
    DurableBuildCaptureQueue queue,
    IServiceScopeFactory scopeFactory,
    BuildCaptureMetrics metrics,
    ILogger<BuildCaptureWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (!await queue.ProcessNextAsync(CaptureAsync, stoppingToken).ConfigureAwait(false))
                    await Task.Delay(TimeSpan.FromMilliseconds(500), stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception)
            {
                metrics.Record("worker_error");
                LogWorkerUnavailable(logger);
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken).ConfigureAwait(false);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Build capture worker unavailable; durable work retained.")]
    private static partial void LogWorkerUnavailable(ILogger logger);

    public async Task<bool> CaptureAsync(MatchBuildSnapshot snapshot, CancellationToken token)
    {
        using var scope = scopeFactory.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IBuildSnapshotRepository>();
        var status = await repository.GetCompletionStatusAsync(snapshot.PlatformRegion, snapshot.MatchId, token).ConfigureAwait(false);
        if (status is { DetailComplete: true, TimelineComplete: true })
        { metrics.Record("duplicate_complete"); return true; }
        if (!await repository.TryAdmitAsync(snapshot.MatchId, token).ConfigureAwait(false))
        {
            metrics.Record("quota_rejected");
            throw new BuildCaptureDeferredException(new DateTimeOffset(DateTime.UtcNow.Date.AddDays(1), TimeSpan.Zero).AddSeconds(1));
        }
        metrics.Record(status is null ? "new" : "recovering");
        var client = scope.ServiceProvider.GetRequiredService<IRiotApiClient>().ForPlatform(snapshot.PlatformRegion);
        string? timeline = null;
        var authorizationRejected = false;
        try { timeline = await client.GetMatchTimelineAsync(snapshot.MatchId, token).ConfigureAwait(false); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (RiotApiException error) when (error.StatusCode is System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.Unauthorized)
        { authorizationRejected = true; metrics.Record("timeline_authorization_rejected"); }
        catch (Exception) { metrics.Record("timeline_error"); }
        var captured = MatchBuildNormalizer.Normalize(MatchBuildNormalizer.ToRiotMatchData(snapshot), snapshot.PlatformRegion, timeline);
        BuildPersistenceResult result;
        try { result = await repository.SaveAsync(captured, token).ConfigureAwait(false); }
        catch (BuildParticipantSuppressedException) { metrics.Record("suppressed"); return true; }
        var complete = !result.IsPartial && captured.IsDetailComplete && captured.IsTimelineComplete;
        metrics.Record(complete ? "complete" : "partial");
        metrics.Record("participants", captured.Participants.Count);
        metrics.Record("events", captured.Timeline.Count + captured.SupplementalTimeline.Count);
        metrics.Record("participant_frames", captured.ParticipantFrames.Count);
        if (result.IsPartial) metrics.Record("persistence_error", result.Failed);
        if (authorizationRejected) throw new BuildCaptureAuthorizationException();
        return complete;
    }
}
