using System.Net;
using System.Text.Json;
using Amazon;
using Amazon.DynamoDBv2;
using Amazon.Runtime;
using Amazon.Runtime.CredentialManagement;
using Amazon.SecurityToken;
using Amazon.SecurityToken.Model;

namespace LolAnalyzer.Infrastructure.Builds;

public enum BuildRuntimeMode { Disabled, Local, RolesAnywhere, NativeEcs, NativeLambda, DataTesterTemporary }

public sealed class BuildRuntimeOptions
{
    public const string SectionName = "BuildIntelligence:Runtime";
    public const string DevelopmentAccount = "549509005555";
    public const string DevelopmentRegion = "us-east-1";
    public const string DevelopmentTable = "improved-train-builds-dev";
    public const string RuntimeRole = "improved-train-builds-runtime-dev";
    public const string RuntimeProfile = "improved-train-runtime";
    public const string DataTesterRolePrefix = "AWSReservedSSO_ImprovedTrain-DataTester_";
    public BuildRuntimeMode Mode { get; set; }
    public bool ProbeEnabled { get; set; }
    public string? AccountId { get; set; }
    public string? Region { get; set; }
    public string? RoleName { get; set; }
    public string? ProfileName { get; set; }
    public string? ProfilePath { get; set; }
    public string? CredentialsFilePath { get; set; }
    public string? LocalEndpoint { get; set; }

    public void Validate(string table, bool development)
    {
        if (Mode == BuildRuntimeMode.Local && development &&
            Uri.TryCreate(LocalEndpoint, UriKind.Absolute, out var endpoint) && endpoint.Scheme == Uri.UriSchemeHttp &&
            IPAddress.TryParse(endpoint.Host.Trim('[', ']'), out var address) && IPAddress.IsLoopback(address) &&
            endpoint is { AbsolutePath: "/", UserInfo.Length: 0, Query.Length: 0, Fragment.Length: 0 } &&
            table.StartsWith("build-intel-test-", StringComparison.Ordinal))
            return;

        if (Mode == BuildRuntimeMode.DataTesterTemporary && development &&
            AccountId == DevelopmentAccount && Region == DevelopmentRegion && table == DevelopmentTable &&
            RoleName is { } role && role.StartsWith(DataTesterRolePrefix, StringComparison.Ordinal) &&
            role.Length > DataTesterRolePrefix.Length && role[DataTesterRolePrefix.Length..].All(Uri.IsHexDigit) &&
            string.IsNullOrEmpty(LocalEndpoint) && string.IsNullOrEmpty(ProfileName) && string.IsNullOrEmpty(ProfilePath) &&
            (string.IsNullOrEmpty(CredentialsFilePath) || Path.IsPathFullyQualified(CredentialsFilePath)))
            return;

        if (Mode is not (BuildRuntimeMode.RolesAnywhere or BuildRuntimeMode.NativeEcs or BuildRuntimeMode.NativeLambda) ||
            AccountId != DevelopmentAccount || Region != DevelopmentRegion || RoleName != RuntimeRole ||
            table != DevelopmentTable || !string.IsNullOrEmpty(LocalEndpoint))
            throw new InvalidOperationException("Build runtime identity is not configured for an authorized target.");

        if (Mode == BuildRuntimeMode.RolesAnywhere &&
            (ProfileName != RuntimeProfile || string.IsNullOrEmpty(ProfilePath) || !Path.IsPathFullyQualified(ProfilePath)))
            throw new InvalidOperationException("A dedicated Roles Anywhere credential process profile is required.");
        if (Mode != BuildRuntimeMode.RolesAnywhere && (!string.IsNullOrEmpty(ProfileName) || !string.IsNullOrEmpty(ProfilePath)) ||
            Mode != BuildRuntimeMode.DataTesterTemporary && !string.IsNullOrEmpty(CredentialsFilePath))
            throw new InvalidOperationException("Native runtime identity does not accept shared profiles.");
    }
}

public sealed record BuildRuntimeSessionObservation(DateTimeOffset VerifiedAt, DateTime? ExpiresAt);

public static class BuildRuntimeClient
{
    private const string Helper = "/usr/local/bin/aws_signing_helper credential-process ";

    public static AmazonDynamoDBClient Create(BuildRuntimeOptions options, string table, bool development,
        Action<BuildRuntimeSessionObservation>? observeSession = null)
    {
        options.Validate(table, development);
        if (options.Mode == BuildRuntimeMode.Local)
            return new AmazonDynamoDBClient(new BasicAWSCredentials("local", "local"), new AmazonDynamoDBConfig
            {
                ServiceURL = options.LocalEndpoint,
                AuthenticationRegion = BuildRuntimeOptions.DevelopmentRegion,
                IgnoreConfiguredEndpointUrls = true,
                MaxErrorRetry = 0
            });

        return new AmazonDynamoDBClient(new VerifiedBuildCredentials(CreateSource(options, Environment.GetEnvironmentVariable), VerifyWithStsAsync, observeSession,
            options.Mode == BuildRuntimeMode.DataTesterTemporary ? options.RoleName! : BuildRuntimeOptions.RuntimeRole),
            new AmazonDynamoDBConfig
            {
                RegionEndpoint = RegionEndpoint.USEast1,
                IgnoreConfiguredEndpointUrls = true,
                EndpointDiscoveryEnabled = false,
                MaxErrorRetry = 0,
                Timeout = TimeSpan.FromSeconds(10)
            });
    }

    internal static AWSCredentials CreateSource(BuildRuntimeOptions options, Func<string, string?> environment)
    {
        if (options.Mode == BuildRuntimeMode.DataTesterTemporary)
        {
            if (options.CredentialsFilePath is { } path) return new MountedSessionCredentials(path);
            if (environment("AWS_ACCESS_KEY_ID") is { Length: > 0 } temporaryKey &&
                environment("AWS_SECRET_ACCESS_KEY") is { Length: > 0 } temporarySecret &&
                environment("AWS_SESSION_TOKEN") is { Length: > 0 } temporaryToken)
                return new SessionAWSCredentials(temporaryKey, temporarySecret, temporaryToken);
        }

        if (options.Mode == BuildRuntimeMode.RolesAnywhere)
        {
            if (!File.Exists(options.ProfilePath))
                throw new BuildRuntimeUnavailableException();
            var file = new SharedCredentialsFile(options.ProfilePath!);
            if (!file.TryGetProfile(BuildRuntimeOptions.RuntimeProfile, out var profile) ||
                profile.Region?.SystemName != BuildRuntimeOptions.DevelopmentRegion ||
                profile.Options.CredentialProcess is not { } command || !command.StartsWith(Helper, StringComparison.Ordinal))
                throw new InvalidOperationException("The dedicated runtime credential process is missing or invalid.");

            // Direct construction selects only credential_process, regardless of other profiles or SDK providers.
            return new ProcessAWSCredentials(command) { PreemptExpiryTime = TimeSpan.FromMinutes(2) };
        }

        if (options.Mode == BuildRuntimeMode.NativeEcs &&
            environment("AWS_CONTAINER_CREDENTIALS_RELATIVE_URI") is { } relative &&
            relative.StartsWith("/v2/credentials/", StringComparison.Ordinal) &&
            Guid.TryParseExact(relative["/v2/credentials/".Length..], "D", out _) &&
            string.IsNullOrEmpty(environment("AWS_CONTAINER_CREDENTIALS_FULL_URI")))
            return new GenericContainerCredentials();

        if (options.Mode == BuildRuntimeMode.NativeLambda &&
            !string.IsNullOrWhiteSpace(environment("AWS_LAMBDA_FUNCTION_NAME")) &&
            environment("AWS_ACCESS_KEY_ID") is { Length: > 0 } key &&
            environment("AWS_SECRET_ACCESS_KEY") is { Length: > 0 } secret &&
            environment("AWS_SESSION_TOKEN") is { Length: > 0 } token)
            return new SessionAWSCredentials(key, secret, token);

        throw new InvalidOperationException("The selected native runtime credential source is unavailable.");
    }

    private static async Task<(string? Account, string? Arn)> VerifyWithStsAsync(ImmutableCredentials credentials)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var sts = new AmazonSecurityTokenServiceClient(
            new SessionAWSCredentials(credentials.AccessKey, credentials.SecretKey, credentials.Token),
            new AmazonSecurityTokenServiceConfig { RegionEndpoint = RegionEndpoint.USEast1, IgnoreConfiguredEndpointUrls = true, MaxErrorRetry = 0 });
        var identity = await sts.GetCallerIdentityAsync(new GetCallerIdentityRequest(), timeout.Token).ConfigureAwait(false);
        return (identity.Account, identity.Arn);
    }
}

// The SDK owns expiration and refresh. Validate the exact resulting session before
// handing it to the signer, including each replacement issued after a refresh.
internal sealed class VerifiedBuildCredentials(AWSCredentials source,
    Func<ImmutableCredentials, Task<(string? Account, string? Arn)>> verify,
    Action<BuildRuntimeSessionObservation>? observeSession = null, string expectedRole = BuildRuntimeOptions.RuntimeRole) : AWSCredentials
{
    private ImmutableCredentials? verified;
    private readonly object sync = new();
    private Task? verification;

    public override ImmutableCredentials GetCredentials() => GetCredentialsAsync().GetAwaiter().GetResult();

    public override async Task<ImmutableCredentials> GetCredentialsAsync()
    {
        try
        {
            var current = await source.GetCredentialsAsync().ConfigureAwait(false);
            if (!current.UseToken || string.IsNullOrWhiteSpace(current.Token) ||
                (source is RefreshingAWSCredentials refreshing && refreshing.Expiration is { } expiration && expiration.ToUniversalTime() <= DateTime.UtcNow))
                throw new InvalidOperationException("Temporary AWS credentials are required.");
            while (true)
            {
                Task pending;
                lock (sync)
                {
                    if (SameSession(current, verified)) return current;
                    if (verification is null || verification.IsCompleted) verification = VerifyAsync(current);
                    pending = verification;
                }
                await pending.ConfigureAwait(false);
            }
        }
        catch (Exception)
        {
            // Helper output and SDK exceptions may contain sensitive process details.
            throw new BuildRuntimeUnavailableException();
        }
    }

    private async Task VerifyAsync(ImmutableCredentials current)
    {
        var (account, arn) = await verify(current).ConfigureAwait(false);
        var prefix = $"arn:aws:sts::{BuildRuntimeOptions.DevelopmentAccount}:assumed-role/{expectedRole}/";
        if (account != BuildRuntimeOptions.DevelopmentAccount || arn is null ||
            !arn.StartsWith(prefix, StringComparison.Ordinal) || arn.Length == prefix.Length || arn[prefix.Length..].Contains('/'))
            throw new InvalidOperationException("Unexpected build runtime session.");
        observeSession?.Invoke(new BuildRuntimeSessionObservation(
            DateTimeOffset.UtcNow, (source as RefreshingAWSCredentials)?.Expiration?.ToUniversalTime()));
        lock (sync) verified = current.Copy();
    }

    private static bool SameSession(ImmutableCredentials current, ImmutableCredentials? previous) =>
        previous is not null && current.AccessKey == previous.AccessKey && current.SecretKey == previous.SecretKey && current.Token == previous.Token;
}

public sealed class BuildRuntimeUnavailableException() : Exception("Build runtime credentials are unavailable or were rejected.");


internal sealed class MountedSessionCredentials(string path) : AWSCredentials
{
    public override ImmutableCredentials GetCredentials() => GetCredentialsAsync().GetAwaiter().GetResult();

    public override async Task<ImmutableCredentials> GetCredentialsAsync()
    {
        try
        {
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
            using var document = await JsonDocument.ParseAsync(stream).ConfigureAwait(false);
            var root = document.RootElement;
            var key = Required(root, "AccessKeyId");
            var secret = Required(root, "SecretAccessKey");
            var token = Required(root, "SessionToken");
            var expiry = root.GetProperty("Expiration").GetDateTimeOffset();
            if (expiry <= DateTimeOffset.UtcNow.AddMinutes(1)) throw new InvalidOperationException();
            return new ImmutableCredentials(key, secret, token);
        }
        catch (Exception) { throw new BuildRuntimeUnavailableException(); }
    }

    private static string Required(JsonElement root, string property)
    {
        var value = root.GetProperty(property).GetString();
        if (string.IsNullOrWhiteSpace(value) || value.Length > 8192) throw new InvalidOperationException();
        return value;
    }
}
