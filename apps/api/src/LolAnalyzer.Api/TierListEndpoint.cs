using System.Text.RegularExpressions;
using LolAnalyzer.Application.Champions;
using LolAnalyzer.Infrastructure.Builds;
using LolAnalyzer.Infrastructure.Champions;
using Microsoft.Extensions.Caching.Memory;
using Npgsql;

namespace LolAnalyzer.Api;

internal static partial class TierListEndpoint
{
    public static void AddTierList(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<TierListCache>();
        services.AddSingleton<ITierListDataSource>(sp =>
        {
            var existing = sp.GetService<NpgsqlDataSource>();
            if (existing is not null) return new PostgreSqlTierListDataSource(existing);
            var options = configuration.GetSection("TierList:PostgreSql").Get<PostgreSqlBuildOptions>();
            return options is null || string.IsNullOrWhiteSpace(options.ConnectionString)
                ? new UnavailableSource() : new OwnedSource(PostgreSqlBuildRuntime.CreateDataSource(options));
        });
    }

    public static void MapTierList(this WebApplication app) => app.MapGet("/api/v1/champions/tier-list", async Task<IResult> (
        HttpRequest request, ITierListDataSource source, TierListCache cache, IConfiguration configuration, CancellationToken token) =>
    {
        var allowed = new HashSet<string>(["role", "patch", "queueId", "region", "minimumGames", "includeZeroWins", "sortBy"], StringComparer.Ordinal);
        if (request.Query.Any(x => !allowed.Contains(x.Key) || x.Value.Count != 1)) return Results.BadRequest(new { code = "invalid_tier_list_parameters" });
        var role = TierListStatistics.NormalizeRole(request.Query["role"].FirstOrDefault());
        var patch = request.Query["patch"].FirstOrDefault();
        var region = request.Query["region"].FirstOrDefault()?.ToLowerInvariant();
        var sort = request.Query["sortBy"].FirstOrDefault() ?? "wilson";
        var minimum = configuration.GetValue("TierList:MinimumGames", 30);
        int? queue = null;
        var include = false;
        if (role == "UNKNOWN" || (patch is not null && patch != "unknown" && !PatchPattern().IsMatch(patch)) ||
            (region is not null && !RegionPattern().IsMatch(region)) || sort is not ("wilson" or "winRate") ||
            (request.Query.ContainsKey("minimumGames") && !int.TryParse(request.Query["minimumGames"], out minimum)) || minimum is < 1 or > 1000000 ||
            (request.Query.ContainsKey("includeZeroWins") && !bool.TryParse(request.Query["includeZeroWins"], out include)))
            return Results.BadRequest(new { code = "invalid_tier_list_parameters" });
        if (request.Query.ContainsKey("queueId"))
        {
            if (!int.TryParse(request.Query["queueId"], out var value) || value < 0) return Results.BadRequest(new { code = "invalid_tier_list_parameters" });
            queue = value;
        }
        var query = new TierListQuery(role, patch, queue, region, minimum, include, sort);
        try
        {
            using var budget = CancellationTokenSource.CreateLinkedTokenSource(token);
            budget.CancelAfter(TimeSpan.FromSeconds(12));
            var data = await cache.ReadAsync(source, query, Math.Clamp(configuration.GetValue("TierList:CacheSeconds", 120), 60, 300), budget.Token);
            return Results.Ok(TierListStatistics.Calculate(data.Data, query, data.AsOf));
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { return Results.Problem(statusCode: 504, title: "tier_list_timeout"); }
        catch (NpgsqlException exception) when (exception.InnerException is TimeoutException) { return Results.Problem(statusCode: 504, title: "tier_list_timeout"); }
        catch (NpgsqlException) { return Results.Problem(statusCode: 503, title: "tier_list_database_unavailable"); }
        catch (TimeoutException) { return Results.Problem(statusCode: 504, title: "tier_list_timeout"); }
        catch (InvalidOperationException) { return Results.Problem(statusCode: 503, title: "tier_list_database_unavailable"); }
    });

    [GeneratedRegex(@"^\d{1,3}\.\d{1,3}$", RegexOptions.CultureInvariant)] private static partial Regex PatchPattern();
    [GeneratedRegex(@"^[a-z]{2,5}\d?$", RegexOptions.CultureInvariant)] private static partial Regex RegionPattern();
    private sealed class UnavailableSource : ITierListDataSource
    { public Task<TierListData> ReadAsync(TierListQuery query, CancellationToken cancellationToken) => throw new InvalidOperationException("Tier List PostgreSQL is not configured."); }
    private sealed class OwnedSource(NpgsqlDataSource dataSource) : ITierListDataSource, IDisposable
    {
        public Task<TierListData> ReadAsync(TierListQuery query, CancellationToken cancellationToken) => new PostgreSqlTierListDataSource(dataSource).ReadAsync(query, cancellationToken);
        public void Dispose() => dataSource.Dispose();
    }
}
internal sealed class TierListCache : IDisposable
{
    private readonly MemoryCache cache = new(new MemoryCacheOptions { SizeLimit = 128 });
    private readonly SemaphoreSlim gate = new(1);
    internal sealed record Snapshot(TierListData Data, DateTimeOffset AsOf);
    public async Task<Snapshot> ReadAsync(ITierListDataSource source, TierListQuery query, int seconds, CancellationToken token)
    {
        // Presentation filters do not fragment the database cache.
        var key = (query.Role, query.Patch, query.QueueId, query.Region);
        if (cache.TryGetValue<Snapshot>(key, out var hit)) return hit!;
        await gate.WaitAsync(token);
        try
        {
            if (cache.TryGetValue<Snapshot>(key, out hit)) return hit!;
            var value = new Snapshot(await source.ReadAsync(query, token), DateTimeOffset.UtcNow);
            cache.Set(key, value, new MemoryCacheEntryOptions { Size = 1, AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(seconds) });
            return value;
        }
        finally { gate.Release(); }
    }
    public void Dispose() { cache.Dispose(); gate.Dispose(); }
}
