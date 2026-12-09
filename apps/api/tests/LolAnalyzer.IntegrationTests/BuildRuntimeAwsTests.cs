using System.Globalization;
using LolAnalyzer.Infrastructure.Builds;
using Xunit;

namespace LolAnalyzer.IntegrationTests;

public sealed class BuildRuntimeAwsTests(ITestOutputHelper output)
{
    private const string Table = BuildRuntimeOptions.DevelopmentTable;
    public static bool Enabled => Environment.GetEnvironmentVariable("BUILD_INTEL_RUNTIME_OPT_IN") == "true";

    [Fact(Skip = "Requires the separate AWS Development runtime opt-in.", SkipUnless = nameof(Enabled))]
    public async Task RuntimeExercisesOnlyItsOwnPermissionsAndDataTesterCleansSeparately()
    {
        var phase = Environment.GetEnvironmentVariable("BUILD_INTEL_RUNTIME_PHASE");
        var directory = Environment.GetEnvironmentVariable("BUILD_INTEL_RUNTIME_MANIFEST_DIRECTORY");
        var profilePath = Environment.GetEnvironmentVariable("BUILD_INTEL_RUNTIME_PROFILE_PATH");
        Validate(Environment.GetEnvironmentVariable, phase, directory);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(20));
        // The operator precreates this file for both host and container identities.
        // It also prevents cleanup while the probe is still writing or querying.
        using var gate = File.Open(Path.Combine(directory!, ".lock"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        var manifests = Directory.GetFiles(directory!, "build-harness-*.json");

        if (phase == "cleanup")
        {
            var manifest = Assert.Single(manifests);
            using var tester = await HarnessConnection.CreateAwsAsync(HarnessConnection.Profile,
                Environment.GetEnvironmentVariable("BUILD_INTEL_AWS_ROLE") ?? "", timeout.Token);
            await BuildHarnessScenario.CleanupRuntimeAsync(tester.Client, manifest, Table, timeout.Token);
            Assert.False(File.Exists(manifest));
            output.WriteLine("DataTester verified key absence and GSI convergence.");
            return;
        }

        Assert.Empty(manifests);
        var options = new BuildRuntimeOptions
        {
            Mode = BuildRuntimeMode.RolesAnywhere,
            AccountId = BuildRuntimeOptions.DevelopmentAccount,
            Region = BuildRuntimeOptions.DevelopmentRegion,
            RoleName = BuildRuntimeOptions.RuntimeRole,
            ProfileName = BuildRuntimeOptions.RuntimeProfile,
            ProfilePath = profilePath
        };
        var sessions = 0;
        using var runtime = BuildRuntimeClient.Create(options, Table, development: false, observeSession: observation =>
        {
            if (observation.ExpiresAt is not { } expiration ||
                expiration <= observation.VerifiedAt.UtcDateTime ||
                expiration > observation.VerifiedAt.UtcDateTime.AddMinutes(15))
                throw new InvalidOperationException("Runtime session expiration is outside the authorized window.");
            var ordinal = Interlocked.Increment(ref sessions);
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"STS verified session #{ordinal} at {observation.VerifiedAt:O}, expiry {expiration:O}"));
        });
        using var scenario = new BuildHarnessScenario(runtime, Table, directory!) { WriteInterval = TimeSpan.FromMilliseconds(125) };
        try
        {
            await scenario.RunRuntimeAsync(() => Volatile.Read(ref sessions) >= 2,
                $"arn:aws:dynamodb:{BuildRuntimeOptions.DevelopmentRegion}:{BuildRuntimeOptions.DevelopmentAccount}:table/{Table}", timeout.Token);
            Assert.True(File.Exists(scenario.ManifestPath));
        }
        finally { scenario.WriteSummary(output.WriteLine); }
    }

    internal static void Validate(Func<string, string?> env, string? phase, string? directory)
    {
        HarnessConnection.RejectCi(env);
        if (env("BUILD_INTEL_RUNTIME_OPT_IN") != "true" ||
            env("BUILD_INTEL_RUNTIME_ACCOUNT") != BuildRuntimeOptions.DevelopmentAccount ||
            env("BUILD_INTEL_RUNTIME_REGION") != BuildRuntimeOptions.DevelopmentRegion ||
            env("BUILD_INTEL_RUNTIME_TABLE") != Table ||
            phase is not ("runtime" or "cleanup") ||
            string.IsNullOrWhiteSpace(directory) || !Path.IsPathFullyQualified(directory))
            throw new InvalidOperationException("Explicit runtime Development configuration is required.");

        var dataTesterOptIn = env("BUILD_INTEL_AWS_OPT_IN") == "true";
        if ((phase == "cleanup" && (!dataTesterOptIn || env("BUILD_INTEL_AWS_PROFILE") != HarnessConnection.Profile)) ||
            (phase == "runtime" && (dataTesterOptIn || env("BUILD_INTEL_RUNTIME_PROFILE_PATH") != "/run/build-intel/aws-config")))
            throw new InvalidOperationException("Runtime writes and DataTester cleanup require separate invocations.");
    }
}

public sealed class BuildRuntimeAwsGuardTests
{
    [Fact]
    public void RuntimeAndCleanupAreSeparatelyAuthorizedBeforeAnyNetworkCall()
    {
        var environment = new Dictionary<string, string>
        {
            ["BUILD_INTEL_RUNTIME_OPT_IN"] = "true",
            ["BUILD_INTEL_RUNTIME_ACCOUNT"] = BuildRuntimeOptions.DevelopmentAccount,
            ["BUILD_INTEL_RUNTIME_REGION"] = BuildRuntimeOptions.DevelopmentRegion,
            ["BUILD_INTEL_RUNTIME_TABLE"] = BuildRuntimeOptions.DevelopmentTable,
            ["BUILD_INTEL_RUNTIME_PROFILE_PATH"] = "/run/build-intel/aws-config"
        };
        string? Env(string key) => environment.GetValueOrDefault(key);
        BuildRuntimeAwsTests.Validate(Env, "runtime", "/manifest");
        Assert.Throws<InvalidOperationException>(() => BuildRuntimeAwsTests.Validate(Env, "cleanup", "/manifest"));
        environment["BUILD_INTEL_AWS_OPT_IN"] = "true";
        environment["BUILD_INTEL_AWS_PROFILE"] = HarnessConnection.Profile;
        BuildRuntimeAwsTests.Validate(Env, "cleanup", "/manifest");
        Assert.Throws<InvalidOperationException>(() => BuildRuntimeAwsTests.Validate(Env, "runtime", "/manifest"));
        environment["CI"] = "true";
        Assert.Throws<InvalidOperationException>(() => BuildRuntimeAwsTests.Validate(Env, "cleanup", "/manifest"));
    }
}
