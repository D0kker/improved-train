using Amazon.DynamoDBv2.Model;
using LolAnalyzer.Application.Builds;
using LolAnalyzer.Infrastructure.Builds;
using System.Net;
using System.Text;
using LolAnalyzer.Application.Caching;
using LolAnalyzer.Application.Observability;
using LolAnalyzer.Application.Riot;
using LolAnalyzer.Infrastructure.Caching;
using LolAnalyzer.Infrastructure.Riot;
using Xunit;

namespace LolAnalyzer.UnitTests;

public sealed class RiotApiClientTests
{
    private static readonly int[] ExpectedInventory = [1001, 0, 2003, 0, 0, 0, 3340];
    [Theory]
    [InlineData(1100000, true)]
    [InlineData(8388609, false)]
    public async Task TimelineUsesSeparateBoundedBodyBudget(int bytes, bool accepted)
    {
        using var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        { Content = new StringContent(new string(' ', bytes)) });
        using var http = new HttpClient(handler) { MaxResponseContentBufferSize = 1024 * 1024 };
        var client = CreateRiotClient(http, new RiotOptions { ApiKey = "unit-test-key" });
        if (accepted)
            Assert.Equal(bytes, (await client.GetMatchTimelineAsync("LA1_TEST", TestContext.Current.CancellationToken))!.Length);
        else
            await Assert.ThrowsAsync<HttpRequestException>(() => client.GetMatchTimelineAsync("LA1_TEST", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task HistoricalListsUseEndTimeSecondsAndRegionalCacheKeys()
    {
        var hosts = new List<string>();
        using var handler = new StubHttpMessageHandler(request =>
        {
            hosts.Add(request.RequestUri!.Host);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("[]", Encoding.UTF8, "application/json") };
        });
        using var http = new HttpClient(handler);
        var client = CreateRiotClient(http, new RiotOptions { ApiKey = "unit-test-key" });
        await client.ForPlatform("EUW1").GetMatchIdsBeforeAsync("owner", 6, 1_700_000_000, TestContext.Current.CancellationToken);
        Assert.Contains("count=6&endTime=1700000000", handler.Request!.RequestUri!.Query, StringComparison.Ordinal);
        await client.ForPlatform("LA1").GetMatchIdsBeforeAsync("owner", 6, 1_700_000_000, TestContext.Current.CancellationToken);
        Assert.Equal(["europe.api.riotgames.com", "americas.api.riotgames.com"], hosts);
        Assert.Equal("EUW1", RiotRouting.PlatformForMatch("EUW1_123", null, "LA1"));
    }

    [Fact]
    public async Task OversizedRiotBodiesAreRejectedBeforeDeserialization()
    {
        using var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        { Content = new StringContent(new string('x', 2048)) });
        using var http = new HttpClient(handler) { MaxResponseContentBufferSize = 1024 };
        var client = CreateRiotClient(http, new RiotOptions { ApiKey = "unit-test-key" });
        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetMatchAsync("LA1_TEST", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GetAccountByRiotIdAsyncUsesRegionalEndpointEncodedPathAndTokenHeader()
    {
        using var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                """{"puuid":"puuid-123","gameName":"Ana Uno","tagLine":"LAN"}""",
                Encoding.UTF8,
                "application/json"),
        });
        using var client = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://americas.api.riotgames.com/"),
        };
        var riotClient = CreateRiotClient(client, new RiotOptions
        {
            ApiKey = "unit-test-key",
            RegionalRouting = "americas",
        });

        var account = await riotClient.GetAccountByRiotIdAsync("Ana Uno", "LAN", TestContext.Current.CancellationToken);

        Assert.NotNull(account);
        Assert.Equal("puuid-123", account.Puuid);
        Assert.Equal("Ana Uno", account.GameName);
        Assert.Equal("/riot/account/v1/accounts/by-riot-id/Ana%20Uno/LAN", handler.Request!.RequestUri!.AbsolutePath);
        Assert.Equal("unit-test-key", handler.Request.Headers.GetValues("X-Riot-Token").Single());
    }

    [Fact]
    public async Task GetAccountByRiotIdAsyncReturnsNullForNotFound()
    {
        using var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        using var client = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://americas.api.riotgames.com/"),
        };
        var riotClient = CreateRiotClient(client, new RiotOptions { ApiKey = "unit-test-key" });

        var account = await riotClient.GetAccountByRiotIdAsync("Unknown", "LAN", TestContext.Current.CancellationToken);

        Assert.Null(account);
    }

    [Fact]
    public async Task GetMatchIdsAsyncUsesEncodedPuuidAndBoundedPagingQuery()
    {
        using var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("[\"TEST_1\",\"TEST_2\"]", Encoding.UTF8, "application/json"),
        });
        using var client = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://americas.api.riotgames.com/"),
        };
        var riotClient = CreateRiotClient(client, new RiotOptions { ApiKey = "unit-test-key" });

        var matchIds = await riotClient.GetMatchIdsAsync("puuid/with space", 2, 2, TestContext.Current.CancellationToken);

        Assert.Equal(["TEST_1", "TEST_2"], matchIds);
        Assert.Equal(
            "/lol/match/v5/matches/by-puuid/puuid%2Fwith%20space/ids?start=2&count=2",
            handler.Request!.RequestUri!.PathAndQuery);
    }

    [Fact]
    public async Task GetMatchAsyncPreservesRawJsonAndNormalizesACompletedMatch()
    {
        const string responseBody = """
            {"metadata":{"matchId":"TEST_1"},"info":{"queueId":420,"gameCreation":1700000000000,"gameStartTimestamp":1700000010000,"gameEndTimestamp":1700001210000,"gameDuration":1200,"gameVersion":"test","gameMode":"CLASSIC","gameType":"MATCHED_GAME","mapId":11,"participants":[{"puuid":"test-puuid","riotIdGameName":"Test","riotIdTagline":"TAG","teamId":100,"participantId":1,"profileIcon":29,"championId":1,"championName":"Annie","teamPosition":"MIDDLE","individualPosition":"MIDDLE","kills":1,"deaths":2,"assists":3,"win":true,"goldEarned":1000,"totalDamageDealtToChampions":2000,"visionScore":10,"totalMinionsKilled":50,"neutralMinionsKilled":5,"item0":1001,"item1":0,"item2":2003,"item3":0,"item4":0,"item5":0,"item6":3340,"roleBoundItem":1001}]}}
            """;
        using var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(responseBody, Encoding.UTF8, "application/json"),
        });
        using var client = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://americas.api.riotgames.com/"),
        };
        var riotClient = CreateRiotClient(client, new RiotOptions { ApiKey = "unit-test-key" });

        var match = await riotClient.GetMatchAsync("TEST_1", TestContext.Current.CancellationToken);
        Assert.Equal(29, match!.Participants[0].ProfileIconId);
        Assert.Equal(ExpectedInventory, match.Participants[0].CompleteItemIds);
        Assert.Equal(1001, match.Participants[0].RoleBoundItemId);
        Assert.Equal("MIDDLE", match.Participants[0].TeamPosition);

        Assert.NotNull(match);
        Assert.Equal("TEST_1", match.RiotMatchId);
        Assert.Equal(responseBody, match.RawJson);
        Assert.Equal(55, Assert.Single(match.Participants).Cs);
        Assert.Equal("CLASSIC", match.GameMode);
        Assert.Equal(11, match.MapId);

        using var partialHandler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(responseBody.Replace(",\"item6\":3340", "", StringComparison.Ordinal), Encoding.UTF8, "application/json"),
        });
        using var partialClient = new HttpClient(partialHandler) { BaseAddress = new Uri("https://americas.api.riotgames.com/") };
        var partial = await CreateRiotClient(partialClient, new RiotOptions { ApiKey = "unit-test-key" }).GetMatchAsync("TEST_1", TestContext.Current.CancellationToken);
        Assert.Null(partial!.Participants[0].CompleteItemIds);
    }

    [Fact]
    public async Task MatchParserCapturesReviewedGameplayOnlyAndKeepsAbsentFieldsUnknown()
    {
        const string json = """
        {"metadata":{"matchId":"LA1_SYNTHETIC"},"info":{"gameId":9876543210,"gameEndTimestamp":1700001210000,
        "teams":[{"teamId":100,"win":true,"objectives":{"tower":{"kills":8,"first":true},"dragon":{"kills":3},"unknown":{"secret":"ignored"}}}],
        "participants":[{"puuid":"synthetic-1","teamId":100,"participantId":1,"championId":1,"championName":"Annie",
        "teamPosition":"MIDDLE","lane":"MIDDLE","role":"SOLO","kills":1,"deaths":2,"assists":3,"win":true,
        "goldEarned":10000,"goldSpent":9000,"champLevel":18,"totalDamageDealtToChampions":2000,"visionScore":10,
        "totalMinionsKilled":50,"neutralMinionsKilled":5,"totalDamageTaken":18000,"totalHeal":0,
        "challenges":{"killParticipation":0.5,"damagePerMinute":123.4,"unknownField":777,"playerName":"not-persisted"},
        "perks":{"styles":[{"description":"primaryStyle","style":8000,"selections":[{"perk":8005,"var1":12,"var2":4,"var3":5}]}]}}]}}
        """;
        using var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        { Content = new StringContent(json, Encoding.UTF8, "application/json") });
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://americas.api.riotgames.com/") };
        var match = await CreateRiotClient(client, new RiotOptions { ApiKey = "unit-test-key" })
            .GetMatchAsync("LA1_SYNTHETIC", TestContext.Current.CancellationToken);
        Assert.Equal(9876543210, match!.GameId);
        var team = Assert.Single(match.Teams);
        Assert.True(team.Win);
        Assert.Equal(2, team.Objectives.Count);
        Assert.Equal(8, team.Objectives["tower"].Kills);
        Assert.Null(team.Objectives["dragon"].First);
        var player = Assert.Single(match.Participants);
        Assert.Equal("SOLO", player.OriginalRole);
        Assert.Equal("MIDDLE", player.Lane);
        Assert.Equal(18, player.Performance!.ChampionLevel);
        Assert.Equal(9000, player.Performance.GoldSpent);
        Assert.Equal(0, player.Performance.TotalHeal);
        Assert.Null(player.Performance.DragonKills);
        Assert.Equal(2, player.Performance.Challenges.Count);
        Assert.Equal(0.5, player.Performance.Challenges["killParticipation"]);
        Assert.Equal(12, Assert.Single(player.Perks!.Selections).Var1);
    }

    [Fact]
    public async Task MissingGameplayValuesStayUnknownThroughDynamoStorageAndNeverBecomeDefeats()
    {
        const string json = """
        {"metadata":{"matchId":"LA1_SYNTHETIC_UNKNOWN"},"info":{"queueId":420,"gameVersion":"26.1.1","gameEndTimestamp":1700001210000,
        "participants":[{"puuid":"synthetic-1","teamId":100,"participantId":1,"championId":1,"championName":"Annie","teamPosition":"MIDDLE"}]}}
        """;
        using var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        { Content = new StringContent(json, Encoding.UTF8, "application/json") });
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://americas.api.riotgames.com/") };
        var match = await CreateRiotClient(client, new RiotOptions { ApiKey = "unit-test-key" })
            .GetMatchAsync("LA1_SYNTHETIC_UNKNOWN", TestContext.Current.CancellationToken);
        var participant = Assert.Single(match!.Participants);
        Assert.NotNull(participant.Performance);
        Assert.Null(participant.Performance.Kills);
        Assert.Null(participant.Performance.Deaths);
        Assert.Null(participant.Performance.Assists);
        Assert.Null(participant.Performance.Win);
        Assert.Null(participant.Performance.GoldEarned);
        Assert.Null(participant.Performance.TotalDamageDealtToChampions);
        Assert.Null(participant.Performance.VisionScore);
        Assert.Null(participant.Performance.Cs);
        var source = match with
        {
            Participants = Enumerable.Range(1, 10).Select(id => participant with
            { ParticipantId = id, Puuid = $"synthetic-{id}", TeamId = id <= 5 ? 100 : 200 }).ToArray()
        };
        var snapshot = MatchBuildNormalizer.Normalize(source, "la1");
        Assert.All(snapshot.Participants, item => Assert.Null(item.Kda));
        var store = new NullableProjectionStore();
        var repository = new DynamoDbBuildRepository(store, new DynamoDbBuildRepositoryOptions { Enabled = true });
        await repository.SaveAsync(snapshot, TestContext.Current.CancellationToken);
        foreach (var item in store.Items.Where(item => item["entity"].S == "participant"))
            foreach (var key in new[] { "kills", "deaths", "assists", "win", "goldEarned", "totalDamageDealtToChampions", "visionScore", "cs" })
                Assert.True(item[key].NULL);
        var restored = await repository.GetSnapshotAsync("la1", match.RiotMatchId, TestContext.Current.CancellationToken);
        Assert.NotNull(restored);
        Assert.All(restored.Participants, item =>
        {
            Assert.NotNull(item.Performance);
            Assert.Null(item.Performance.Win);
            Assert.Null(item.Performance.Kills);
            Assert.Null(item.Kda);
        });
        var historical = await repository.QueryByDimensionAsync("26.1", 1, "MIDDLE", 420, 100, null, TestContext.Current.CancellationToken);
        Assert.Empty(historical.Items);

        // An explicit false remains a known defeat, while missing wins stay excluded.
        var explicitDefeat = source with
        {
            RiotMatchId = "LA1_SYNTHETIC_DEFEAT",
            Participants =
            [participant with { Performance = participant.Performance with { Win = false, Kills = 0, Deaths = 1, Assists = 0 } }]
        };
        await repository.SaveAsync(MatchBuildNormalizer.Normalize(explicitDefeat, "la1"), TestContext.Current.CancellationToken);
        historical = await repository.QueryByDimensionAsync("26.1", 1, "MIDDLE", 420, 100, null, TestContext.Current.CancellationToken);
        Assert.False(Assert.Single(historical.Items).Win);
    }

    private sealed class NullableProjectionStore : IDynamoDbStore
    {
        public List<Dictionary<string, AttributeValue>> Items { get; } = [];
        public Task<PutItemResponse> PutItemAsync(PutItemRequest request, CancellationToken cancellationToken)
        {
            Items.Add(request.Item);
            return Task.FromResult(new PutItemResponse());
        }
        public Task<QueryResponse> QueryAsync(QueryRequest request, CancellationToken cancellationToken)
        {
            var rows = request.ExpressionAttributeValues.TryGetValue(":pk", out var partition)
                ? Items.Where(item => item["pk"].S == partition.S)
                : Items.Where(item => item.TryGetValue("gsi1pk", out var dimension)
                    && dimension.S == request.ExpressionAttributeValues[":dimension"].S);
            return Task.FromResult(new QueryResponse { Items = rows.ToList() });
        }
    }

    [Fact]
    public async Task MatchTimelineUsesMatchV5TimelineRouteAndResponseCache()
    {
        using var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        { Content = new StringContent("{\"info\":{\"frames\":[]}}", Encoding.UTF8, "application/json") });
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://americas.api.riotgames.com/") };
        var riotClient = CreateRiotClient(client, new RiotOptions { ApiKey = "unit-test-key" });

        var first = await riotClient.GetMatchTimelineAsync("TEST_1", TestContext.Current.CancellationToken);
        var second = await riotClient.GetMatchTimelineAsync("TEST_1", TestContext.Current.CancellationToken);

        Assert.Equal(first, second);
        Assert.Equal("/lol/match/v5/matches/TEST_1/timeline", handler.Request!.RequestUri!.AbsolutePath);
        Assert.Equal(1, handler.CallCount);
    }

    [Fact]
    public async Task RateLimitResponseRetriesOnceAfterRetryAfterThenSucceeds()
    {
        using var handler = new StubHttpMessageHandler((_, callCount) =>
        {
            if (callCount == 1)
            {
                var limited = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
                limited.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.Zero);
                return limited;
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"puuid":"puuid-123","gameName":"Ana","tagLine":"LAN"}""",
                    Encoding.UTF8,
                    "application/json"),
            };
        });
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://americas.api.riotgames.com/") };
        var options = new RiotOptions
        {
            ApiKey = "unit-test-key",
            BaseRetryDelayMilliseconds = 1,
            MaxRetryAttempts = 2,
        };
        var riotClient = CreateRiotClient(client, options);

        var account = await riotClient.GetAccountByRiotIdAsync("Ana", "LAN", TestContext.Current.CancellationToken);

        Assert.NotNull(account);
        Assert.Equal(2, handler.CallCount);
    }

    [Fact]
    public async Task RateLimitResponseDoesNotRetryBeyondConfiguredBound()
    {
        using var handler = new StubHttpMessageHandler((_, _) =>
        {
            var limited = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            limited.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(2));
            return limited;
        });
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://americas.api.riotgames.com/") };
        var options = new RiotOptions
        {
            ApiKey = "unit-test-key",
            MaxRetryAttempts = 2,
            MaxRetryDelaySeconds = 1,
        };
        var riotClient = CreateRiotClient(client, options);

        var exception = await Assert.ThrowsAsync<RiotApiException>(() =>
            riotClient.GetAccountByRiotIdAsync("Ana", "LAN", TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.TooManyRequests, exception.StatusCode);
        Assert.Equal(1, handler.CallCount);
    }

    [Fact]
    public async Task RateLimiterBoundsConcurrencyAndReleasesWaitingRequest()
    {
        using var limiter = new RiotRateLimiter(
            new RiotOptions { RequestConcurrency = 1 },
            TimeProvider.System);
        using var firstLease = await limiter.AcquireAsync(TestContext.Current.CancellationToken);

        var secondLeaseTask = limiter.AcquireAsync(TestContext.Current.CancellationToken).AsTask();
        Assert.False(secondLeaseTask.IsCompleted);

        firstLease.Dispose();
        using var secondLease = await secondLeaseTask;
        Assert.True(secondLeaseTask.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task RateLimiterCooldownWaitIsCooperativelyCancellable()
    {
        using var limiter = new RiotRateLimiter(
            new RiotOptions { RequestConcurrency = 1 },
            TimeProvider.System);
        limiter.RegisterRetryAfter(TimeSpan.FromSeconds(5));
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(20));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            using var lease = await limiter.AcquireAsync(cancellation.Token);
        });
    }

    private static RiotApiClient CreateRiotClient(HttpClient client, RiotOptions options)
    {
        options.Validate();
        var timeProvider = TimeProvider.System;
        var cacheOptions = new CacheOptions();
        cacheOptions.Validate();
        return new RiotApiClient(
            client,
            options,
            new RiotRateLimiter(options, timeProvider),
            timeProvider,
            new OperationalMetrics(),
            new RiotResponseCache(new MemoryCacheService(timeProvider, cacheOptions)),
            cacheOptions);
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, int, HttpResponseMessage> responseFactory;

        public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responseFactory)
            : this((request, _) => responseFactory(request))
        {
        }

        public StubHttpMessageHandler(Func<HttpRequestMessage, int, HttpResponseMessage> responseFactory)
        {
            this.responseFactory = responseFactory;
        }

        public HttpRequestMessage? Request { get; private set; }

        public int CallCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            CallCount++;
            return Task.FromResult(responseFactory(request, CallCount));
        }
    }
}
