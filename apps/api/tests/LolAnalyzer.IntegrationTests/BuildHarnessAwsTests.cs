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
        if (Directory.Exists(manifestDirectory) && Directory.EnumerateFiles(manifestDirectory, "build-harness-*.json").Any())
            throw new InvalidOperationException("Pending manifest. Recover it before starting new writes.");
        var selectedCase = Environment.GetEnvironmentVariable("BUILD_INTEL_AWS_CASE");
        if (selectedCase == "reference")
        {
            await BuildReferenceBenchmark.RunAsync(connection.Client, table, manifestDirectory, text => output.WriteLine(text), timeout.Token);
            return;
        }
        if (selectedCase == "aggregates")
        {
            await BuildAggregationHarness.RunAsync(connection.Client, table, manifestDirectory, timeout.Token, text => output.WriteLine(text));
            return;
        }
        if (selectedCase == "f5a")
        {
            await BuildF5aAwsScenario.RunAsync(connection.Client, table, manifestDirectory,
                text => output.WriteLine(text), timeout.Token);
            return;
        }
        if (!string.IsNullOrEmpty(selectedCase) && selectedCase != "scenario")
            throw new InvalidOperationException("Unknown synthetic scenario.");
        using var scenario = new BuildHarnessScenario(connection.Client, table, manifestDirectory) { WriteInterval = TimeSpan.FromMilliseconds(125) };
        try { await scenario.RunAsync(timeout.Token); }
        finally
        {
            scenario.WriteSummary(text => output.WriteLine(text));
        }
    }
}
