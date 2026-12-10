using System.Diagnostics.Metrics;
using LolAnalyzer.Application.Riot;

namespace LolAnalyzer.Application.Builds;

public interface IBuildCaptureDispatcher
{
    Task ObserveAsync(RiotMatchData match, string platformRegion, CancellationToken cancellationToken);
}

public static class BuildCaptureEligibility
{
    public static bool Allows(RiotMatchData match) => match.GameEndTimestamp != default
        && match.GameMode == "CLASSIC" && match.GameType == "MATCHED_GAME" && match.MapId == 11
        && match.QueueId is 400 or 420 or 430 or 440 or 480 or 490
        && match.Participants.Count == 10
        && match.Participants.All(p => !string.IsNullOrWhiteSpace(p.Puuid) && p.ParticipantId > 0)
        && match.Participants.Select(p => p.Puuid).Distinct(StringComparer.Ordinal).Count() == 10
        && match.Participants.Select(p => p.ParticipantId).Distinct().Count() == 10
        && match.Participants.GroupBy(p => p.TeamId).Count() == 2
        && match.Participants.GroupBy(p => p.TeamId).All(team => team.Count() == 5);
}

public sealed class BuildCaptureMetrics : IDisposable
{
    private readonly Meter meter = new("LolAnalyzer.BuildCapture");
    private readonly Counter<long> events;
    private readonly Histogram<double> latency;
    private long pending;
    private readonly object gate = new();
    private readonly Dictionary<string, long> counts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, double> durations = new(StringComparer.Ordinal);
    private double readUnits, writeUnits;
    private readonly Counter<double> capacity;
    public BuildCaptureMetrics()
    {
        capacity = meter.CreateCounter<double>("build.storage.capacity", "unit");
        events = meter.CreateCounter<long>("build.capture.events");
        latency = meter.CreateHistogram<double>("build.capture.duration", "ms");
        meter.CreateObservableGauge("build.capture.pending", () => Interlocked.Read(ref pending));
    }
    public void Record(string outcome, long count = 1)
    {
        events.Add(count, new KeyValuePair<string, object?>("outcome", outcome));
        lock (gate) counts[outcome] = counts.GetValueOrDefault(outcome) + count;
    }
    public void Duration(string stage, TimeSpan duration)
    {
        latency.Record(duration.TotalMilliseconds, new KeyValuePair<string, object?>("stage", stage));
        lock (gate) durations[stage] = durations.GetValueOrDefault(stage) + duration.TotalMilliseconds;
    }
    public void RecordCapacity(double? read, double? write)
    {
        if (read.HasValue) capacity.Add(read.Value, new KeyValuePair<string, object?>("kind", "read"));
        if (write.HasValue) capacity.Add(write.Value, new KeyValuePair<string, object?>("kind", "write"));
        lock (gate) { readUnits += read ?? 0; writeUnits += write ?? 0; }
    }
    public BuildCaptureMetricSnapshot Snapshot()
    {
        lock (gate) return new(Interlocked.Read(ref pending), new Dictionary<string, long>(counts),
            new Dictionary<string, double>(durations), readUnits, writeUnits);
    }
    public void Pending(long count) => Interlocked.Exchange(ref pending, count);
    public void Dispose() => meter.Dispose();
}

public sealed record BuildCaptureMetricSnapshot(long Pending, IReadOnlyDictionary<string, long> Counts, IReadOnlyDictionary<string, double> TotalMilliseconds, double ObservedReadUnits, double ObservedWriteUnits);

public sealed class BuildCaptureDeferredException(DateTimeOffset retryAt) : Exception("Capture deferred by daily quota.")
{
    public DateTimeOffset RetryAt { get; } = retryAt;
}
