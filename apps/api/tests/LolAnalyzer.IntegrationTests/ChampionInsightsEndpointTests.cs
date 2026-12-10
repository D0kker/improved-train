using System.Net;
using System.Net.Http.Json;
using LolAnalyzer.Application.Champions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LolAnalyzer.IntegrationTests;

public sealed class ChampionInsightsEndpointTests
{
    [Theory]
    [InlineData("1/insights")]
    [InlineData("0/insights?role=TOP")]
    [InlineData("100000/insights?role=TOP")]
    [InlineData("1/insights?role=ALL")]
    [InlineData("1/insights?role=bad")]
    [InlineData("1/insights?role=TOP&role=MID")]
    [InlineData("1/insights?role=TOP&queueId=-1")]
    [InlineData("1/insights?role=TOP&patch=bad")]
    [InlineData("1/insights?role=TOP&region=bad!")]
    [InlineData("1/insights?role=TOP&minimumGames=30")]
    public async Task InvalidContextIsRejected(string path)
    {
        await using var factory = new Factory();
        Assert.Equal(HttpStatusCode.BadRequest, (await factory.CreateClient().GetAsync("/api/v1/champions/" + path, TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(0, factory.Source.Reads);
    }
    [Theory]
    [InlineData("TOP")]
    [InlineData("JUNGLE")]
    [InlineData("MIDDLE")]
    [InlineData("BOTTOM")]
    [InlineData("UTILITY")]
    [InlineData("UNKNOWN")]
    public async Task ContextCachePrivacyAndSharedSummary(string role)
    {
        await using var factory = new Factory(); var client = factory.CreateClient();
        var path = $"/api/v1/champions/1/insights?role={role}&patch=16.24&queueId=400&region=la1";
        var result = await client.GetFromJsonAsync<ChampionInsightsReport>(path, TestContext.Current.CancellationToken);
        Assert.Equal(role, result!.Context.Role); Assert.Equal("16.24", result.Context.Patch); Assert.Equal(400, result.Context.QueueId); Assert.Equal("la1", result.Context.Region);
        Assert.Equal(TierListStatistics.CalculateChampion(new(1, "Annie", role, 1, 1)), result.Summary); Assert.Equal("D", result.Summary.Tier);
        var json = await client.GetStringAsync(path, TestContext.Current.CancellationToken);
        foreach (var forbidden in new[] { "puuid", "participantId", "match_id", "gameName", "sampleStatus", "minimumGames" }) Assert.DoesNotContain(forbidden, json, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, factory.Source.Reads);
        await client.GetStringAsync(path.Replace("champions/1/", "champions/2/", StringComparison.Ordinal), TestContext.Current.CancellationToken); Assert.Equal(2, factory.Source.Reads);
    }
    [Theory]
    [InlineData("connection", 503)]
    [InlineData("timeout", 504)]
    [InlineData("cancel", 504)]
    [InlineData("empty", 200)]
    public async Task HandlesFailureAndEmptySections(string mode, int status)
    {
        await using var factory = new Factory(mode);
        var response = await factory.CreateClient().GetAsync("/api/v1/champions/1/insights?role=JUNGLE", TestContext.Current.CancellationToken);
        Assert.Equal(status, (int)response.StatusCode);
        if (mode == "empty")
        { var result = await response.Content.ReadFromJsonAsync<ChampionInsightsReport>(TestContext.Current.CancellationToken); Assert.Empty(result!.Items.Entries); Assert.Equal(0, result.Summary.Games); }
    }
    private sealed class Factory(string mode = "ok") : WebApplicationFactory<Program>
    {
        public Source Source { get; } = new(mode);
        protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.ConfigureTestServices(services => services.AddSingleton<IChampionInsightsDataSource>(Source));
    }
    public sealed class Source(string mode) : IChampionInsightsDataSource
    {
        public int Reads { get; private set; }
        public Task<ChampionInsightsData> ReadAsync(ChampionInsightsQuery query, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested(); Reads++;
            if (mode == "connection") throw new Npgsql.NpgsqlException("controlled unavailable");
            if (mode == "timeout") throw new TimeoutException(); if (mode == "cancel") throw new OperationCanceledException();
            return Task.FromResult(new ChampionInsightsData(query.ChampionId, "Annie", query.Role, mode == "empty" ? 0 : 1, mode == "empty" ? 0 : 1, mode == "empty" ? 0 : 1, query.Patch, query.QueueId, query.Region, 0, 0, 0, [], [], []));
        }
    }
}
