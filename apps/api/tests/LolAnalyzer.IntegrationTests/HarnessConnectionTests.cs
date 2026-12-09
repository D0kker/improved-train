using Xunit;

namespace LolAnalyzer.IntegrationTests;

public sealed class HarnessConnectionTests
{
    private const string Role = "AWSReservedSSO_ImprovedTrain-DataTester_1234abcd";
    private static string? Allowed(string name) => name == "BUILD_INTEL_AWS_OPT_IN" ? "true" : null;

    [Fact]
    public void AwsRequiresExplicitOptInAndRejectsCi()
    {
        Assert.Throws<InvalidOperationException>(() => HarnessConnection.GuardAws(HarnessConnection.Profile, Role, _ => null));
        Assert.Throws<InvalidOperationException>(() => HarnessConnection.GuardAws(HarnessConnection.Profile, Role,
            name => name == "GITHUB_ACTIONS" ? "true" : Allowed(name)));
        Assert.Throws<InvalidOperationException>(() => HarnessConnection.GuardAws("default", Role, Allowed));
        Assert.Throws<InvalidOperationException>(() => HarnessConnection.GuardAws(HarnessConnection.Profile, "ImprovedTrain-DataTester", Allowed));
        HarnessConnection.GuardAws(HarnessConnection.Profile, Role, Allowed);
    }

    [Fact]
    public void StsRequiresExactAccountAndRole()
    {
        var arn = $"arn:aws:sts::{HarnessConnection.AccountId}:assumed-role/{Role}/session";
        HarnessConnection.ValidateIdentity(HarnessConnection.AccountId, arn, Role);
        Assert.Throws<InvalidOperationException>(() => HarnessConnection.ValidateIdentity("000000000000", arn, Role));
        Assert.Throws<InvalidOperationException>(() => HarnessConnection.ValidateIdentity(HarnessConnection.AccountId, arn.Replace(Role, Role + "extra", StringComparison.Ordinal), Role));
        Assert.Throws<InvalidOperationException>(() => HarnessConnection.ValidateIdentity(HarnessConnection.AccountId, arn + "/extra", Role));
    }

    [Theory]
    [InlineData("https://127.0.0.1:8000")]
    [InlineData("http://example.com:8000")]
    [InlineData("http://127.0.0.1:8000/path")]
    [InlineData("http://127.0.0.1:8000/?x=y")]
    [InlineData("http://user@127.0.0.1:8000")]
    public void LocalRejectsUnsafeEndpoints(string endpoint) =>
        Assert.Throws<InvalidOperationException>(() => HarnessConnection.CreateLocal(endpoint));

    [Fact]
    public void LocalCreatesClientWithoutNetwork()
    {
        using var connection = HarnessConnection.CreateLocal("http://127.0.0.1:8000");
        Assert.NotNull(connection.Client);
    }
}
