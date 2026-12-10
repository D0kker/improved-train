using System.Net;
using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using LolAnalyzer.Application.Caching;
using LolAnalyzer.Application.Observability;
using LolAnalyzer.Application.Riot;

namespace LolAnalyzer.Infrastructure.Riot;

public sealed class RiotApiClient(
    HttpClient httpClient,
    RiotOptions options,
    IRiotRateLimiter rateLimiter,
    TimeProvider timeProvider,
    OperationalMetrics metrics,
    IRiotResponseCache responseCache,
    CacheOptions cacheOptions) : IRiotApiClient
{
    public IRiotApiClient ForPlatform(string platformRegion) => new RiotApiClient(
        httpClient,
        new RiotOptions
        {
            ApiKey = options.ApiKey,
            PlatformRegion = platformRegion.Trim().ToLowerInvariant(),
            RegionalRouting = RiotRouting.Regional(platformRegion),
            RequestTimeoutSeconds = options.RequestTimeoutSeconds,
            RankedRequestTimeoutSeconds = options.RankedRequestTimeoutSeconds,
            RequestConcurrency = options.RequestConcurrency,
            ShortWindowRequests = options.ShortWindowRequests,
            ShortWindowSeconds = options.ShortWindowSeconds,
            LongWindowRequests = options.LongWindowRequests,
            LongWindowSeconds = options.LongWindowSeconds,
            MaxRetryAttempts = options.MaxRetryAttempts,
            BaseRetryDelayMilliseconds = options.BaseRetryDelayMilliseconds,
            MaxRetryDelaySeconds = options.MaxRetryDelaySeconds,
        }, rateLimiter, timeProvider, metrics, responseCache, cacheOptions);

    public Task<RiotAccount?> GetAccountByRiotIdAsync(
        string gameName,
        string tagLine,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameName);
        ArgumentException.ThrowIfNullOrWhiteSpace(tagLine);

        return responseCache.GetOrCreateAsync(
            $"{options.RegionalRouting}:{RiotCacheKeys.Account(gameName, tagLine)}",
            TimeSpan.FromSeconds(cacheOptions.PlayerIdentityTtlSeconds),
            "riot-identity",
            token => FetchAccountByRiotIdAsync(gameName, tagLine, token),
            cancellationToken);
    }

    public async Task<RiotRankedProfile> GetRankedAsync(string puuid, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(puuid);
        if (!RankedPlatforms.IsSupported(options.PlatformRegion))
            throw new ArgumentException("Ranked information is not supported on this platform.");
        var value = await responseCache.GetOrCreateAsync(
            $"{options.PlatformRegion.Trim().ToLowerInvariant()}:{RiotCacheKeys.Ranked(puuid)}",
            TimeSpan.FromSeconds(cacheOptions.RankedTtlSeconds), "riot-ranked",
            token => FetchRankedAsync(puuid, token), cancellationToken).ConfigureAwait(false);
        return value ?? throw new RiotApiException(HttpStatusCode.BadGateway);
    }

    private async Task<RiotRankedProfile?> FetchRankedAsync(string puuid, CancellationToken cancellationToken)
    {
        var path = $"lol/league/v4/entries/by-puuid/{Uri.EscapeDataString(puuid)}";
        using var response = await SendGetAsync(path, "ranked", cancellationToken, options.GetPlatformBaseUri()).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) throw new RiotApiException(response.StatusCode);
        try
        {
            var payload = await response.Content.ReadFromJsonAsync<List<RankedResponse?>>(cancellationToken: cancellationToken).ConfigureAwait(false);
            if (payload is null) throw new RiotApiException(HttpStatusCode.BadGateway);
            var entries = new List<RiotRankedEntry>();
            foreach (var item in payload)
            {
                if (item is null || item.QueueType is not ("RANKED_SOLO_5x5" or "RANKED_FLEX_SR")
                    || item.Tier is not ("IRON" or "BRONZE" or "SILVER" or "GOLD" or "PLATINUM" or "EMERALD" or "DIAMOND" or "MASTER" or "GRANDMASTER" or "CHALLENGER")
                    || item.Rank is not ("I" or "II" or "III" or "IV") || !item.LeaguePoints.HasValue
                    || (!string.IsNullOrEmpty(item.Puuid) && !string.Equals(item.Puuid, puuid, StringComparison.Ordinal))
                    || entries.Any(entry => entry.QueueType == item.QueueType))
                    throw new RiotApiException(HttpStatusCode.BadGateway);
                entries.Add(new RiotRankedEntry(item.QueueType, item.Tier, item.Rank, item.LeaguePoints.Value));
            }
            return new RiotRankedProfile(entries.OrderBy(entry => entry.QueueType == "RANKED_SOLO_5x5" ? 0 : 1).ToArray(), timeProvider.GetUtcNow());
        }
        catch (JsonException) { throw new RiotApiException(HttpStatusCode.BadGateway); }
    }

    private sealed record RankedResponse(
        [property: JsonPropertyName("queueType")] string? QueueType,
        [property: JsonPropertyName("tier")] string? Tier,
        [property: JsonPropertyName("rank")] string? Rank,
        [property: JsonPropertyName("leaguePoints")] int? LeaguePoints,
        [property: JsonPropertyName("puuid")] string? Puuid);

    private async Task<RiotAccount?> FetchAccountByRiotIdAsync(
        string gameName,
        string tagLine,
        CancellationToken cancellationToken)
    {

        var path = $"riot/account/v1/accounts/by-riot-id/{Uri.EscapeDataString(gameName)}/{Uri.EscapeDataString(tagLine)}";
        using var response = await SendGetAsync(path, "account", cancellationToken).ConfigureAwait(false);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new RiotApiException(response.StatusCode);
        }

        var payload = await response.Content.ReadFromJsonAsync<AccountResponse>(
            cancellationToken: cancellationToken).ConfigureAwait(false);

        if (payload is null || string.IsNullOrWhiteSpace(payload.Puuid))
        {
            throw new RiotApiException(HttpStatusCode.BadGateway);
        }

        return new RiotAccount(payload.Puuid, payload.GameName ?? gameName, payload.TagLine ?? tagLine);
    }

    public async Task<IReadOnlyList<string>> GetMatchIdsAsync(
        string puuid,
        int start,
        int count,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(puuid);
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, 100);

        var cached = await responseCache.GetOrCreateAsync(
            $"{options.RegionalRouting}:{RiotCacheKeys.MatchIds(puuid, start, count)}",
            TimeSpan.FromSeconds(cacheOptions.RecentMatchIdsTtlSeconds),
            "riot-match-ids",
            token => FetchMatchIdsAsync(puuid, start, count, token),
            cancellationToken).ConfigureAwait(false);
        return cached ?? [];
    }

    public async Task<IReadOnlyList<string>> GetMatchIdsBeforeAsync(
        string puuid, int count, long endTime, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(puuid);
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, 100);
        ArgumentOutOfRangeException.ThrowIfNegative(endTime);
        var cached = await responseCache.GetOrCreateAsync(
            $"{options.RegionalRouting}:{RiotCacheKeys.MatchIds(puuid, 0, count)}:before:{endTime}",
            TimeSpan.FromSeconds(cacheOptions.RecentMatchIdsTtlSeconds),
            "riot-match-ids",
            token => FetchMatchIdsAsync(puuid, 0, count, token, endTime), cancellationToken).ConfigureAwait(false);
        return cached ?? [];
    }

    private async Task<List<string>?> FetchMatchIdsAsync(
        string puuid,
        int start,
        int count,
        CancellationToken cancellationToken,
        long? endTime = null)
    {
        var path = $"lol/match/v5/matches/by-puuid/{Uri.EscapeDataString(puuid)}/ids?start={start}&count={count}";
        if (endTime.HasValue) path += $"&endTime={endTime.Value}";
        using var response = await SendGetAsync(path, "match_ids", cancellationToken).ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            throw new RiotApiException(response.StatusCode);
        }

        var matchIds = await response.Content.ReadFromJsonAsync<List<string>>(
            cancellationToken: cancellationToken).ConfigureAwait(false);
        if (matchIds?.Count > count) throw new RiotApiException(HttpStatusCode.BadGateway);
        return matchIds ?? [];
    }

    public Task<RiotMatchData?> GetMatchAsync(string riotMatchId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(riotMatchId);

        return responseCache.GetOrCreateAsync(
            $"{options.RegionalRouting}:{RiotCacheKeys.Match(riotMatchId)}",
            TimeSpan.FromSeconds(cacheOptions.MatchDetailsTtlSeconds),
            "riot-match-details",
            token => FetchMatchAsync(riotMatchId, token),
            cancellationToken);
    }

    private async Task<RiotMatchData?> FetchMatchAsync(string riotMatchId, CancellationToken cancellationToken)
    {

        var path = $"lol/match/v5/matches/{Uri.EscapeDataString(riotMatchId)}";
        using var response = await SendGetAsync(path, "match", cancellationToken).ConfigureAwait(false);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new RiotApiException(response.StatusCode);
        }

        var rawJson = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var started = Stopwatch.GetTimestamp();
        try
        {
            return ParseMatch(rawJson);
        }
        catch (JsonException)
        {
            throw new RiotApiException(HttpStatusCode.BadGateway);
        }
        finally
        {
            metrics.RecordStage("riot.parse", Stopwatch.GetElapsedTime(started));
        }
    }

    public async Task<RiotActiveGame?> GetActiveGameAsync(
        string puuid,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(puuid);

        // Spectator-V5 getCurrentGameInfoByPuuid takes encryptedPUUID despite the by-summoner path.
        // https://developer.riotgames.com/apis#spectator-v5/GET_getCurrentGameInfoByPuuid
        var activePath = $"lol/spectator/v5/active-games/by-summoner/{Uri.EscapeDataString(puuid)}";
        using var activeResponse = await SendGetAsync(
            activePath,
            "active_game",
            cancellationToken,
            options.GetPlatformBaseUri())
            .ConfigureAwait(false);
        if (activeResponse.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        if (!activeResponse.IsSuccessStatusCode)
        {
            throw new RiotApiException(activeResponse.StatusCode);
        }

        var payload = await activeResponse.Content.ReadFromJsonAsync<ActiveGameResponse>(
            cancellationToken: cancellationToken).ConfigureAwait(false);
        if (payload is null || payload.GameId <= 0 || payload.GameStartTime <= 0 || payload.Participants?.Count > 10)
        {
            throw new RiotApiException(HttpStatusCode.BadGateway);
        }

        var participants = await EnrichActiveGameParticipantsAsync(
                payload.Participants ?? [],
                cancellationToken)
            .ConfigureAwait(false);

        return new RiotActiveGame(
            payload.GameId,
            payload.GameQueueConfigId,
            DateTimeOffset.FromUnixTimeMilliseconds(payload.GameStartTime),
            Math.Max(0, payload.GameLength),
            participants);
    }

    private async Task<IReadOnlyList<RiotActiveGameParticipant>> EnrichActiveGameParticipantsAsync(
        IReadOnlyList<ActiveGameParticipantResponse> participants,
        CancellationToken cancellationToken)
    {
        var enriched = new List<RiotActiveGameParticipant>(participants.Count);
        foreach (var participant in participants)
        {
            var puuid = participant.Puuid;
            var gameName = participant.SummonerName;
            string? tagLine = null;
            var summonerId = participant.SummonerId;

            if (!string.IsNullOrWhiteSpace(summonerId))
            {
                var summonerPath = $"lol/summoner/v4/summoners/by-summoner/{Uri.EscapeDataString(summonerId)}";
                using var summonerResponse = await SendGetAsync(
                    summonerPath,
                    "active_game_participant",
                    cancellationToken,
                    options.GetPlatformBaseUri()).ConfigureAwait(false);
                if (summonerResponse.IsSuccessStatusCode)
                {
                    var summoner = await summonerResponse.Content.ReadFromJsonAsync<SummonerResponse>(
                        cancellationToken: cancellationToken).ConfigureAwait(false);
                    puuid ??= summoner?.Puuid;
                    gameName ??= summoner?.Name;
                }
            }

            if (!string.IsNullOrWhiteSpace(puuid))
            {
                var accountPath = $"riot/account/v1/accounts/by-puuid/{Uri.EscapeDataString(puuid)}";
                using var accountResponse = await SendGetAsync(
                    accountPath,
                    "active_game_participant_account",
                    cancellationToken).ConfigureAwait(false);
                if (accountResponse.IsSuccessStatusCode)
                {
                    var account = await accountResponse.Content.ReadFromJsonAsync<AccountResponse>(
                        cancellationToken: cancellationToken).ConfigureAwait(false);
                    gameName = account?.GameName ?? gameName;
                    tagLine = account?.TagLine;
                }
            }

            enriched.Add(new RiotActiveGameParticipant(
                puuid,
                gameName,
                tagLine,
                summonerId,
                participant.ChampionId,
                participant.TeamId));
        }

        return enriched;
    }

    private async Task<HttpResponseMessage> SendGetAsync(
        string path,
        string endpoint,
        CancellationToken cancellationToken,
        Uri? baseUri = null)
    {
        if (string.IsNullOrWhiteSpace(options.ApiKey))
        {
            throw new InvalidOperationException("RIOT_API_KEY must be configured at runtime before calling Riot.");
        }

        var uri = new Uri(baseUri ?? options.GetRegionalBaseUri(), path);
        try
        {
            for (var attempt = 0; ; attempt++)
            {
                HttpResponseMessage response;
                TimeSpan retryAfter = default;
                using (await rateLimiter.AcquireAsync(uri.Host, endpoint, cancellationToken).ConfigureAwait(false))
                {
                    using var request = new HttpRequestMessage(HttpMethod.Get, uri);
                    request.Headers.TryAddWithoutValidation("X-Riot-Token", options.ApiKey);
                    var started = Stopwatch.GetTimestamp();
                    try
                    {
                        response = await httpClient.SendAsync(request, endpoint == "match_timeline" ? HttpCompletionOption.ResponseHeadersRead : HttpCompletionOption.ResponseContentRead, cancellationToken).ConfigureAwait(false);
                    }
                    catch (Exception error) when (error is HttpRequestException or OperationCanceledException)
                    {
                        metrics.RecordRiotRequest(endpoint, 0);
                        throw;
                    }
                    finally
                    {
                        metrics.RecordStage("riot.http", Stopwatch.GetElapsedTime(started));
                    }
                    metrics.RecordRiotRequest(endpoint, (int)response.StatusCode);
                    try
                    {
                        rateLimiter.ObserveLimits(uri.Host, endpoint,
                            Header(response, "X-App-Rate-Limit"), Header(response, "X-App-Rate-Limit-Count"),
                            Header(response, "X-Method-Rate-Limit"), Header(response, "X-Method-Rate-Limit-Count"));
                        if (response.StatusCode == HttpStatusCode.TooManyRequests)
                        {
                            retryAfter = GetRetryDelay(response, attempt);
                            // Publish cooldown before releasing the concurrency permit.
                            rateLimiter.RegisterRetryAfter(retryAfter);
                        }
                    }
                    catch { response.Dispose(); throw; }
                }

                if (response.StatusCode != HttpStatusCode.TooManyRequests
                    || attempt >= options.MaxRetryAttempts || retryAfter > TimeSpan.FromSeconds(options.MaxRetryDelaySeconds)) return response;
                metrics.RecordRiotRetry();
                response.Dispose();
            }
        }
        catch (OperationCanceledException)
        {
            metrics.RecordRiotCancellation();
            throw;
        }
    }

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(',', values) : null;

    private TimeSpan GetRetryDelay(HttpResponseMessage response, int attempt)
    {
        var retryAfter = response.Headers.RetryAfter;
        if (retryAfter?.Delta is { } delta)
        {
            return delta > TimeSpan.Zero ? delta : TimeSpan.FromMilliseconds(options.BaseRetryDelayMilliseconds);
        }

        if (retryAfter?.Date is { } date)
        {
            var delay = date - timeProvider.GetUtcNow();
            return delay > TimeSpan.Zero ? delay : TimeSpan.FromMilliseconds(options.BaseRetryDelayMilliseconds);
        }

        var exponent = Math.Min(attempt, 30);
        var delayMilliseconds = options.BaseRetryDelayMilliseconds * Math.Pow(2, exponent);
        return TimeSpan.FromMilliseconds(Math.Min(
            delayMilliseconds,
            TimeSpan.FromSeconds(options.MaxRetryDelaySeconds).TotalMilliseconds));
    }

    private static RiotMatchData ParseMatch(string rawJson)
    {
        using var document = JsonDocument.Parse(rawJson);
        var root = document.RootElement;
        var metadata = GetRequiredObject(root, "metadata");
        var info = GetRequiredObject(root, "info");
        var riotMatchId = GetRequiredString(metadata, "matchId");
        var gameEndTimestamp = GetTimestamp(info, "gameEndTimestamp")
            ?? throw new JsonException("Match response does not represent a completed game.");
        var participants = GetRequiredArray(info, "participants")
            .EnumerateArray()
            .Select(ParseParticipant)
            .ToArray();

        if (participants.Length is 0 or > 10 || participants.Select(participant => participant.Puuid).Distinct(StringComparer.Ordinal).Count() != participants.Length)
        {
            throw new JsonException("Match response has invalid participants.");
        }

        return new RiotMatchData(
            riotMatchId,
            GetNullableInt(info, "queueId"),
            GetTimestamp(info, "gameCreation"),
            GetTimestamp(info, "gameStartTimestamp"),
            gameEndTimestamp,
            GetDurationSeconds(info),
            GetNullableString(info, "gameVersion"),
            rawJson,
            participants)
        {
            GameId = GetNullableLong(info, "gameId"),
            Teams = ParseTeams(info),
            GameMode = GetNullableString(info, "gameMode"),
            GameType = GetNullableString(info, "gameType"),
            MapId = GetNullableInt(info, "mapId")
        };
    }

    public Task<string?> GetMatchTimelineAsync(string riotMatchId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(riotMatchId);
        return responseCache.GetOrCreateAsync(
            $"{options.RegionalRouting}:{RiotCacheKeys.Timeline(riotMatchId)}",
            TimeSpan.FromSeconds(cacheOptions.MatchDetailsTtlSeconds), "riot-match-timeline",
            token => FetchMatchTimelineAsync(riotMatchId, token), cancellationToken);
    }

    private async Task<string?> FetchMatchTimelineAsync(string riotMatchId, CancellationToken cancellationToken)
    {
        var path = $"lol/match/v5/matches/{Uri.EscapeDataString(riotMatchId)}/timeline";
        using var response = await SendGetAsync(path, "match_timeline", cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        if (!response.IsSuccessStatusCode) throw new RiotApiException(response.StatusCode);
        // Timelines legitimately exceed the 1 MiB detail-response budget.
        // Bound the streamed body separately, including a body-read timeout.
        const int maxTimelineBytes = 8 * 1024 * 1024;
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budget.CancelAfter(TimeSpan.FromSeconds(options.RequestTimeoutSeconds));
        if (response.Content.Headers.ContentLength > maxTimelineBytes)
            throw new HttpRequestException("Riot timeline exceeds the configured size budget.");
        await using var stream = await response.Content.ReadAsStreamAsync(budget.Token).ConfigureAwait(false);
        using var body = new MemoryStream();
        var chunk = new byte[16384];
        int read;
        while ((read = await stream.ReadAsync(chunk, budget.Token).ConfigureAwait(false)) != 0)
        {
            if (body.Length + read > maxTimelineBytes)
                throw new HttpRequestException("Riot timeline exceeds the configured size budget.");
            body.Write(chunk, 0, read);
        }
        return System.Text.Encoding.UTF8.GetString(body.GetBuffer().AsSpan(0, (int)body.Length));
    }

    private static RiotMatchParticipantData ParseParticipant(JsonElement participant) => new(
        GetRequiredString(participant, "puuid"),
        GetNullableString(participant, "riotIdGameName"),
        GetNullableString(participant, "riotIdTagline"),
        GetRequiredInt(participant, "teamId"),
        GetRequiredInt(participant, "participantId"),
        GetRequiredInt(participant, "championId"),
        GetRequiredString(participant, "championName"),
        GetNullableString(participant, "teamPosition"),
        GetNullableString(participant, "individualPosition"),
        GetNullableInt(participant, "kills") ?? 0,
        GetNullableInt(participant, "deaths") ?? 0,
        GetNullableInt(participant, "assists") ?? 0,
        GetNullableBoolean(participant, "win") ?? false,
        GetNullableInt(participant, "goldEarned") ?? 0,
        GetNullableInt(participant, "totalDamageDealtToChampions") ?? 0,
        GetNullableInt(participant, "visionScore") ?? 0,
        (GetNullableInt(participant, "totalMinionsKilled") + GetNullableInt(participant, "neutralMinionsKilled")) ?? 0,
        GetNullableInt(participant, "summoner1Id"),
        GetNullableInt(participant, "summoner2Id"),
        ParsePerks(participant),
        ParseItems(participant),
        GetNullableInt(participant, "roleBoundItem") is { } roleBoundItem and >= 0 and <= 99999 ? roleBoundItem : null)
    {
        ProfileIconId = GetNullableInt(participant, "profileIcon"),
        Lane = GetNullableString(participant, "lane"),
        OriginalRole = GetNullableString(participant, "role"),
        Performance = ParsePerformance(participant)
    };


    private static RiotParticipantPerformance ParsePerformance(JsonElement participant) => new()
    {
        Kills = GetNullableInt(participant, "kills"),
        Deaths = GetNullableInt(participant, "deaths"),
        Assists = GetNullableInt(participant, "assists"),
        Win = GetNullableBoolean(participant, "win"),
        GoldEarned = GetNullableInt(participant, "goldEarned"),
        TotalDamageDealtToChampions = GetNullableInt(participant, "totalDamageDealtToChampions"),
        VisionScore = GetNullableInt(participant, "visionScore"),
        Cs = GetNullableInt(participant, "totalMinionsKilled") + GetNullableInt(participant, "neutralMinionsKilled"),
        ChampionLevel = GetNullableInt(participant, "champLevel"),
        GoldSpent = GetNullableInt(participant, "goldSpent"),
        TotalMinionsKilled = GetNullableInt(participant, "totalMinionsKilled"),
        NeutralMinionsKilled = GetNullableInt(participant, "neutralMinionsKilled"),
        TotalDamageDealt = GetNullableInt(participant, "totalDamageDealt"),
        PhysicalDamageDealt = GetNullableInt(participant, "physicalDamageDealt"),
        MagicDamageDealt = GetNullableInt(participant, "magicDamageDealt"),
        TrueDamageDealt = GetNullableInt(participant, "trueDamageDealt"),
        PhysicalDamageDealtToChampions = GetNullableInt(participant, "physicalDamageDealtToChampions"),
        MagicDamageDealtToChampions = GetNullableInt(participant, "magicDamageDealtToChampions"),
        TrueDamageDealtToChampions = GetNullableInt(participant, "trueDamageDealtToChampions"),
        TotalDamageTaken = GetNullableInt(participant, "totalDamageTaken"),
        PhysicalDamageTaken = GetNullableInt(participant, "physicalDamageTaken"),
        MagicDamageTaken = GetNullableInt(participant, "magicDamageTaken"),
        TrueDamageTaken = GetNullableInt(participant, "trueDamageTaken"),
        TotalHeal = GetNullableInt(participant, "totalHeal"),
        TotalHealsOnTeammates = GetNullableInt(participant, "totalHealsOnTeammates"),
        TotalDamageShieldedOnTeammates = GetNullableInt(participant, "totalDamageShieldedOnTeammates"),
        DamageSelfMitigated = GetNullableInt(participant, "damageSelfMitigated"),
        WardsPlaced = GetNullableInt(participant, "wardsPlaced"),
        WardsKilled = GetNullableInt(participant, "wardsKilled"),
        VisionWardsBoughtInGame = GetNullableInt(participant, "visionWardsBoughtInGame"),
        TotalTimeCrowdControlDealt = GetNullableInt(participant, "totalTimeCrowdControlDealt"),
        TimeCcIngOthers = GetNullableInt(participant, "timeCCingOthers"),
        DamageDealtToObjectives = GetNullableInt(participant, "damageDealtToObjectives"),
        DamageDealtToBuildings = GetNullableInt(participant, "damageDealtToBuildings"),
        DamageDealtToTurrets = GetNullableInt(participant, "damageDealtToTurrets"),
        TurretKills = GetNullableInt(participant, "turretKills"),
        InhibitorKills = GetNullableInt(participant, "inhibitorKills"),
        DragonKills = GetNullableInt(participant, "dragonKills"),
        BaronKills = GetNullableInt(participant, "baronKills"),
        FirstBloodKill = GetNullableBoolean(participant, "firstBloodKill"),
        FirstBloodAssist = GetNullableBoolean(participant, "firstBloodAssist"),
        Challenges = ParseChallenges(participant)
    };

    private static Dictionary<string, double> ParseChallenges(JsonElement participant)
    {
        // This explicit gameplay allowlist deliberately excludes unknown fields,
        // player identifiers and arbitrary objects from Riot's evolving payload.
        string[] reviewed = ["killParticipation", "damagePerMinute", "goldPerMinute", "visionScorePerMinute",
            "teamDamagePercentage", "damageTakenOnTeamPercentage", "enemyJungleMonsterKills",
            "jungleCsBefore10Minutes", "laneMinionsFirst10Minutes", "maxCsAdvantageOnLaneOpponent",
            "maxLevelLeadLaneOpponent", "soloKills", "turretTakedowns", "inhibitorTakedowns",
            "dragonTakedowns", "baronTakedowns", "riftHeraldTakedowns", "controlWardsPlaced"];
        var result = new Dictionary<string, double>(StringComparer.Ordinal);
        if (!participant.TryGetProperty("challenges", out var challenges) || challenges.ValueKind != JsonValueKind.Object) return result;
        foreach (var field in reviewed)
            if (challenges.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.Number
                && value.TryGetDouble(out var number) && double.IsFinite(number)) result[field] = number;
        return result;
    }

    private static List<RiotMatchTeamData> ParseTeams(JsonElement info)
    {
        if (!info.TryGetProperty("teams", out var teams) || teams.ValueKind != JsonValueKind.Array) return [];
        var result = new List<RiotMatchTeamData>();
        foreach (var team in teams.EnumerateArray())
        {
            if (team.ValueKind != JsonValueKind.Object) continue;
            if (GetNullableInt(team, "teamId") is not { } teamId) continue;
            var objectives = new Dictionary<string, RiotObjectiveData>(StringComparer.Ordinal);
            if (team.TryGetProperty("objectives", out var source) && source.ValueKind == JsonValueKind.Object)
                foreach (var name in new[] { "baron", "champion", "dragon", "horde", "inhibitor", "riftHerald", "tower" })
                    if (source.TryGetProperty(name, out var objective) && objective.ValueKind == JsonValueKind.Object)
                        objectives[name] = new RiotObjectiveData(GetNullableInt(objective, "kills"), GetNullableBoolean(objective, "first"));
            result.Add(new RiotMatchTeamData(teamId, GetNullableBoolean(team, "win"), objectives));
        }
        return result;
    }

    private static long? GetNullableLong(JsonElement source, string name) =>
        source.ValueKind == JsonValueKind.Object && source.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number) ? number : null;

    private static bool? GetNullableBoolean(JsonElement source, string name) =>
        source.ValueKind == JsonValueKind.Object && source.TryGetProperty(name, out var value)
        && value.ValueKind is JsonValueKind.True or JsonValueKind.False ? value.GetBoolean() : null;

    private static RiotPerksData? ParsePerks(JsonElement participant)
    {
        if (!participant.TryGetProperty("perks", out var perks) || perks.ValueKind != JsonValueKind.Object)
            return null;

        var styles = perks.TryGetProperty("styles", out var styleArray) && styleArray.ValueKind == JsonValueKind.Array
            ? styleArray.EnumerateArray().ToArray()
            : [];
        var selections = new List<RiotPerkSelection>();
        foreach (var style in styles)
        {
            var description = GetNullableString(style, "description");
            if (!style.TryGetProperty("selections", out var selected) || selected.ValueKind != JsonValueKind.Array)
                continue;
            foreach (var selection in selected.EnumerateArray())
            {
                var perk = GetNullableInt(selection, "perk");
                if (perk.HasValue)
                    selections.Add(new RiotPerkSelection(description ?? "unknown", perk.Value,
                        GetNullableInt(selection, "var1"), GetNullableInt(selection, "var2"),
                        GetNullableInt(selection, "var3")));
            }
        }

        var statPerks = perks.TryGetProperty("statPerks", out var stats) && stats.ValueKind == JsonValueKind.Object ? stats : default;
        return new RiotPerksData(
            styles.Length > 0 ? GetNullableInt(styles[0], "style")?.ToString(System.Globalization.CultureInfo.InvariantCulture) : null,
            styles.Length > 1 ? GetNullableInt(styles[1], "style")?.ToString(System.Globalization.CultureInfo.InvariantCulture) : null,
            selections,
            GetNullableInt(statPerks, "offense"), GetNullableInt(statPerks, "flex"), GetNullableInt(statPerks, "defense"));
    }

    private static int?[]? ParseItems(JsonElement participant)
    {
        var names = new[] { "item0", "item1", "item2", "item3", "item4", "item5", "item6" };
        if (!names.Any(name => participant.TryGetProperty(name, out _))) return null;
        return names.Select(name => GetNullableInt(participant, name)).ToArray();
    }

    private static JsonElement GetRequiredObject(JsonElement source, string propertyName) =>
        source.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.Object
            ? property
            : throw new JsonException($"Missing object property: {propertyName}.");

    private static JsonElement GetRequiredArray(JsonElement source, string propertyName) =>
        source.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.Array
            ? property
            : throw new JsonException($"Missing array property: {propertyName}.");

    private static string GetRequiredString(JsonElement source, string propertyName) =>
        GetNullableString(source, propertyName) is { Length: > 0 } value
            ? value
            : throw new JsonException($"Missing string property: {propertyName}.");

    private static string? GetNullableString(JsonElement source, string propertyName) =>
        source.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;

    private static int GetRequiredInt(JsonElement source, string propertyName) =>
        GetNullableInt(source, propertyName)
        ?? throw new JsonException($"Missing integer property: {propertyName}.");

    private static int? GetNullableInt(JsonElement source, string propertyName)
    {
        if (source.ValueKind != JsonValueKind.Object || !source.TryGetProperty(propertyName, out var property) || property.ValueKind != JsonValueKind.Number)
        {
            return null;
        }

        return property.TryGetInt32(out var integer) ? integer : null;
    }

    private static int? GetDurationSeconds(JsonElement source)
    {
        var duration = GetNullableInt(source, "gameDuration");
        if (duration.HasValue)
        {
            return duration;
        }

        return source.TryGetProperty("gameDuration", out var property)
            && property.ValueKind == JsonValueKind.Number
            && property.TryGetDouble(out var fractionalDuration)
            && fractionalDuration >= 0
            && fractionalDuration <= int.MaxValue
                ? (int)Math.Round(fractionalDuration, MidpointRounding.AwayFromZero)
                : null;
    }

    private static DateTimeOffset? GetTimestamp(JsonElement source, string propertyName) =>
        source.TryGetProperty(propertyName, out var property)
        && property.ValueKind == JsonValueKind.Number
        && property.TryGetInt64(out var timestamp)
        && timestamp > 0
            ? DateTimeOffset.FromUnixTimeMilliseconds(timestamp)
            : null;

    private sealed record AccountResponse(
        [property: JsonPropertyName("puuid")] string? Puuid,
        [property: JsonPropertyName("gameName")] string? GameName,
        [property: JsonPropertyName("tagLine")] string? TagLine);

    private sealed record SummonerResponse(
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("puuid")] string? Puuid,
        [property: JsonPropertyName("name")] string? Name);

    private sealed record ActiveGameResponse(
        [property: JsonPropertyName("gameId")] long GameId,
        [property: JsonPropertyName("gameStartTime")] long GameStartTime,
        [property: JsonPropertyName("gameLength")] int GameLength,
        [property: JsonPropertyName("gameQueueConfigId")] int GameQueueConfigId,
        [property: JsonPropertyName("participants")] IReadOnlyList<ActiveGameParticipantResponse>? Participants);

    private sealed record ActiveGameParticipantResponse(
        [property: JsonPropertyName("puuid")] string? Puuid,
        [property: JsonPropertyName("summonerName")] string? SummonerName,
        [property: JsonPropertyName("summonerId")] string? SummonerId,
        [property: JsonPropertyName("championId")] int ChampionId,
        [property: JsonPropertyName("teamId")] int TeamId);
}
