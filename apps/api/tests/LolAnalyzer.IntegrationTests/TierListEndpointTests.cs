using System.Net;
using System.Net.Http.Json;
using LolAnalyzer.Application.Champions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace LolAnalyzer.IntegrationTests;

public sealed class TierListEndpointTests
{
    [Theory]
    [InlineData("role=INVALID")]
    [InlineData("minimumGames=0")]
    [InlineData("minimumGames=x")]
    [InlineData("queueId=-1")]
    [InlineData("includeZeroWins=yes")]
    [InlineData("sortBy=winRate")]
    [InlineData("sortBy=wilson")]
    [InlineData("minimumGames=30")]
    [InlineData("patch=16.24%27")]
    [InlineData("region=invalid!")]
    [InlineData("role=TOP&role=MID")]
    [InlineData("unknown=1")]
    public async Task RejectsInvalidParameters(string query)
    {
        await using var factory = new Factory();
        var response = await factory.CreateClient().GetAsync("/api/v1/champions/tier-list?" + query, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
    [Fact]
    public async Task ContractFiltersAndCacheAreReadOnlyAndPrivate()
    {
        await using var factory = new Factory(); var client = factory.CreateClient();
        var result = await client.GetFromJsonAsync<TierListReport>("/api/v1/champions/tier-list?role=mid&patch=16.24&queueId=420&region=LA1", TestContext.Current.CancellationToken);
        Assert.NotNull(result); Assert.Equal("MIDDLE", result.Context.Role); Assert.Equal(2, result.Summary.DistinctMatches);
        Assert.Single(result.Champions); Assert.Equal(50, result.Champions[0].WinRate);
        var json = await client.GetStringAsync("/api/v1/champions/tier-list?role=MIDDLE&patch=16.24&queueId=420&region=la1&includeZeroWins=true", TestContext.Current.CancellationToken);
        Assert.DoesNotContain("puuid", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("gameName", json, StringComparison.OrdinalIgnoreCase);
        foreach (var removed in new[] { "sampleStatus", "minimumGames", "eligibleEntries", "provisionalEntries", "sortBy", "PROVISIONAL", "ELIGIBLE" })
            Assert.DoesNotContain(removed, json, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, factory.Source.Reads);
    }
    [Theory]
    [InlineData("connection", 503)]
    [InlineData("timeout", 504)]
    [InlineData("cancel", 504)]
    [InlineData("empty", 200)]
    public async Task HandlesUnavailableAndEmptySources(string mode, int expected)
    {
        await using var factory = new Factory(mode);
        var response = await factory.CreateClient().GetAsync("/api/v1/champions/tier-list", TestContext.Current.CancellationToken);
        Assert.Equal(expected, (int)response.StatusCode);
        if (mode == "empty") Assert.Empty((await response.Content.ReadFromJsonAsync<TierListReport>(TestContext.Current.CancellationToken))!.Champions);
    }
    [Theory]
    [InlineData("TOP")]
    [InlineData("JUNGLE")]
    [InlineData("MIDDLE")]
    [InlineData("BOTTOM")]
    [InlineData("UTILITY")]
    public async Task RoleAndContextReachSource(string role)
    {
        await using var factory = new Factory();
        var result = await factory.CreateClient().GetFromJsonAsync<TierListReport>($"/api/v1/champions/tier-list?role={role}&patch=16.24&queueId=420&region=la1", TestContext.Current.CancellationToken);
        Assert.Equal(role, result!.Context.Role); Assert.All(result.Champions, x => Assert.Equal(role, x.Role));
        Assert.Equal("16.24", result.Context.Patch); Assert.Equal(420, result.Context.QueueId); Assert.Equal("la1", result.Context.Region);
    }
    [Fact]
    public async Task AllPreservesChampionRoleEntriesAndBackendTiers()
    {
        await using var factory = new Factory();
        var report = await factory.CreateClient().GetFromJsonAsync<TierListReport>("/api/v1/champions/tier-list?includeZeroWins=true", TestContext.Current.CancellationToken);
        var roles = report!.Champions.Where(x => x.ChampionId == 1).ToArray();
        Assert.Equal(2, roles.Length); Assert.Contains(roles, x => x.Role == "TOP" && x.Games == 1 && x.Tier == "D");
        Assert.Contains(roles, x => x.Role == "JUNGLE" && x.Games == 4 && x.Tier == "A");
        Assert.Equal(4, report.Summary.DistinctMatches);
        Assert.Equal("D", Assert.Single(report.Champions, x => x.Wins == 0).Tier);
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ExistingSchemaCanStartWithoutMigrationService(bool applyMigrations)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["BuildIntelligence:Persistence:Provider"] = "PostgreSql",
            ["BuildIntelligence:PostgreSql:ConnectionString"] = "Host=127.0.0.1;Port=1;Username=fixture;Database=fixture",
            ["BuildIntelligence:PostgreSql:ApplyMigrationsOnStartup"] = applyMigrations.ToString(),
            ["BuildIntelligence:AutoCapture:Enabled"] = "false"
        }).Build();
        var services = new ServiceCollection();
        var registration = typeof(Program).Assembly.GetType("LolAnalyzer.Api.BuildRuntimeRegistration")!;
        registration.GetMethod("AddBuildRuntime")!.Invoke(null, [services, configuration, true]);
        Assert.Equal(applyMigrations ? 1 : 0, services.Count(x => x.ImplementationType?.Name == "PostgreSqlMigrationHostedService"));
        Assert.Single(services, x => x.ImplementationType?.Name == "PostgreSqlRetentionWorker");
    }
    private sealed class Factory(string mode = "ok") : WebApplicationFactory<Program>
    {
        public Source Source { get; } = new(mode);
        protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.ConfigureTestServices(services => services.AddSingleton<ITierListDataSource>(Source));
    }
    public sealed class Source(string mode) : ITierListDataSource
    {
        public int Reads { get; private set; }
        public Task<TierListData> ReadAsync(TierListQuery query, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested(); Reads++;
            if (mode == "connection") throw new Npgsql.NpgsqlException("controlled failure");
            if (mode == "timeout") throw new TimeoutException();
            if (mode == "cancel") throw new OperationCanceledException();
            var entries = mode == "empty" ? Array.Empty<ChampionAggregate>() : new ChampionAggregate[] { new(1, "Annie", query.Role == "ALL" ? "TOP" : query.Role, query.Role == "ALL" ? 1 : 2, 1), new(2, "Olaf", query.Role == "ALL" ? "TOP" : query.Role, 1, 0) };
            if (mode != "empty" && query.Role == "ALL") entries = [.. entries, new(1, "Annie", "JUNGLE", 4, 4)];
            return Task.FromResult(new TierListData(entries, mode == "empty" ? 0 : query.Role == "ALL" ? 4 : 2, query.Patch, query.QueueId, query.Region, [], [], []));
        }
    }
}
