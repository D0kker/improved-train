using System.Net;
using System.Text;
using LolAnalyzer.Application.Caching;
using LolAnalyzer.Application.Observability;
using LolAnalyzer.Application.Riot;
using LolAnalyzer.Infrastructure.Caching;
using LolAnalyzer.Infrastructure.Riot;
using Xunit;

namespace LolAnalyzer.UnitTests;

public sealed class ActiveGameApiClientTests
{
    private const string Game = """{"gameId":123,"gameQueueConfigId":420,"gameStartTime":1700000000000,"gameLength":42,"participants":[]}""";

    [Theory]
    [InlineData("LA1", "la1.api.riotgames.com")]
    [InlineData("la1", "la1.api.riotgames.com")]
    [InlineData("EUW1", "euw1.api.riotgames.com")]
    public async Task SpectatorUsesOwnerPuuidDirectlyWithoutSummonerLookup(string platform, string host)
    {
        using var handler = new Handler((request, _) =>
        {
            Assert.Equal(host, request.RequestUri!.Host);
            // A Summoner-V4 response would have a DIFFERENT id. It must never be requested.
            if (request.RequestUri.AbsolutePath.Contains("/summoner/v4/", StringComparison.Ordinal))
                return Task.FromResult(Json("""{"id":"different-summoner-id","puuid":"owner/with space"}"""));
            Assert.Equal("/lol/spectator/v5/active-games/by-summoner/owner%2Fwith%20space", request.RequestUri.AbsolutePath);
            Assert.Equal("synthetic-test-key", request.Headers.GetValues("X-Riot-Token").Single());
            return Task.FromResult(Json(Game));
        });
        using var http = new HttpClient(handler);
        var game = await Create(http).ForPlatform(platform).GetActiveGameAsync("owner/with space", TestContext.Current.CancellationToken);
        Assert.NotNull(game);
        Assert.Equal(123, game.GameId);
        Assert.Equal(420, game.QueueId);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(1700000000000), game.GameStartTime);
        Assert.Equal(42, game.GameLengthSeconds);
        Assert.Empty(game.Participants);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task NotFoundIsTheOnlyAbsentGameAndIsNotCached()
    {
        using var handler = new Handler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)));
        using var http = new HttpClient(handler);
        var riot = Create(http);
        Assert.Null(await riot.GetActiveGameAsync("owner", TestContext.Current.CancellationToken));
        Assert.Null(await riot.GetActiveGameAsync("owner", TestContext.Current.CancellationToken));
        Assert.Equal(2, handler.Calls);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.GatewayTimeout)]
    public async Task FailuresPropagateAndAnExplicitRetryCanRecover(HttpStatusCode status)
    {
        var calls = 0;
        using var handler = new Handler((_, _) => Task.FromResult(++calls == 1 ? new HttpResponseMessage(status) : Json(Game)));
        using var http = new HttpClient(handler);
        var riot = Create(http);
        var error = await Assert.ThrowsAsync<RiotApiException>(() => riot.GetActiveGameAsync("owner", TestContext.Current.CancellationToken));
        Assert.Equal(status, error.StatusCode);
        Assert.NotNull(await riot.GetActiveGameAsync("owner", TestContext.Current.CancellationToken));
        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public async Task RateLimitUsesBoundedSharedRetryAndThenReturnsSuccess()
    {
        var calls = 0;
        using var handler = new Handler((_, _) =>
        {
            if (++calls > 1) return Task.FromResult(Json(Game));
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromMilliseconds(1));
            return Task.FromResult(response);
        });
        using var http = new HttpClient(handler);
        Assert.NotNull(await Create(http, retries: 1).GetActiveGameAsync("owner", TestContext.Current.CancellationToken));
        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public async Task TransportFailureDoesNotBecomeNullOrPoisonLaterRequests()
    {
        var calls = 0;
        using var handler = new Handler((_, _) => ++calls == 1
            ? Task.FromException<HttpResponseMessage>(new HttpRequestException("Synthetic transport failure"))
            : Task.FromResult(Json(Game)));
        using var http = new HttpClient(handler);
        var riot = Create(http);
        await Assert.ThrowsAsync<HttpRequestException>(() => riot.GetActiveGameAsync("owner", TestContext.Current.CancellationToken));
        Assert.NotNull(await riot.GetActiveGameAsync("owner", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task HttpTimeoutPropagates()
    {
        using var handler = new Handler(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return Json(Game);
        });
        using var http = new HttpClient(handler) { Timeout = TimeSpan.FromMilliseconds(50) };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Create(http).GetActiveGameAsync("owner", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task CallerCancellationReachesUpstream()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var handler = new Handler(async (_, token) =>
        {
            entered.SetResult();
            await Task.Delay(Timeout.Infinite, token);
            return Json(Game);
        });
        using var http = new HttpClient(handler);
        using var cancellation = new CancellationTokenSource();
        var request = Create(http).GetActiveGameAsync("owner", cancellation.Token);
        await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task ParticipantEnrichmentAndUnidentifiedRosterEntriesArePreserved()
    {
        var paths = new List<string>();
        using var handler = new Handler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            paths.Add(path);
            if (path.Contains("/spectator/", StringComparison.Ordinal))
                return Task.FromResult(Json(Game.Replace("[]", """[{"puuid":"visible","summonerId":"visible-id","championId":1,"teamId":100},{"championId":2,"teamId":200}]""", StringComparison.Ordinal)));
            if (path.Contains("/summoner/v4/", StringComparison.Ordinal))
                return Task.FromResult(Json("""{"puuid":"visible","name":"Fallback"}"""));
            Assert.Equal("americas.api.riotgames.com", request.RequestUri.Host);
            Assert.Equal("/riot/account/v1/accounts/by-puuid/visible", path);
            return Task.FromResult(Json("""{"puuid":"visible","gameName":"Visible","tagLine":"TEST"}"""));
        });
        using var http = new HttpClient(handler);
        var riot = Create(http);
        var game = await riot.GetActiveGameAsync("owner", TestContext.Current.CancellationToken);
        Assert.NotNull(game);
        Assert.Equal(2, game.Participants.Count);
        Assert.Equal("visible", game.Participants[0].Puuid);
        Assert.Equal("Visible", game.Participants[0].GameName);
        Assert.Equal("TEST", game.Participants[0].TagLine);
        Assert.Equal("visible-id", game.Participants[0].SummonerId);
        Assert.Null(game.Participants[1].Puuid);
        Assert.Null(game.Participants[1].GameName);
        Assert.Null(game.Participants[1].TagLine);
        Assert.Equal(3, paths.Count);
        await riot.GetActiveGameAsync("owner", TestContext.Current.CancellationToken);
        Assert.Equal(6, paths.Count); // No active-game snapshot cache.
    }

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK)
    { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static RiotApiClient Create(HttpClient http, int retries = 0)
    {
        var options = new RiotOptions { ApiKey = "synthetic-test-key", MaxRetryAttempts = retries, BaseRetryDelayMilliseconds = 1 };
        var cache = new CacheOptions();
        return new RiotApiClient(http, options, new RiotRateLimiter(options, TimeProvider.System),
            TimeProvider.System, new OperationalMetrics(),
            new RiotResponseCache(new MemoryCacheService(TimeProvider.System, cache)), cache);
    }

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return send(request, cancellationToken);
        }
    }
}
