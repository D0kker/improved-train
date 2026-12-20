using System.Text.RegularExpressions;
using LolAnalyzer.Application.Champions;
using LolAnalyzer.Infrastructure.Champions;
using Microsoft.Extensions.Caching.Memory;
using Npgsql;

namespace LolAnalyzer.Api;

internal static partial class ChampionInsightsEndpoint
{
    public static void AddChampionInsights(this IServiceCollection services)
    {
        services.AddSingleton<ChampionInsightsCache>();
        services.AddSingleton<IChampionInsightsDataSource>(sp => sp.GetService<NpgsqlDataSource>() is { } pool
            ? new PostgreSqlChampionInsightsDataSource(pool, sp.GetRequiredService<IConfiguration>().GetValue("ChampionInsights:StartingWindowSeconds", 120),
                sp.GetRequiredService<IConfiguration>().GetValue("ChampionInsights:MinimumBuildSamples", 3)) : new UnavailableSource());
    }
    public static void MapChampionInsights(this WebApplication app) => app.MapGet("/api/v1/champions/{championId:int}/insights", async Task<IResult> (
        int championId, HttpRequest request, IChampionInsightsDataSource source, ChampionInsightsCache cache, IConfiguration configuration, CancellationToken token) =>
    {
        var allowed = new HashSet<string>(["role", "patch", "queueId", "region"], StringComparer.Ordinal);
        var rawRole = request.Query["role"].FirstOrDefault()?.Trim().ToUpperInvariant();
        if (championId is < 1 or > 99999 || request.Query.Any(x => !allowed.Contains(x.Key) || x.Value.Count != 1)
            || rawRole is not ("TOP" or "JUNGLE" or "MIDDLE" or "MID" or "BOTTOM" or "BOT" or "ADC" or "UTILITY" or "SUPPORT" or "UNKNOWN"))
            return Results.BadRequest(new { code = "invalid_champion_insights_parameters" });
        var patch = request.Query["patch"].FirstOrDefault();
        var region = request.Query["region"].FirstOrDefault()?.ToLowerInvariant();
        if ((patch is not null && patch != "unknown" && !PatchPattern().IsMatch(patch)) || (region is not null && !RegionPattern().IsMatch(region)))
            return Results.BadRequest(new { code = "invalid_champion_insights_parameters" });
        int? queue = null;
        if (request.Query.ContainsKey("queueId"))
        {
            if (!int.TryParse(request.Query["queueId"], out var value) || value < 0) return Results.BadRequest(new { code = "invalid_champion_insights_parameters" });
            queue = value;
        }
        var query = new ChampionInsightsQuery(championId, TierListStatistics.NormalizeRole(rawRole), patch, queue, region);
        try
        {
            using var budget = CancellationTokenSource.CreateLinkedTokenSource(token); budget.CancelAfter(TimeSpan.FromSeconds(12));
            return Results.Ok(await cache.ReadAsync(source, query, Math.Clamp(configuration.GetValue("TierList:CacheSeconds", 120), 60, 300), budget.Token));
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { return Results.Problem(statusCode: 504, title: "champion_insights_timeout"); }
        catch (NpgsqlException exception) when (exception.InnerException is TimeoutException) { return Results.Problem(statusCode: 504, title: "champion_insights_timeout"); }
        catch (TimeoutException) { return Results.Problem(statusCode: 504, title: "champion_insights_timeout"); }
        catch (NpgsqlException) { return Results.Problem(statusCode: 503, title: "champion_insights_database_unavailable"); }
        catch (InvalidOperationException) { return Results.Problem(statusCode: 503, title: "champion_insights_database_unavailable"); }
    });
    [GeneratedRegex(@"^\d{1,3}\.\d{1,3}$", RegexOptions.CultureInvariant)] private static partial Regex PatchPattern();
    [GeneratedRegex(@"^[a-z]{2,5}\d?$", RegexOptions.CultureInvariant)] private static partial Regex RegionPattern();
    private sealed class UnavailableSource : IChampionInsightsDataSource
    { public Task<ChampionInsightsData> ReadAsync(ChampionInsightsQuery query, CancellationToken cancellationToken) => throw new InvalidOperationException("Insights PostgreSQL is not configured."); }
}
internal sealed class ChampionInsightsCache : IDisposable
{
    private readonly MemoryCache cache = new(new MemoryCacheOptions { SizeLimit = 64 });
    private readonly SemaphoreSlim gate = new(1);
    public async Task<ChampionInsightsReport> ReadAsync(IChampionInsightsDataSource source, ChampionInsightsQuery query, int seconds, CancellationToken token)
    {
        if (cache.TryGetValue<ChampionInsightsReport>(query, out var hit)) return hit!;
        await gate.WaitAsync(token);
        try
        {
            if (cache.TryGetValue<ChampionInsightsReport>(query, out hit)) return hit!;
            var report = ChampionInsightsStatistics.Calculate(await source.ReadAsync(query, token), DateTimeOffset.UtcNow);
            cache.Set(query, report, new MemoryCacheEntryOptions { Size = 1, AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(seconds) }); return report;
        }
        finally { gate.Release(); }
    }
    public void Dispose() { cache.Dispose(); gate.Dispose(); }
}
