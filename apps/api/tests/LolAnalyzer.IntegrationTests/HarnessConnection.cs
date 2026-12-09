using System.Net;
using System.Text.RegularExpressions;
using Amazon;
using Amazon.DynamoDBv2;
using Amazon.Runtime;
using Amazon.Runtime.CredentialManagement;
using Amazon.SecurityToken;
using Amazon.SecurityToken.Model;

namespace LolAnalyzer.IntegrationTests;

/// <summary>Explicit, fail-closed test connection. Creating an AWS connection calls STS.</summary>
public sealed class HarnessConnection : IDisposable
{
    public const string AccountId = "549509005555";
    public const string Region = "us-east-1";
    public const string SsoRole = "ImprovedTrain-DataTester";
    public const string Profile = "improved-train-data-tester";
    private HarnessConnection(AmazonDynamoDBClient client) => Client = client;
    public AmazonDynamoDBClient Client { get; }

    public static HarnessConnection CreateLocal(string endpoint)
    {
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttp || !IPAddress.TryParse(uri.Host, out var address)
            || !IPAddress.IsLoopback(address) || uri.UserInfo.Length != 0 || uri.AbsolutePath != "/"
            || uri.Query.Length != 0 || uri.Fragment.Length != 0 || uri.Port <= 0)
            throw new InvalidOperationException("Local endpoint must be an HTTP loopback IP and port.");
        return new HarnessConnection(new AmazonDynamoDBClient(new BasicAWSCredentials("local", "local"),
            new AmazonDynamoDBConfig
            {
                ServiceURL = uri.AbsoluteUri,
                AuthenticationRegion = Region,
                EndpointDiscoveryEnabled = false,
                Timeout = TimeSpan.FromSeconds(15),
                MaxErrorRetry = 2
            }));
    }

    /// <param name="profile">Dedicated named SSO profile; default and environment fallback are forbidden.</param>
    /// <param name="expectedRoleName">Exact AWSReservedSSO assumed-role name, including its suffix.</param>
    public static async Task<HarnessConnection> CreateAwsAsync(string profile, string expectedRoleName, CancellationToken cancellationToken = default)
    {
        GuardAws(profile, expectedRoleName, Environment.GetEnvironmentVariable);
        var chain = new CredentialProfileStoreChain();
        if (!chain.TryGetProfile(profile, out var selected)
            || selected.Options.SsoAccountId != AccountId || selected.Options.SsoRoleName != SsoRole
            || !string.IsNullOrEmpty(selected.Options.AccessKey) || !string.IsNullOrEmpty(selected.Options.SecretKey)
            || !string.IsNullOrEmpty(selected.Options.CredentialProcess) || !string.IsNullOrEmpty(selected.Options.CredentialSource)
            || !string.IsNullOrEmpty(selected.Options.SourceProfile) || !string.IsNullOrEmpty(selected.Options.RoleArn)
            || !string.IsNullOrEmpty(selected.Options.WebIdentityTokenFile)
            || !chain.TryGetAWSCredentials(profile, out var credentials))
            throw new InvalidOperationException("The dedicated SSO profile is missing or does not match the permitted account and role.");

        using var sts = new AmazonSecurityTokenServiceClient(credentials, new AmazonSecurityTokenServiceConfig
        {
            RegionEndpoint = RegionEndpoint.USEast1,
            IgnoreConfiguredEndpointUrls = true,
            Timeout = TimeSpan.FromSeconds(15),
            MaxErrorRetry = 2
        });
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(15));
        var identity = await sts.GetCallerIdentityAsync(new GetCallerIdentityRequest(), deadline.Token);
        ValidateIdentity(identity.Account, identity.Arn, expectedRoleName);
        return new HarnessConnection(new AmazonDynamoDBClient(credentials, new AmazonDynamoDBConfig
        {
            RegionEndpoint = RegionEndpoint.USEast1,
            IgnoreConfiguredEndpointUrls = true,
            EndpointDiscoveryEnabled = false,
            Timeout = TimeSpan.FromSeconds(15),
            MaxErrorRetry = 0
        }));
    }

    internal static void GuardAws(string profile, string roleName, Func<string, string?> environment)
    {
        RejectCi(environment);
        if (environment("BUILD_INTEL_AWS_OPT_IN") != "true")
            throw new InvalidOperationException("AWS harness requires BUILD_INTEL_AWS_OPT_IN=true.");
        if (!string.Equals(profile, Profile, StringComparison.Ordinal))
            throw new InvalidOperationException("An explicit dedicated profile is required.");
        if (string.IsNullOrWhiteSpace(roleName) || !Regex.IsMatch(roleName, "^AWSReservedSSO_ImprovedTrain-DataTester_[0-9a-fA-F]+$", RegexOptions.CultureInvariant))
            throw new InvalidOperationException("The exact dedicated SSO role name is required.");
    }

    internal static void RejectCi(Func<string, string?> environment)
    {
        foreach (var variable in new[] { "CI", "GITHUB_ACTIONS", "GITLAB_CI", "TF_BUILD", "JENKINS_URL", "BUILDKITE", "CIRCLECI", "CODEBUILD_BUILD_ID" })
            if (!string.IsNullOrEmpty(environment(variable)))
                throw new InvalidOperationException("AWS harness is forbidden in CI.");
    }

    internal static void ValidateIdentity(string? account, string? arn, string expectedRoleName)
    {
        var prefix = $"arn:aws:sts::{AccountId}:assumed-role/{expectedRoleName}/";
        if (account != AccountId || arn is null || !arn.StartsWith(prefix, StringComparison.Ordinal)
            || arn.Length == prefix.Length || arn[prefix.Length..].Contains('/'))
            throw new InvalidOperationException("STS identity does not match the permitted account and exact role.");
    }

    public void Dispose() => Client.Dispose();
}
