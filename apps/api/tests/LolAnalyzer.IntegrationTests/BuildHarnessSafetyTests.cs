using System.Text.Json;
using Xunit;

namespace LolAnalyzer.IntegrationTests;

public sealed class BuildHarnessSafetyTests
{
    [Fact]
    public async Task RecoveryRejectsManifestFromDifferentTableBeforeUsingClient()
    {
        var path = Path.Combine(Path.GetTempPath(), $"build-harness-invalid-{Guid.NewGuid():N}.json");
        try
        {
            var manifest = new BuildHarnessScenario.HarnessManifest("other-table", Guid.NewGuid().ToString("N"), []);
            await File.WriteAllTextAsync(path, JsonSerializer.Serialize(manifest), TestContext.Current.CancellationToken);
            await Assert.ThrowsAsync<InvalidOperationException>(() => BuildHarnessScenario.CleanupAsync(null!, path, "improved-train-builds-dev", TestContext.Current.CancellationToken));
            Assert.True(File.Exists(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task RecoveryRejectsForeignKeysBeforeUsingClient()
    {
        var path = Path.Combine(Path.GetTempPath(), $"build-harness-invalid-{Guid.NewGuid():N}.json");
        try
        {
            var manifest = new BuildHarnessScenario.HarnessManifest("improved-train-builds-dev", Guid.NewGuid().ToString("N"), [new("MATCH#real", "META#build-v1")]);
            await File.WriteAllTextAsync(path, JsonSerializer.Serialize(manifest), TestContext.Current.CancellationToken);
            await Assert.ThrowsAsync<InvalidOperationException>(() => BuildHarnessScenario.CleanupAsync(null!, path, "improved-train-builds-dev", TestContext.Current.CancellationToken));
            Assert.True(File.Exists(path));
        }
        finally { File.Delete(path); }
    }
}
