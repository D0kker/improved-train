using System.Net;
using System.Net.Http.Json;
using LolAnalyzer.Application.Champions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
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
    [InlineData("sortBy=unknown")]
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
        var result = await client.GetFromJsonAsync<TierListReport>("/api/v1/champions/tier-list?role=mid&patch=16.24&queueId=420&region=LA1&minimumGames=1", TestContext.Current.CancellationToken);
        Assert.NotNull(result); Assert.Equal("MIDDLE", result.Context.Role); Assert.Equal(1, result.Summary.DistinctMatches);
        Assert.Single(result.Champions); Assert.Equal(50, result.Champions[0].WinRate);
        var json = await client.GetStringAsync("/api/v1/champions/tier-list?role=MIDDLE&patch=16.24&queueId=420&region=la1&includeZeroWins=true", TestContext.Current.CancellationToken);
        Assert.DoesNotContain("puuid", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("gameName", json, StringComparison.OrdinalIgnoreCase);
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
            return Task.FromResult(new TierListData(mode == "empty" ? [] : [new(1, "Annie", query.Role, 2, 1), new(2, "Olaf", query.Role, 1, 0)], 1, query.Patch, query.QueueId, query.Region, [], [], []));
        }
    }
}
