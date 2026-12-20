using System.Text.RegularExpressions;
using LolAnalyzer.Application.Champions;
using LolAnalyzer.Infrastructure.Champions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Npgsql;

namespace LolAnalyzer.Api;

internal static partial class ChampionInsightsEndpoint
{
    public static void AddChampionInsights(this IServiceCollection services)
    {
        services.AddSingleton<ChampionInsightsCache<ChampionInsightsReport>>();
        services.AddSingleton<ChampionInsightsCache<ChampionRelationsReport>>();
        services.AddSingleton<ChampionInsightFilterOptionsCache>();
        services.AddSingleton<IChampionInsightsDataSource>(sp => sp.GetService<NpgsqlDataSource>() is { } pool
            ? new PostgreSqlChampionInsightsDataSource(pool, sp.GetRequiredService<IConfiguration>().GetValue("ChampionInsights:StartingWindowSeconds", 120),
                sp.GetRequiredService<IConfiguration>().GetValue("ChampionInsights:MinimumBuildSamples", 3)) : new UnavailableSource());
        services.AddSingleton<IChampionInsightFilterOptionsDataSource>(sp => sp.GetService<NpgsqlDataSource>() is { } pool
            ? new PostgreSqlChampionInsightFilterOptionsDataSource(pool) : new UnavailableFilterOptionsSource());
    }
    public static void MapChampionInsights(this WebApplication app)
    {
        app.MapGet("/api/v1/champions/{championId:int}/insights", async Task<IResult> (
            int championId, HttpRequest request, IChampionInsightsDataSource source,
            ChampionInsightsCache<ChampionInsightsReport> cache, IConfiguration configuration, CancellationToken token) =>
        {
            if (!TryQuery(championId, request, out var query)) return InvalidParameters();
            return await ReportAsync(cache, query, configuration.GetValue("TierList:CacheSeconds", 120),
                async ct => ChampionInsightsStatistics.Calculate(await source.ReadAsync(query, ct), DateTimeOffset.UtcNow), token);
        });
        app.MapGet("/api/v1/champions/{championId:int}/relations", async Task<IResult> (
            int championId, HttpRequest request, IServiceProvider services, ChampionInsightsCache<ChampionRelationsReport> cache,
            IOptions<ChampionRelationOptions> options, IConfiguration configuration, CancellationToken token) =>
        {
            if (!TryQuery(championId, request, out var query)) return InvalidParameters();
            if (services.GetService<NpgsqlDataSource>() is not { } pool)
                return Results.Problem(statusCode: 503, title: "champion_relations_database_unavailable");
            var source = new PostgreSqlChampionRelationsDataSource(pool);
            return await ReportAsync(cache, query, configuration.GetValue("ChampionRelations:CacheSeconds", 120),
                async ct => ChampionRelationsStatistics.Calculate(query, await source.ReadAsync(query, ct), options.Value, DateTimeOffset.UtcNow), token);
        });
        app.MapGet("/api/v1/champions/{championId:int}/insight-filters", async Task<IResult> (
            int championId, HttpRequest request, IChampionInsightFilterOptionsDataSource source,
            ChampionInsightFilterOptionsCache cache, IConfiguration configuration, CancellationToken token) =>
        {
            if (championId is < 1 or > 99999 || request.Query.Count != 0)
                return Results.BadRequest(new { code = "invalid_champion_insight_filter_parameters" });
            try
            {
                using var budget = CancellationTokenSource.CreateLinkedTokenSource(token);
                budget.CancelAfter(TimeSpan.FromSeconds(12));
                var seconds = Math.Clamp(configuration.GetValue("ChampionInsights:FilterOptionsCacheSeconds", 120), 60, 300);
                return Results.Ok(await cache.ReadAsync(championId, seconds, source, budget.Token));
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            { return Results.Problem(statusCode: 504, title: "champion_insight_filters_timeout"); }
            catch (NpgsqlException exception) when (exception.InnerException is TimeoutException)
            { return Results.Problem(statusCode: 504, title: "champion_insight_filters_timeout"); }
            catch (TimeoutException) { return Results.Problem(statusCode: 504, title: "champion_insight_filters_timeout"); }
            catch (NpgsqlException) { return Results.Problem(statusCode: 503, title: "champion_insight_filters_database_unavailable"); }
            catch (InvalidOperationException) { return Results.Problem(statusCode: 503, title: "champion_insight_filters_database_unavailable"); }
        });
    }

    private static IResult InvalidParameters() => Results.BadRequest(new { code = "invalid_champion_insights_parameters" });

    private static bool TryQuery(int championId, HttpRequest request, out ChampionInsightsQuery query)
    {
        query = null!;
        var allowed = new HashSet<string>(["role", "patch", "queueId", "region"], StringComparer.Ordinal);
        var rawRole = request.Query["role"].FirstOrDefault()?.Trim().ToUpperInvariant();
        if (championId is < 1 or > 99999 || request.Query.Any(x => !allowed.Contains(x.Key) || x.Value.Count != 1)
            || rawRole is not ("TOP" or "JUNGLE" or "MIDDLE" or "MID" or "BOTTOM" or "BOT" or "ADC" or "UTILITY" or "SUPPORT" or "UNKNOWN"))
            return false;
        var patch = request.Query["patch"].FirstOrDefault();
        var region = request.Query["region"].FirstOrDefault()?.ToLowerInvariant();
        if ((patch is not null && patch != "unknown" && !PatchPattern().IsMatch(patch)) || (region is not null && !RegionPattern().IsMatch(region)))
            return false;
        int? queue = null;
        if (request.Query.ContainsKey("queueId"))
        {
            if (!int.TryParse(request.Query["queueId"], out var value) || value < 0) return false;
            queue = value;
        }
        query = new ChampionInsightsQuery(championId, TierListStatistics.NormalizeRole(rawRole), patch, queue, region);
        return true;
    }

    private static async Task<IResult> ReportAsync<T>(ChampionInsightsCache<T> cache, ChampionInsightsQuery query,
        int seconds, Func<CancellationToken, Task<T>> factory, CancellationToken token) where T : class
    {
        try
        {
            using var budget = CancellationTokenSource.CreateLinkedTokenSource(token); budget.CancelAfter(TimeSpan.FromSeconds(12));
            return Results.Ok(await cache.ReadAsync(query, Math.Clamp(seconds, 60, 300), factory, budget.Token));
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { return Results.Problem(statusCode: 504, title: "champion_insights_timeout"); }
        catch (NpgsqlException exception) when (exception.InnerException is TimeoutException) { return Results.Problem(statusCode: 504, title: "champion_insights_timeout"); }
        catch (TimeoutException) { return Results.Problem(statusCode: 504, title: "champion_insights_timeout"); }
        catch (NpgsqlException) { return Results.Problem(statusCode: 503, title: "champion_insights_database_unavailable"); }
        catch (InvalidOperationException) { return Results.Problem(statusCode: 503, title: "champion_insights_database_unavailable"); }
    }
    [GeneratedRegex(@"^\d{1,3}\.\d{1,3}$", RegexOptions.CultureInvariant)] private static partial Regex PatchPattern();
    [GeneratedRegex(@"^[a-z]{2,5}\d?$", RegexOptions.CultureInvariant)] private static partial Regex RegionPattern();
    private sealed class UnavailableSource : IChampionInsightsDataSource
    { public Task<ChampionInsightsData> ReadAsync(ChampionInsightsQuery query, CancellationToken cancellationToken) => throw new InvalidOperationException("Insights PostgreSQL is not configured."); }
    private sealed class UnavailableFilterOptionsSource : IChampionInsightFilterOptionsDataSource
    { public Task<ChampionInsightFilterOptions> ReadAsync(int championId, CancellationToken cancellationToken) => throw new InvalidOperationException("Insights PostgreSQL is not configured."); }
}
internal sealed class ChampionInsightFilterOptionsCache : IDisposable
{
    private readonly MemoryCache cache = new(new MemoryCacheOptions { SizeLimit = 64 });
    private readonly SemaphoreSlim gate = new(1);
    public async Task<ChampionInsightFilterOptions> ReadAsync(int championId, int seconds,
        IChampionInsightFilterOptionsDataSource source, CancellationToken token)
    {
        if (cache.TryGetValue<ChampionInsightFilterOptions>(championId, out var hit)) return hit!;
        await gate.WaitAsync(token);
        try
        {
            if (cache.TryGetValue<ChampionInsightFilterOptions>(championId, out hit)) return hit!;
            var options = await source.ReadAsync(championId, token);
            cache.Set(championId, options, new MemoryCacheEntryOptions
            { Size = 1, AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(seconds) });
            return options;
        }
        finally { gate.Release(); }
    }
    public void Dispose() { cache.Dispose(); gate.Dispose(); }
}
internal sealed class ChampionInsightsCache<T> : IDisposable where T : class
{
    private readonly MemoryCache cache = new(new MemoryCacheOptions { SizeLimit = 64 });
    private readonly SemaphoreSlim gate = new(1);
    public async Task<T> ReadAsync(ChampionInsightsQuery query, int seconds, Func<CancellationToken, Task<T>> factory, CancellationToken token)
    {
        if (cache.TryGetValue<T>(query, out var hit)) return hit!;
        await gate.WaitAsync(token);
        try
        {
            if (cache.TryGetValue<T>(query, out hit)) return hit!;
            var report = await factory(token);
            cache.Set(query, report, new MemoryCacheEntryOptions { Size = 1, AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(seconds) }); return report;
        }
        finally { gate.Release(); }
    }
    public void Dispose() { cache.Dispose(); gate.Dispose(); }
}
