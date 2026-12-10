using Amazon.Runtime;
using System.Text.Json;
using LolAnalyzer.Infrastructure.Builds;
using Xunit;

namespace LolAnalyzer.UnitTests;

public sealed class BuildRuntimeIdentityTests
{
    private const string Account = BuildRuntimeOptions.DevelopmentAccount;
    private const string Table = BuildRuntimeOptions.DevelopmentTable;
    private const string Role = BuildRuntimeOptions.RuntimeRole;
    private const string Arn = $"arn:aws:sts::{Account}:assumed-role/{Role}/synthetic";

    private static BuildRuntimeOptions Valid() => new()
    {
        Mode = BuildRuntimeMode.RolesAnywhere,
        AccountId = Account,
        Region = BuildRuntimeOptions.DevelopmentRegion,
        RoleName = Role,
        ProfileName = BuildRuntimeOptions.RuntimeProfile,
        ProfilePath = "/run/build-intel/aws-config"
    };

    [Fact]
    public void ValidRolesAnywhereOptionsAndWrongTargets()
    {
        Valid().Validate(Table, false);
        var wrong = Valid();
        wrong.Region = "us-east-2";
        Assert.Throws<InvalidOperationException>(() => wrong.Validate(Table, false));
        wrong = Valid();
        wrong.AccountId = "000000000000";
        Assert.Throws<InvalidOperationException>(() => wrong.Validate(Table, false));
        wrong = Valid();
        wrong.RoleName = "administrator";
        Assert.Throws<InvalidOperationException>(() => wrong.Validate(Table, false));
        Assert.Throws<InvalidOperationException>(() => Valid().Validate("other-table", false));
        wrong = Valid();
        wrong.ProfilePath = null;
        Assert.Throws<InvalidOperationException>(() => wrong.Validate(Table, false));
    }

    [Fact]
    public void DefaultsDisableRuntimeAndProbe()
    {
        var options = new BuildRuntimeOptions();
        Assert.Equal(BuildRuntimeMode.Disabled, options.Mode);
        Assert.False(options.ProbeEnabled);
        Assert.Throws<InvalidOperationException>(() => options.Validate(Table, false));
        Assert.False(new DynamoDbBuildRepositoryOptions().Enabled);
    }

    [Fact]
    public void LocalClientRequiresDevelopmentAndLoopback()
    {
        var options = new BuildRuntimeOptions { Mode = BuildRuntimeMode.Local, LocalEndpoint = "http://127.0.0.1:18000" };
        using var local = BuildRuntimeClient.Create(options, "build-intel-test-runtime", true);
        Assert.Throws<InvalidOperationException>(() => options.Validate("build-intel-test-runtime", false));
        options.LocalEndpoint = "https://dynamodb.us-east-1.amazonaws.com";
        Assert.Throws<InvalidOperationException>(() => options.Validate("build-intel-test-runtime", true));
    }

    [Fact]
    public async Task TemporaryDataTesterAcceptsOnlyExplicitSessionAndExactIdentity()
    {
        const string dataTester = "AWSReservedSSO_ImprovedTrain-DataTester_ad0ac0c968aee73d";
        var options = new BuildRuntimeOptions
        {
            Mode = BuildRuntimeMode.DataTesterTemporary,
            AccountId = Account,
            Region = BuildRuntimeOptions.DevelopmentRegion,
            RoleName = dataTester
        };
        options.Validate(Table, true);
        Assert.Throws<InvalidOperationException>(() => options.Validate(Table, false));
        Assert.Throws<InvalidOperationException>(() => options.Validate("other-table", true));
        options.ProfilePath = "/home/dokker/.aws/config";
        Assert.Throws<InvalidOperationException>(() => options.Validate(Table, true));
        options.ProfilePath = null;
        Assert.Throws<InvalidOperationException>(() => BuildRuntimeClient.CreateSource(options, name =>
            name is "AWS_ACCESS_KEY_ID" or "AWS_SECRET_ACCESS_KEY" ? "synthetic" : null));
        var session = BuildRuntimeClient.CreateSource(options, name => name switch
        {
            "AWS_ACCESS_KEY_ID" => "key",
            "AWS_SECRET_ACCESS_KEY" => "secret",
            "AWS_SESSION_TOKEN" => "token",
            _ => null
        });
        Assert.IsType<SessionAWSCredentials>(session);
        var checkedSession = new VerifiedBuildCredentials(session,
            _ => Task.FromResult<(string?, string?)>((Account, $"arn:aws:sts::{Account}:assumed-role/{dataTester}/fixture")),
            expectedRole: dataTester);
        Assert.Equal("token", (await checkedSession.GetCredentialsAsync()).Token);
        var wrongRole = new VerifiedBuildCredentials(session,
            _ => Task.FromResult<(string?, string?)>((Account, Arn)), expectedRole: dataTester);
        await Assert.ThrowsAsync<BuildRuntimeUnavailableException>(wrongRole.GetCredentialsAsync);
    }

    [Fact]
    public async Task MountedTemporaryCredentialsAreValidatedAndReloadedAtomically()
    {
        const string role = "AWSReservedSSO_ImprovedTrain-DataTester_ad0ac0c968aee73d";
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var options = new BuildRuntimeOptions
        {
            Mode = BuildRuntimeMode.DataTesterTemporary,
            AccountId = Account,
            Region = BuildRuntimeOptions.DevelopmentRegion,
            RoleName = role,
            CredentialsFilePath = path
        };
        try
        {
            Write("first");
            options.Validate(Table, true);
            var source = BuildRuntimeClient.CreateSource(options, _ => throw new InvalidOperationException());
            var verified = new VerifiedBuildCredentials(source,
                _ => Task.FromResult<(string?, string?)>((Account, $"arn:aws:sts::{Account}:assumed-role/{role}/fixture")), expectedRole: role);
            Assert.Equal("first", (await verified.GetCredentialsAsync()).Token);
            Write("second");
            Assert.Equal("second", (await verified.GetCredentialsAsync()).Token);
            File.WriteAllText(path, "{}");
            await Assert.ThrowsAsync<BuildRuntimeUnavailableException>(verified.GetCredentialsAsync);
        }
        finally { if (File.Exists(path)) File.Delete(path); }

        void Write(string token)
        {
            var temp = path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(new
            {
                AccessKeyId = "synthetic-access",
                SecretAccessKey = "synthetic-secret",
                SessionToken = token,
                Expiration = DateTimeOffset.UtcNow.AddHours(1)
            }));
            File.Move(temp, path, true);
        }
    }

    [Fact]
    public void SelectedProviderNeverFallsBackToAmbientCredentials()
    {
        var options = Valid();
        options.ProfilePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        static string? Ambient(string name) => name is "AWS_ACCESS_KEY_ID" or "AWS_SECRET_ACCESS_KEY" ? "synthetic" : null;
        Assert.Throws<BuildRuntimeUnavailableException>(() => BuildRuntimeClient.CreateSource(options, Ambient));
        options.Mode = BuildRuntimeMode.NativeLambda;
        Assert.Throws<InvalidOperationException>(() => BuildRuntimeClient.CreateSource(options, Ambient));
        options.Mode = BuildRuntimeMode.NativeEcs;
        Assert.Throws<InvalidOperationException>(() => BuildRuntimeClient.CreateSource(options, Ambient));
    }

    [Fact]
    public void OnlyLoadsTheDedicatedCredentialProcessProfile()
    {
        var options = Valid();
        var path = Path.GetTempFileName();
        options.ProfilePath = path;
        try
        {
            File.WriteAllText(path, "[default]\nregion=us-east-1\ncredential_process=/bin/true\n");
            Assert.Throws<InvalidOperationException>(() => BuildRuntimeClient.CreateSource(options, _ => null));
            File.AppendAllText(path, "[profile improved-train-runtime]\nregion=us-east-1\n" +
                "credential_process=/usr/local/bin/aws_signing_helper credential-process --certificate /run/build-intel/client.crt\n");
            Assert.IsType<ProcessAWSCredentials>(BuildRuntimeClient.CreateSource(options, _ => null));
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData("000000000000", Arn)]
    [InlineData(Account, "arn:aws:sts::549509005555:assumed-role/AWSReservedSSO_ImprovedTrain-DataTester/synthetic")]
    [InlineData(Account, "arn:aws:iam::549509005555:role/improved-train-builds-runtime-dev")]
    public async Task RejectsWrongAccountOrIdentity(string account, string arn)
    {
        var provider = new VerifiedBuildCredentials(new SessionAWSCredentials("key", "secret", "token"),
            _ => Task.FromResult<(string?, string?)>((account, arn)));
        await Assert.ThrowsAsync<BuildRuntimeUnavailableException>(provider.GetCredentialsAsync);
    }

    [Fact]
    public async Task RejectsCredentialsWithoutSessionToken()
    {
        var provider = new VerifiedBuildCredentials(new BasicAWSCredentials("key", "secret"),
            _ => throw new InvalidOperationException("Permanent credentials must not reach STS."));
        await Assert.ThrowsAsync<BuildRuntimeUnavailableException>(provider.GetCredentialsAsync);
    }

    [Fact]
    public async Task FailedCredentialProcessIsSanitized()
    {
        if (!OperatingSystem.IsLinux()) return;
        var provider = new VerifiedBuildCredentials(new ProcessAWSCredentials("/bin/false"),
            _ => throw new InvalidOperationException("Failed process must not reach STS."));
        var error = await Assert.ThrowsAsync<BuildRuntimeUnavailableException>(provider.GetCredentialsAsync);
        Assert.Null(error.InnerException);
    }

    [Fact]
    public async Task ExpiryAndRecoveryRequireANewIdentityCheck()
    {
        var source = new SimulatedSdkProvider();
        var checks = 0;
        var observations = new List<BuildRuntimeSessionObservation>();
        var provider = new VerifiedBuildCredentials(source, _ =>
        {
            checks++;
            return Task.FromResult<(string?, string?)>((Account, Arn));
        }, observations.Add);
        Assert.Equal("first", (await provider.GetCredentialsAsync()).Token);
        Assert.Equal("first", (await provider.GetCredentialsAsync()).Token);
        Assert.Equal(1, checks);
        source.Token = null;
        await Assert.ThrowsAsync<BuildRuntimeUnavailableException>(provider.GetCredentialsAsync);
        source.Token = "replacement";
        Assert.Equal("replacement", (await provider.GetCredentialsAsync()).Token);
        Assert.Equal(2, checks);
        Assert.Equal(2, observations.Count);
    }

    private sealed class SimulatedSdkProvider : AWSCredentials
    {
        public string? Token { get; set; } = "first";
        public override ImmutableCredentials GetCredentials() => Token is { } token
            ? new ImmutableCredentials("key", "secret", token)
            : throw new AmazonClientException("Expired credentials and refresh failed.");
        public override Task<ImmutableCredentials> GetCredentialsAsync() => Task.FromResult(GetCredentials());
    }
}
