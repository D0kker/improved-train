using Xunit;

namespace LolAnalyzer.IntegrationTests;

public sealed class BuildHarnessAwsTests(ITestOutputHelper output)
{
    public static bool IsAwsOptIn => Environment.GetEnvironmentVariable("BUILD_INTEL_AWS_OPT_IN") == "true";

    [Fact(Skip = "Explicit AWS Development opt-in required.", SkipUnless = nameof(IsAwsOptIn))]
    public async Task AwsDevelopmentSyntheticScenarioOrManifestRecovery()
    {
        const string table = "improved-train-builds-dev";
        if (Environment.GetEnvironmentVariable("BUILD_INTEL_AWS_ACCOUNT") != HarnessConnection.AccountId ||
            Environment.GetEnvironmentVariable("BUILD_INTEL_AWS_REGION") != HarnessConnection.Region ||
            Environment.GetEnvironmentVariable("BUILD_INTEL_AWS_TABLE") != table ||
            Environment.GetEnvironmentVariable("BUILD_INTEL_AWS_PROFILE") != HarnessConnection.Profile)
            throw new InvalidOperationException("Explicit Development account, region, table and profile are required.");
        var role = Environment.GetEnvironmentVariable("BUILD_INTEL_AWS_ROLE") ?? "";
        var manifestDirectory = Environment.GetEnvironmentVariable("BUILD_INTEL_MANIFEST_DIRECTORY");
        if (string.IsNullOrWhiteSpace(manifestDirectory) || !Path.IsPathFullyQualified(manifestDirectory))
            throw new InvalidOperationException("An absolute persistent manifest directory is required.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(3));
        using var connection = await HarnessConnection.CreateAwsAsync(HarnessConnection.Profile, role, timeout.Token);
        var recovery = Environment.GetEnvironmentVariable("BUILD_INTEL_CLEANUP_MANIFEST");
        if (!string.IsNullOrWhiteSpace(recovery))
        {
            var root = Path.GetFullPath(manifestDirectory) + Path.DirectorySeparatorChar;
            var file = Path.GetFullPath(recovery);
            if (!file.StartsWith(root, StringComparison.Ordinal) || !Path.GetFileName(file).StartsWith("build-harness-", StringComparison.Ordinal))
                throw new InvalidOperationException("Recovery manifest must be inside the manifest directory.");
            await BuildHarnessScenario.CleanupAsync(connection.Client, file, table, timeout.Token);
            return;
        }
        using var scenario = new BuildHarnessScenario(connection.Client, table, manifestDirectory);
        try { await scenario.RunAsync(timeout.Token); }
        finally
        {
            var telemetry = scenario.Telemetry.ToArray();
            output.WriteLine("Operations={0}; successful observed capacity={1}; max latency ms={2:F1}; failed requests={3}",
                telemetry.Length, telemetry.Sum(x => x.Capacity), telemetry.Length == 0 ? 0 : telemetry.Max(x => x.Milliseconds),
                telemetry.Count(x => x.Operation.EndsWith("Failed", StringComparison.Ordinal)));
        }
    }
}
