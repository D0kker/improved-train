using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LolAnalyzer.Application.Champions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LolAnalyzer.IntegrationTests;

public sealed class ChampionInsightsEndpointTests
{
    [Fact]
    public async Task FilterOptionsAreChampionScopedAndCached()
    {
        await using var factory = new Factory();
        var client = factory.CreateClient();
        var path = "/api/v1/champions/1/insight-filters";
        var result = await client.GetFromJsonAsync<ChampionInsightFilterOptions>(path, TestContext.Current.CancellationToken);
        Assert.Equal(1, result!.ChampionId);
        var context = Assert.Single(result.Contexts);
        Assert.Equal(420, context.QueueId);
        Assert.True(context.HasLaneRoles);
        Assert.Equal("JUNGLE", Assert.Single(context.Roles).Role);
        await client.GetAsync(path, TestContext.Current.CancellationToken);
        Assert.Equal(1, factory.FilterSource.Reads);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.GetAsync(path + "?queueId=450", TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/v1/champions/0/insight-filters", TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(1, factory.FilterSource.Reads);
    }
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
    [Fact]
    public async Task EquipmentContractIsAdditiveIndependentAndCachedPerContext()
    {
        await using var factory = new Factory("equipment");
        var client = factory.CreateClient();
        var path = "/api/v1/champions/1/insights?role=MIDDLE&patch=16.24&queueId=420&region=la1";
        var result = (await client.GetFromJsonAsync<ChampionInsightsReport>(path, TestContext.Current.CancellationToken))!;
        Assert.Equal(120, result.StartingWindowSeconds);
        Assert.Equal(1, result.StartingBuilds.Coverage.EligibleObservations);
        Assert.Equal(2, result.StartingBuilds.Entries[0].Items.Single(x => x.ItemId == 2003).Quantity);
        Assert.Equal(100, result.Boots.Entries[0].FrequencyPercent);
        Assert.Equal(3, result.Trinkets.Entries.Count);
        Assert.Equal(0, result.Trinkets.Entries.Single(x => x.ItemId == 3364).Results.Games);
        Assert.Equal(3031, Assert.Single(result.FinalItems.Entries).ItemId);
        Assert.Equal("verified_purchase", result.Boots.ObservationType);
        Assert.Equal("final_inventory", result.FinalItems.ObservationType);
        Assert.Equal(result.Summary.WilsonLower95, result.FinalItems.Entries[0].Results.WilsonLower95);
        await client.GetAsync(path, TestContext.Current.CancellationToken);
        Assert.Equal(1, factory.Source.Reads);
        await client.GetAsync(path.Replace("region=la1", "region=na1", StringComparison.Ordinal), TestContext.Current.CancellationToken);
        await client.GetAsync(path.Replace("queueId=420", "queueId=400", StringComparison.Ordinal), TestContext.Current.CancellationToken);
        Assert.Equal(3, factory.Source.Reads);
        var json = await client.GetStringAsync(path, TestContext.Current.CancellationToken);
        Assert.DoesNotContain("initialEvents", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("purchasedItemIds", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("participantId", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SkillOrderIsAdditiveCachedAndDoesNotExposeRawEventsOrIdentities()
    {
        await using var factory = new Factory("skill");
        var client = factory.CreateClient();
        const string path = "/api/v1/champions/99/insights?role=UTILITY&patch=16.24&queueId=420&region=la1";
        var result = (await client.GetFromJsonAsync<ChampionInsightsReport>(path, TestContext.Current.CancellationToken))!;
        Assert.Equal("available", result.SkillOrder.Status);
        Assert.Equal(18, result.SkillOrder.Sequence.Count);
        Assert.Equal(50, result.SkillOrder.WinRate);
        Assert.Equal(100, result.SkillOrder.PickRate);
        Assert.Equal(2, result.SkillOrder.EligibleObservations);
        Assert.Equal("learningPosition", result.SkillOrder.Axis);
        Assert.All(result.SkillOrder.Sequence, step => Assert.Null(step.ChampionLevel));
        Assert.Equal(2, result.Summary.Games);
        Assert.NotNull(result.Runes);
        Assert.NotNull(result.StartingBuilds);
        var json = await client.GetStringAsync(path, TestContext.Current.CancellationToken);
        foreach (var forbidden in new[] { "puuid", "participantId", "matchId", "match_id", "gameName", "eventId", "sourceOrder", "timestampMilliseconds", "levelUpType" })
            Assert.DoesNotContain(forbidden, json, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, factory.Source.Reads);
        await client.GetAsync(path.Replace("role=UTILITY", "role=MIDDLE", StringComparison.Ordinal), TestContext.Current.CancellationToken);
        Assert.Equal(2, factory.Source.Reads);
    }

    private sealed class Factory(string mode = "ok") : WebApplicationFactory<Program>
    {
        public Source Source { get; } = new(mode);
        public FilterOptionsSource FilterSource { get; } = new();
        protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IChampionInsightsDataSource>(Source);
            services.AddSingleton<IChampionInsightFilterOptionsDataSource>(FilterSource);
        });
    }
    public sealed class FilterOptionsSource : IChampionInsightFilterOptionsDataSource
    {
        public int Reads { get; private set; }
        public Task<ChampionInsightFilterOptions> ReadAsync(int championId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested(); Reads++;
            return Task.FromResult(new ChampionInsightFilterOptions(championId,
                [new("16.24", 420, "la1", 2, true, [new("JUNGLE", 2)])]));
        }
    }
    public sealed class Source(string mode) : IChampionInsightsDataSource
    {
        private static readonly int[] EquipmentInventory = [3031, 3031, 3006, 3340, 0, 0, 0];
        public int Reads { get; private set; }
        public Task<ChampionInsightsData> ReadAsync(ChampionInsightsQuery query, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested(); Reads++;
            if (mode == "connection") throw new Npgsql.NpgsqlException("controlled unavailable");
            if (mode == "timeout") throw new TimeoutException(); if (mode == "cancel") throw new OperationCanceledException();
            var equipment = mode == "equipment" ? new EquipmentData([
                new(1001, "Boots", "16.24.1", "component_or_upgradeable", []),
                new(3006, "Boots complete", "16.24.1", "terminal_recipe_item", [1001]),
                new(1055, "Starter", "16.24.1", "standalone", []), new(2003, "Potion", "16.24.1", "consumable", []),
                new(3031, "Complete", "16.24.1", "terminal_recipe_item", [1036]),
                new(3340, "Ward", "16.24.1", "trinket", []), new(3363, "Far", "16.24.1", "trinket", []), new(3364, "Lens", "16.24.1", "trinket", [])
            ], [new(true, true, true, true, JsonSerializer.SerializeToElement(EquipmentInventory),
                [new(1000, 1, "ITEM_PURCHASED", 1055, null, null, false), new(1000, 2, "ITEM_PURCHASED", 2003, null, null, false), new(1000, 3, "ITEM_PURCHASED", 2003, null, null, false)],
                [3006], [])], 120) : null;
            var slots = new[] { 1, 3, 2, 1, 1, 4, 1, 3, 1, 3, 4, 3, 3, 2, 2, 4, 2, 2 };
            var events = slots.Select((slot, index) => new SkillOrderEvent(index * 1000, index, index, slot, "NORMAL")).ToArray();
            var skillOrder = mode == "skill" ? new SkillOrderData([
                new(true, true, 18, events), new(false, true, 18, events)
            ]) : null;
            var games = mode == "empty" ? 0 : mode == "skill" ? 2 : 1;
            return Task.FromResult(new ChampionInsightsData(query.ChampionId, "Annie", query.Role, games, mode == "empty" ? 0 : 1, games, query.Patch, query.QueueId, query.Region, 0, 0, 0, [], [], []) { Equipment = equipment, SkillOrder = skillOrder });
        }
    }
}
