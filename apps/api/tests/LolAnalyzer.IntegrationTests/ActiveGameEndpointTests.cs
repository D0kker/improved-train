using System.Net;
using System.Text;
using System.Text.Json;
using LolAnalyzer.Application.Riot;
using LolAnalyzer.Application.Stateless;
using LolAnalyzer.Infrastructure.Riot;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace LolAnalyzer.IntegrationTests;

public sealed class ActiveGameEndpointTests
{
    [Theory]
    [InlineData(200, 200)]
    [InlineData(404, 200)]
    [InlineData(403, 403)]
    [InlineData(401, 403)]
    [InlineData(429, 503)]
    [InlineData(500, 503)]
    [InlineData(502, 503)]
    [InlineData(503, 503)]
    [InlineData(504, 503)]
    public async Task RealRiotClientAndMiddlewarePreserveAbsenceVersusFailure(int upstream, int expected)
    {
        await using var factory = new ActiveGameFactory(upstream);
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/v1/players/owner-puuid/active-game?platformRegion=la1", TestContext.Current.CancellationToken);
        Assert.Equal((HttpStatusCode)expected, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        if (upstream == 404) Assert.True(body is "" or "null");
        else
        {
            using var json = JsonDocument.Parse(body);
            if (upstream == 200) Assert.Equal(123, json.RootElement.GetProperty("gameId").GetInt64());
            else
            {
                Assert.Equal(expected, json.RootElement.GetProperty("status").GetInt32());
                if (upstream is 401 or 403)
                    Assert.Equal("Active-game information unavailable or restricted", json.RootElement.GetProperty("title").GetString());
            }
        }
        Assert.Equal(1, factory.Calls);
        Assert.Equal("la1.api.riotgames.com", factory.Host);
        Assert.Equal("/lol/spectator/v5/active-games/by-summoner/owner-puuid", factory.Path);
        Assert.DoesNotContain("synthetic-test-key", body, StringComparison.Ordinal);
        Assert.DoesNotContain("owner-puuid", body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("timeout", 503)]
    [InlineData("transport", 503)]
    [InlineData("budget", 504)]
    public async Task FailuresAreProblemResponsesRatherThanSuccessfulNull(string failure, int expected)
    {
        await using var factory = new ActiveGameFactory(200, failure);
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/v1/players/owner-puuid/active-game?platformRegion=la1", TestContext.Current.CancellationToken);
        Assert.Equal((HttpStatusCode)expected, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(expected, json.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(1, factory.Calls);
    }

    [Theory]
    [InlineData(401)]
    [InlineData(403)]
    public async Task OtherEndpointsRetainTheGlobalAuthorizationErrorPolicy(int upstream)
    {
        await using var factory = new ActiveGameFactory(upstream);
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/v1/players/by-riot-id/Synthetic/TEST?platformRegion=la1", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal(1, factory.Calls);
    }

    [Fact]
    public async Task DisconnectCancelsTheActualUpstreamRequest()
    {
        await using var factory = new ActiveGameFactory(200, "cancel");
        using var client = factory.CreateClient();
        using var cancellation = new CancellationTokenSource();
        var request = client.GetAsync("/api/v1/players/owner-puuid/active-game?platformRegion=la1", cancellation.Token);
        await factory.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        await factory.Cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal(1, factory.Calls);
    }

    private sealed class ActiveGameFactory(int status, string? failure = null) : WebApplicationFactory<Program>
    {
        private string? Failure => failure;
        private int Status => status;
        public int Calls { get; private set; }
        public string? Host { get; private set; }
        public string? Path { get; private set; }
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Cancelled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RIOT_API_KEY"] = "synthetic-test-key",
                ["RIOT_PLATFORM_REGION"] = "la1",
                ["RIOT_MAX_RETRY_ATTEMPTS"] = "0",
                ["OnDemandAnalysis:RequestTimeoutSeconds"] = failure == "budget" ? "5" : "180",
            }));
            // Keep the production typed Riot client, limiter, cache and middleware; replace only HTTP transport.
            builder.ConfigureTestServices(services =>
            {
                // Program eagerly binds these options before the test configuration provider is applied.
                services.RemoveAll<RiotOptions>();
                services.AddSingleton(new RiotOptions { ApiKey = "synthetic-test-key", PlatformRegion = "la1", MaxRetryAttempts = 0 });
                services.RemoveAll<OnDemandAnalysisOptions>();
                services.AddSingleton(new OnDemandAnalysisOptions { RequestTimeoutSeconds = failure == "budget" ? 5 : 180 });
                services.AddHttpClient<IRiotApiClient, RiotApiClient>()
                    .ConfigureHttpClient(http => http.Timeout = failure == "timeout" ? TimeSpan.FromMilliseconds(50) : TimeSpan.FromSeconds(30))
                    .ConfigurePrimaryHttpMessageHandler(() => new Handler(this));
            });
        }

        private sealed class Handler(ActiveGameFactory owner) : HttpMessageHandler
        {
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                owner.Calls++;
                owner.Host = request.RequestUri!.Host;
                owner.Path = request.RequestUri.AbsolutePath;
                owner.Entered.TrySetResult();
                if (owner.Failure == "transport") throw new HttpRequestException("Synthetic transport failure.");
                if (owner.Failure is "timeout" or "budget" or "cancel")
                {
                    try { await Task.Delay(Timeout.Infinite, cancellationToken); }
                    catch (OperationCanceledException) { owner.Cancelled.TrySetResult(); throw; }
                }
                return new HttpResponseMessage((HttpStatusCode)owner.Status)
                {
                    Content = new StringContent(owner.Status == 200
                        ? """{"gameId":123,"gameQueueConfigId":420,"gameStartTime":1700000000000,"gameLength":42,"participants":[]}"""
                        : """{"message":"Synthetic upstream error"}""", Encoding.UTF8, "application/json"),
                };
            }
        }
    }
}
