using LolAnalyzer.Application.Builds;
using LolAnalyzer.Infrastructure.Builds;
using LolAnalyzer.Testing;
using Xunit;

namespace LolAnalyzer.UnitTests;

public sealed class DurableBuildCaptureTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "auto-capture-" + Guid.NewGuid().ToString("N"));
    private readonly BuildCaptureMetrics metrics = new();
    private BuildCaptureQueueOptions Options(int capacity = 100) => new() { Enabled = true, Directory = directory, Capacity = capacity };

    [Fact]
    public async Task AuthorizationFailureStaysParkedAcrossRestartAndRepeatedObservation()
    {
        var options = Options();
        using (var queue = new DurableBuildCaptureQueue(options, metrics))
        {
            await queue.ObserveAsync(StatelessFixture.Match("QA-denied"), "la1", CancellationToken.None);
            Assert.True(await queue.ProcessNextAsync((_, _) => throw new BuildCaptureAuthorizationException(), CancellationToken.None));
        }
        using var recovered = new DurableBuildCaptureQueue(options, metrics);
        await recovered.ObserveAsync(StatelessFixture.Match("QA-denied"), "la1", CancellationToken.None);
        Assert.False(await recovered.ProcessNextAsync((_, _) => Task.FromResult(true), CancellationToken.None));
        Assert.Single(Directory.GetFiles(directory, "*.json"));
    }

    [Fact]
    public async Task ConcurrentObservationsAreDurableAndSingleFlightAcrossRestart()
    {
        var options = Options();
        using (var queue = new DurableBuildCaptureQueue(options, metrics))
        {
            await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => queue.ObserveAsync(StatelessFixture.Match("QA-target"), "la1", CancellationToken.None)));
            Assert.Single(Directory.GetFiles(directory, "*.json"));
        }
        using var recovered = new DurableBuildCaptureQueue(options, metrics);
        var calls = 0;
        Assert.True(await recovered.ProcessNextAsync((snapshot, _) =>
        {
            calls++;
            Assert.Equal(10, snapshot.Participants.Count);
            Assert.Equal("QA-target", snapshot.MatchId);
            return Task.FromResult(true);
        }, CancellationToken.None));
        Assert.Equal(1, calls);
        Assert.Empty(Directory.GetFiles(directory, "*.json"));
    }

    [Fact]
    public async Task CancellationDuringPersistenceRetainsAcknowledgedWorkForRestart()
    {
        var options = Options();
        using (var queue = new DurableBuildCaptureQueue(options, metrics))
        {
            await queue.ObserveAsync(StatelessFixture.Match("QA-target"), "la1", CancellationToken.None);
            using var cancel = new CancellationTokenSource();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => queue.ProcessNextAsync((_, _) =>
            {
                cancel.Cancel();
                return Task.FromCanceled<bool>(cancel.Token);
            }, cancel.Token));
        }
        using var recovered = new DurableBuildCaptureQueue(options, metrics);
        Assert.True(await recovered.ProcessNextAsync((_, _) => Task.FromResult(true), CancellationToken.None));
        Assert.Empty(Directory.GetFiles(directory, "*.json"));
    }

    [Fact]
    public async Task BoundedAdmissionAndSyntheticGuardDoNotEraseAcceptedWork()
    {
        using var queue = new DurableBuildCaptureQueue(Options(1), metrics);
        await queue.ObserveAsync(StatelessFixture.Match("LA1_REAL"), "la1", CancellationToken.None);
        Assert.Empty(Directory.GetFiles(directory, "*.json"));
        await queue.ObserveAsync(StatelessFixture.Match("QA-first"), "la1", CancellationToken.None);
        await queue.ObserveAsync(StatelessFixture.Match("QA-second"), "la1", CancellationToken.None);
        Assert.Single(Directory.GetFiles(directory, "*.json"));
        await queue.ProcessNextAsync((snapshot, _) =>
        {
            Assert.Equal("QA-first", snapshot.MatchId);
            return Task.FromResult(true);
        }, CancellationToken.None);
    }

    [Fact]
    public async Task FailedPersistenceRetainsJobAndOnlyOneProcessOwnsSpool()
    {
        using var queue = new DurableBuildCaptureQueue(Options(), metrics);
        Assert.Throws<IOException>(() => new DurableBuildCaptureQueue(Options(), metrics));
        await queue.ObserveAsync(StatelessFixture.Match("QA-target"), "la1", CancellationToken.None);
        Assert.True(await queue.ProcessNextAsync((_, _) => throw new IOException("Synthetic outage"), CancellationToken.None));
        Assert.Single(Directory.GetFiles(directory, "*.json"));
        Assert.False(await queue.ProcessNextAsync((_, _) => Task.FromResult(true), CancellationToken.None));
    }

    [Fact]
    public async Task DisabledFlagNeverCreatesWork()
    {
        var options = Options();
        options.Enabled = false;
        using var queue = new DurableBuildCaptureQueue(options, metrics);
        await queue.ObserveAsync(StatelessFixture.Match("QA-target"), "la1", CancellationToken.None);
        Assert.Empty(Directory.GetFiles(directory, "*.json"));
    }
    [Fact]
    public async Task PrivacyPurgeRemovesOnlyJobsContainingRequestedParticipant()
    {
        using var queue = new DurableBuildCaptureQueue(Options(), metrics);
        await queue.ObserveAsync(StatelessFixture.Match("QA-target"), "la1", CancellationToken.None);
        var participant = StatelessFixture.Match("QA-target").Participants[0].Puuid;
        Assert.Equal(1, await queue.PurgeByPuuidAsync(participant, CancellationToken.None));
        Assert.Empty(Directory.GetFiles(directory, "*.json"));
        Assert.False(await queue.ProcessNextAsync((_, _) => Task.FromResult(true), CancellationToken.None));
        await queue.ObserveAsync(StatelessFixture.Match("QA-target"), "la1", CancellationToken.None);
        Assert.Empty(Directory.GetFiles(directory, "*.json"));
    }

    [Fact]
    public async Task QuotaDeferralDoesNotConsumePersistenceRetryBudget()
    {
        using var queue = new DurableBuildCaptureQueue(Options(), metrics);
        await queue.ObserveAsync(StatelessFixture.Match("QA-target"), "la1", CancellationToken.None);
        Assert.True(await queue.ProcessNextAsync((_, _) => throw new BuildCaptureDeferredException(DateTimeOffset.UtcNow.AddDays(1)), CancellationToken.None));
        var json = await File.ReadAllTextAsync(Assert.Single(Directory.GetFiles(directory, "*.json")), TestContext.Current.CancellationToken);
        var job = System.Text.Json.JsonSerializer.Deserialize<DurableBuildCaptureQueue.CaptureJob>(json);
        Assert.Equal(0, job!.Attempts);
        Assert.False(await queue.ProcessNextAsync((_, _) => Task.FromResult(true), CancellationToken.None));
    }

    [Fact]
    public async Task CorruptJobIsQuarantinedWithoutBlockingOtherWork()
    {
        var options = Options();
        Directory.CreateDirectory(directory);
        await File.WriteAllTextAsync(Path.Combine(directory, "broken.json"), "invalid", TestContext.Current.CancellationToken);
        using var queue = new DurableBuildCaptureQueue(options, metrics);
        await queue.ObserveAsync(StatelessFixture.Match("QA-target"), "la1", CancellationToken.None);
        Assert.True(await queue.ProcessNextAsync((_, _) => Task.FromResult(true), CancellationToken.None));
        Assert.Single(Directory.GetFiles(directory, "*.invalid"));
        Assert.Empty(Directory.GetFiles(directory, "*.json"));
    }

    [Fact]
    public void RealCaptureRequiresAuthorizationAndSyntheticModeRequiresDevelopment()
    {
        var options = Options();
        options.SyntheticDataOnly = false;
        Assert.Throws<InvalidOperationException>(() => options.Validate(development: true));
        options.RealDataAuthorized = true;
        options.Validate(development: true);
        options.SyntheticDataOnly = true;
        Assert.Throws<InvalidOperationException>(() => options.Validate(development: false));
    }

    public void Dispose() { metrics.Dispose(); if (Directory.Exists(directory)) Directory.Delete(directory, true); }
}
