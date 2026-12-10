using LolAnalyzer.Infrastructure.Builds;
using Xunit;

namespace LolAnalyzer.UnitTests;

public sealed class PostgreSqlBuildOptionsTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(100)]
    [InlineData(101)]
    [InlineData(int.MaxValue)]
    public void AcceptsUnlimitedOrPositiveDailyQuota(int limit)
    {
        new PostgreSqlBuildOptions { ConnectionString = "Host=localhost;Database=synthetic_test", DailyNewMatchLimit = limit }.Validate();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void RejectsNegativeDailyQuota(int limit)
    {
        Assert.Throws<InvalidOperationException>(() => new PostgreSqlBuildOptions
        { ConnectionString = "Host=localhost;Database=synthetic_test", DailyNewMatchLimit = limit }.Validate());
    }

    [Fact]
    public void DefaultRemainsLimitedAndOtherProtectionsRemainRequired()
    {
        Assert.Equal(100, new PostgreSqlBuildOptions().DailyNewMatchLimit);
        Assert.Throws<InvalidOperationException>(() => new PostgreSqlBuildOptions { DailyNewMatchLimit = 0 }.Validate());
        Assert.Throws<InvalidOperationException>(() => new PostgreSqlBuildOptions
        { ConnectionString = "Host=localhost", DailyNewMatchLimit = 0, RetentionDays = 31 }.Validate());
    }
}
