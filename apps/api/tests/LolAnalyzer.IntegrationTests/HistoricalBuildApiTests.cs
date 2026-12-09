using System.Net;
using System.Net.Http.Json;
using LolAnalyzer.Application.Builds;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace LolAnalyzer.IntegrationTests;

public sealed class HistoricalBuildApiTests
{
    [Fact]
    public async Task HistoricalBuildApiIsFailClosedByDefault()
    {
        await using var factory = new StatelessApiFactory();
        using var response = await factory.CreateClient().GetAsync("/api/v1/builds/champions/1", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("disabled", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ReadinessRejectsMissingRuntimeProfileAndBuildEndpointStaysDisabled()
    {
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("BuildIntelligence:Runtime:ProbeEnabled", "true");
            builder.UseSetting("BuildIntelligence:Runtime:Mode", "RolesAnywhere");
            builder.UseSetting("BuildIntelligence:Runtime:AccountId", "549509005555");
            builder.UseSetting("BuildIntelligence:Runtime:Region", "us-east-1");
            builder.UseSetting("BuildIntelligence:Runtime:RoleName", "improved-train-builds-runtime-dev");
            builder.UseSetting("BuildIntelligence:Runtime:ProfileName", "improved-train-runtime");
            builder.UseSetting("BuildIntelligence:Runtime:ProfilePath", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
        });
        using var client = factory.CreateClient();
        using var readiness = await client.GetAsync("/health/ready", TestContext.Current.CancellationToken);
        using var builds = await client.GetAsync("/api/v1/builds/champions/1", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, readiness.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, builds.StatusCode);
    }

    [Fact]
    public async Task EnabledHistoricalBuildApiReturnsSyntheticContractWithoutPuuids()
    {
        await using var factory = new HistoricalBuildApiFactory();
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/v1/builds/champions/1?role=MIDDLE&queueId=420&minimumSampleSize=2&limit=5&view=items", TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("effectivePatch", body, StringComparison.Ordinal);
        Assert.Contains("wilsonLower95", body, StringComparison.Ordinal);
        Assert.DoesNotContain("puuid", body, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, factory.Source.QueryCount);
    }

    [Fact]
    public async Task HistoricalBuildApiValidatesFiltersAndExposesOpenApiInDevelopment()
    {
        await using var factory = new HistoricalBuildApiFactory();
        using var client = factory.CreateClient();
        using var invalid = await client.GetAsync("/api/v1/builds/champions/0?role=MIDDLE&queueId=420", TestContext.Current.CancellationToken);
        using var invalidView = await client.GetAsync("/api/v1/builds/champions/1?role=MIDDLE&queueId=420&view=live", TestContext.Current.CancellationToken);
        using var openApi = await client.GetAsync("/openapi/v1.json", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidView.StatusCode);
        Assert.Equal(HttpStatusCode.OK, openApi.StatusCode);
        Assert.Contains("GetHistoricalBuildsByChampion", await openApi.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public async Task HistoricalBuildApiCacheCollapsesConcurrentIdenticalRequests()
    {
        await using var factory = new HistoricalBuildApiFactory();
        using var client = factory.CreateClient();
        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => client.GetAsync(
            "/api/v1/builds/champions/1?role=MIDDLE&queueId=420&minimumSampleSize=2&limit=5", TestContext.Current.CancellationToken)));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.Equal(1, factory.Source.QueryCount);
    }
}

public sealed class HistoricalBuildApiFactory : WebApplicationFactory<Program>
{
    public SyntheticHistoricalBuildSource Source { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["BuildIntelligence:Api:Enabled"] = "true",
            ["BuildIntelligence:Api:DefaultPatch"] = "16.1",
            ["BuildIntelligence:Api:CacheTtlSeconds"] = "60"
        }));
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<BuildApiOptions>();
            services.AddSingleton(new BuildApiOptions
            {
                Enabled = true,
                DefaultPatch = "16.1",
                CacheTtlSeconds = 60,
                MaxLimit = 50,
                MaxMinimumSampleSize = 1000
            });
            services.RemoveAll<IHistoricalBuildDataSource>();
            services.AddSingleton<IHistoricalBuildDataSource>(Source);
            services.RemoveAll<IBuildPatchVersionProvider>();
            services.AddSingleton<IBuildPatchVersionProvider>(new SyntheticPatchVersionProvider());
        });
    }
}

public sealed class SyntheticHistoricalBuildSource : IHistoricalBuildDataSource
{
    private int queryCount;
    public int QueryCount => Volatile.Read(ref queryCount);

    public Task<HistoricalBuildDataPage> QueryAsync(HistoricalBuildQuery query, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref queryCount);
        var records = Enumerable.Range(0, 6).Select(index => new HistoricalBuildRecord(
            $"SYNTHETIC-{index}", "16.1.1", "16.1", 1, "MIDDLE", 420, index < 4,
            DateTimeOffset.UtcNow.AddDays(-index), [1001, 3089, null], new RuneSnapshot("8100", "8200", [8005], [5005, null, 5001]),
            4, 14, new PurchaseSequenceResult("16.1", [new PurchaseSequenceStep(index, 1, "ACQUIRED", 1001, null, [1001], false)], [1001], true), true)).ToArray();
        var page = records.Skip(ParseCursor(query.Cursor)).Take(query.Limit).ToArray();
        var next = ParseCursor(query.Cursor) + page.Length < records.Length ? (ParseCursor(query.Cursor) + page.Length).ToString(System.Globalization.CultureInfo.InvariantCulture) : null;
        return Task.FromResult(new HistoricalBuildDataPage(page, next, "synthetic-fixture", false));
    }

    private static int ParseCursor(string? cursor) => int.TryParse(cursor, out var value) && value >= 0 ? value : 0;
}

public sealed class SyntheticPatchVersionProvider : IBuildPatchVersionProvider
{
    public Task<BuildPatchVersion?> GetCurrentAsync(CancellationToken cancellationToken) =>
        Task.FromResult<BuildPatchVersion?>(new BuildPatchVersion("16.1", "synthetic-fixture", DateTimeOffset.UtcNow));

    public Task<IReadOnlyList<BuildPatchVersion>> GetAvailableAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<BuildPatchVersion>>([new BuildPatchVersion("16.1", "synthetic-fixture", DateTimeOffset.UtcNow)]);
}
