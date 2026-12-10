using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using LolAnalyzer.Application.Builds;

namespace LolAnalyzer.Infrastructure.Builds;

public interface IDynamoDbStore
{
    Task<PutItemResponse> PutItemAsync(PutItemRequest request, CancellationToken cancellationToken);
    Task<QueryResponse> QueryAsync(QueryRequest request, CancellationToken cancellationToken);
    Task<TransactWriteItemsResponse> TransactWriteItemsAsync(TransactWriteItemsRequest request, CancellationToken cancellationToken) =>
        throw new NotSupportedException("This store does not implement transactions.");
    Task<DeleteItemResponse> DeleteItemAsync(DeleteItemRequest request, CancellationToken cancellationToken) =>
        throw new NotSupportedException("This store does not implement deletion.");
}

public sealed class AmazonDynamoDbStore(IAmazonDynamoDB client) : IDynamoDbStore
{
    public Task<PutItemResponse> PutItemAsync(PutItemRequest request, CancellationToken cancellationToken) => client.PutItemAsync(request, cancellationToken);
    public Task<QueryResponse> QueryAsync(QueryRequest request, CancellationToken cancellationToken) => client.QueryAsync(request, cancellationToken);
    public Task<TransactWriteItemsResponse> TransactWriteItemsAsync(TransactWriteItemsRequest request, CancellationToken cancellationToken) => client.TransactWriteItemsAsync(request, cancellationToken);
    public Task<DeleteItemResponse> DeleteItemAsync(DeleteItemRequest request, CancellationToken cancellationToken) => client.DeleteItemAsync(request, cancellationToken);
}

public sealed class DynamoDbBuildRepositoryOptions
{
    public const string SectionName = "BuildIntelligence:DynamoDb";
    public string TableName { get; set; } = "improved-train-builds-dev";
    public bool Enabled { get; set; }
    public int? RetentionDays { get; set; }
    public bool DailyQuotaEnabled { get; set; }
    public int DailyNewMatchLimit { get; set; } = 100;
    public string DailyQuotaNamespace { get; set; } = "capture";
    public bool EnablePuuidIndex { get; set; }
    public TimeProvider Clock { get; set; } = TimeProvider.System;
    public int MaxAttempts { get; set; } = 4;
    public int MinimumWriteIntervalMilliseconds { get; set; }
    public int BaseDelayMilliseconds { get; set; } = 50;
    public int MaxDelayMilliseconds { get; set; } = 2000;
    public int MaxItemBytes { get; set; } = 350 * 1024;
    public Func<double> RandomSample { get; set; } = Random.Shared.NextDouble;
    public Func<TimeSpan, CancellationToken, Task> DelayAsync { get; set; } = static (delay, token) => Task.Delay(delay, token);
    public Action<DynamoDbTelemetry>? Observer { get; set; }
}

public sealed record DynamoDbTelemetry(string Operation, string Outcome, int Attempts, int ItemCount, double? ReadUnits = null, double? WriteUnits = null);

public sealed record DynamoDbBuildQueryPage(IReadOnlyList<DynamoDbBuildQueryItem> Items, string? NextCursor);

public sealed record DynamoDbBuildQueryItem(
    string MatchId,
    string? Patch,
    int ChampionId,
    string? Role,
    int? QueueId,
    bool Win,
    long GameEndTimestamp,
    string? PuuidHash,
    string? GameVersion,
    IReadOnlyList<int?> FinalItemIds,
    RuneSnapshot? Runes,
    int? SummonerSpell1Id,
    int? SummonerSpell2Id,
    IReadOnlyList<string> PurchaseSequence,
    bool TimelineComplete);

public sealed class DynamoDbItemTooLargeException(string message) : InvalidOperationException(message);

public sealed partial class DynamoDbBuildRepository(IDynamoDbStore store, DynamoDbBuildRepositoryOptions options) : IBuildSnapshotRepository
{
    private const int DynamoDbHardItemLimitBytes = 400 * 1024;

    public async Task<BuildPersistenceResult> SaveAsync(MatchBuildSnapshot snapshot, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (!options.Enabled) return new BuildPersistenceResult(0, 0);
        ValidateOptions();
        if (snapshot.Participants.Count > 10) throw new ArgumentException("A Match-V5 snapshot cannot contain more than ten participants.", nameof(snapshot));

        if (options.EnablePuuidIndex) await RegisterParticipantsAsync(snapshot, cancellationToken).ConfigureAwait(false);
        var written = 0;
        var alreadyPresent = 0;
        var failed = 0;
        var detailWriteFailed = false;
        var timelineWriteFailed = false;
        var failedRecords = new List<string>();
        var requests = BuildRequests(snapshot).OrderBy(request => request.Item["entity"].S switch
        {
            "timeline" or "supplemental" or "frame" => 0,
            "participant" => 1,
            _ => 2
        }).ToArray();
        for (var index = 0; index < requests.Length; index++)
        {
            try
            {
                if (requests[index].Item["entity"].S == "match")
                {
                    requests[index].Item["detailComplete"] = B(snapshot.IsDetailComplete && !detailWriteFailed);
                    requests[index].Item["recordComplete"] = B(snapshot.IsDetailComplete && !detailWriteFailed);
                    requests[index].Item["timelineComplete"] = B(snapshot.IsTimelineComplete && !timelineWriteFailed);
                }
                else if (requests[index].Item["entity"].S == "participant")
                {
                    requests[index].Item["detailComplete"] = B(snapshot.IsDetailComplete && !detailWriteFailed);
                    requests[index].Item["recordComplete"] = B(snapshot.IsDetailComplete && !detailWriteFailed);
                    requests[index].Item["timelineComplete"] = B(snapshot.IsTimelineComplete && !timelineWriteFailed);
                }
                if (options.MinimumWriteIntervalMilliseconds > 0)
                    await options.DelayAsync(TimeSpan.FromMilliseconds(options.MinimumWriteIntervalMilliseconds), cancellationToken).ConfigureAwait(false);
                if (options.EnablePuuidIndex)
                    await WriteProtectedAsync(snapshot.MatchId, requests[index], cancellationToken).ConfigureAwait(false);
                else
                    await ExecuteWithRetryAsync(() => store.PutItemAsync(requests[index], cancellationToken), "PutItem", cancellationToken).ConfigureAwait(false);
                written++;
            }
            catch (ConditionalCheckFailedException)
            {
                alreadyPresent++;
            }
            catch (TransactionCanceledException error) when (error.CancellationReasons?.LastOrDefault()?.Code == "ConditionalCheckFailed"
                && error.CancellationReasons.FirstOrDefault()?.Code != "ConditionalCheckFailed")
            {
                alreadyPresent++;
            }
            catch (TransactionCanceledException error) when (error.CancellationReasons?.FirstOrDefault()?.Code == "ConditionalCheckFailed")
            {
                throw new BuildParticipantSuppressedException();
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                failed++;
                if (requests[index].Item["entity"].S == "participant") detailWriteFailed = true;
                if (requests[index].Item["entity"].S is "timeline" or "supplemental" or "frame") timelineWriteFailed = true;
                failedRecords.Add($"record-{index}");

            }
        }

        var result = new BuildPersistenceResult(written, alreadyPresent, failed, failedRecords);
        options.Observer?.Invoke(new DynamoDbTelemetry("SaveSnapshot", result.IsPartial ? "partial" : "ok", 1, requests.Length));
        return result;
    }

    public async Task<BuildCompletionStatus?> GetCompletionStatusAsync(string platformRegion, string matchId, CancellationToken cancellationToken)
    {
        if (!options.Enabled) return null;
        ValidateOptions();
        var response = await ExecuteWithRetryAsync(() => store.QueryAsync(new QueryRequest
        {
            TableName = options.TableName,
            KeyConditionExpression = "pk = :pk AND sk = :sk",
            ExpressionAttributeValues = new Dictionary<string, AttributeValue>
            {
                [":pk"] = S($"MATCH#{matchId}"),
                [":sk"] = S("META#" + MatchBuildNormalizer.SchemaVersion)
            },
            Limit = 1,
            ConsistentRead = true,
            ReturnConsumedCapacity = ReturnConsumedCapacity.INDEXES
        }, cancellationToken), "GetCompletionStatus", cancellationToken).ConfigureAwait(false);
        if (response.Items.Count == 0) return null;
        var item = response.Items[0];
        if (item.TryGetValue("expiresAt", out var expiry) && long.TryParse(expiry.N, out var expiresAt)
            && expiresAt <= options.Clock.GetUtcNow().ToUnixTimeSeconds()) return null;
        return new BuildCompletionStatus(GetBool(item, "detailComplete"), GetBool(item, "timelineComplete"));
    }

    public async Task<MatchBuildSnapshot?> GetSnapshotAsync(string platformRegion, string matchId, CancellationToken cancellationToken)
    {
        if (!options.Enabled) return null;
        ValidateOptions();
        var key = $"MATCH#{matchId}";
        var rows = new List<Dictionary<string, AttributeValue>>();
        Dictionary<string, AttributeValue>? cursor = null;
        do
        {
            var response = await ExecuteWithRetryAsync(() => store.QueryAsync(new QueryRequest
            {
                TableName = options.TableName,
                KeyConditionExpression = "pk = :pk",
                ExpressionAttributeValues = new Dictionary<string, AttributeValue> { [":pk"] = S(key) },
                ExclusiveStartKey = cursor,
                ConsistentRead = true,
                ReturnConsumedCapacity = ReturnConsumedCapacity.INDEXES
            }, cancellationToken), "GetSnapshot", cancellationToken).ConfigureAwait(false);
            rows.AddRange(response.Items);
            cursor = response.LastEvaluatedKey;
        } while (cursor is { Count: > 0 });
        var now = options.Clock.GetUtcNow().ToUnixTimeSeconds();
        rows.RemoveAll(row => row.TryGetValue("expiresAt", out var expiry)
            && long.TryParse(expiry.N, NumberStyles.Integer, CultureInfo.InvariantCulture, out var expiresAt) && expiresAt <= now);

        var meta = rows.FirstOrDefault(row => GetString(row, "entity") == "match");
        if (meta is null || !GetBool(meta, "detailComplete")) return null;
        var participants = rows.Where(row => GetString(row, "entity") == "participant").Select(MapParticipant).ToArray();
        if (participants.Length != 10 || participants.Select(item => item.Puuid).Distinct(StringComparer.Ordinal).Count() != 10) return null;
        var timeline = rows.Where(row => GetString(row, "entity") == "timeline").Select(row => new PurchaseTimelineEvent(
            GetLong(row, "timestamp"), GetInt(row, "participantId"), GetString(row, "eventType") ?? "UNKNOWN",
            GetNullableInt(row, "itemId"), GetNullableInt(row, "beforeItemId"), !GetBool(row, "recordComplete"),
            GetNullableInt(row, "afterItemId"), GetLongOrDefault(row, "sourceOrder"))).OrderBy(item => item.TimestampMilliseconds).ThenBy(item => item.SourceOrder).ToArray();
        return ReadAdditionalRows(ReadMetaExtras(new MatchBuildSnapshot(GetString(meta, "schemaVersion") ?? MatchBuildNormalizer.SchemaVersion,
            GetString(meta, "matchId") ?? matchId, GetString(meta, "region") ?? platformRegion,
            GetString(meta, "gameVersion"), GetString(meta, "patch"), GetString(meta, "dataVersion"),
            GetNullableInt(meta, "queueId"), DateTimeOffset.FromUnixTimeMilliseconds(GetLong(meta, "gameEndTimestamp")),
            GetNullableInt(meta, "gameDurationSeconds"), participants, timeline, GetBool(meta, "timelineComplete"))
        {
            IsDetailComplete = true,
            GameCreation = GetDateTime(meta, "gameCreation"),
            GameStartTimestamp = GetDateTime(meta, "gameStartTimestamp"),
            GameMode = GetString(meta, "gameMode"),
            GameType = GetString(meta, "gameType"),
            MapId = GetNullableInt(meta, "mapId")
        }, meta), rows);
    }

    public async Task<DynamoDbBuildQueryPage> QueryByDimensionAsync(string patch, int championId, string role, int queueId, int pageSize, string? cursor, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(patch);
        ArgumentException.ThrowIfNullOrWhiteSpace(role);
        if (pageSize is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(pageSize));
        if (!options.Enabled) return new DynamoDbBuildQueryPage([], null);
        ValidateOptions();

        var request = new QueryRequest
        {
            TableName = options.TableName,
            IndexName = "by-build-dimension",
            KeyConditionExpression = "gsi1pk = :dimension",
            ExpressionAttributeValues = new Dictionary<string, AttributeValue>
            {
                [":now"] = N(options.Clock.GetUtcNow().ToUnixTimeSeconds()),
                [":dimension"] = S($"BUILD#{patch}#{championId}#{role.Trim().ToUpperInvariant()}#{queueId.ToString(CultureInfo.InvariantCulture)}")
            },
            FilterExpression = "attribute_not_exists(expiresAt) OR expiresAt > :now",
            Limit = pageSize,
            ExclusiveStartKey = DecodeCursor(cursor),
            ReturnConsumedCapacity = ReturnConsumedCapacity.INDEXES
        };
        var response = await ExecuteWithRetryAsync(() => store.QueryAsync(request, cancellationToken), "Query", cancellationToken).ConfigureAwait(false);
        var items = response.Items.Where(item => !item.TryGetValue("expiresAt", out var expiry)
            || long.Parse(expiry.N, CultureInfo.InvariantCulture) > options.Clock.GetUtcNow().ToUnixTimeSeconds()).Where(item => item.TryGetValue("win", out var outcome)
                && outcome.NULL != true && outcome.BOOL.HasValue).Select(MapQueryItem).ToArray();
        var nextCursor = EncodeCursor(response.LastEvaluatedKey);
        options.Observer?.Invoke(new DynamoDbTelemetry("Query", "ok", 1, items.Length));
        return new DynamoDbBuildQueryPage(items, nextCursor);
    }

    private IEnumerable<PutItemRequest> BuildRequests(MatchBuildSnapshot snapshot)
    {
        var expiresAt = options.RetentionDays is { } days ? snapshot.GameEndTimestamp.AddDays(days).ToUnixTimeSeconds() : (long?)null;
        var matchKey = $"MATCH#{snapshot.MatchId}";
        foreach (var participant in snapshot.Participants)
        {
            var item = new Dictionary<string, AttributeValue>
            {
                ["pk"] = S(matchKey),
                ["sk"] = S($"PARTICIPANT#{participant.Puuid}#{snapshot.SchemaVersion}"),
                ["entity"] = S("participant"),
                ["puuid"] = S(participant.Puuid),
                ["matchId"] = S(snapshot.MatchId),
                ["schemaVersion"] = S(snapshot.SchemaVersion),
                ["championId"] = N(participant.ChampionId),
                ["gameVersion"] = Optional(snapshot.GameVersion),
                ["patch"] = Optional(snapshot.Patch),
                ["queueId"] = Optional(snapshot.QueueId),
                ["gameEndTimestamp"] = N(snapshot.GameEndTimestamp.ToUnixTimeMilliseconds()),
                ["participantId"] = N(participant.ParticipantId),
                ["teamId"] = N(participant.TeamId),
                ["championName"] = Optional(participant.ChampionName),
                ["gameName"] = Optional(participant.GameName),
                ["tagLine"] = Optional(participant.TagLine),
                ["profileIconId"] = Optional(participant.ProfileIconId),
                ["role"] = Optional(participant.Role),
                ["roleSource"] = S(participant.RoleSource),
                ["win"] = B(participant.Win),
                ["kills"] = N(participant.Kills),
                ["deaths"] = N(participant.Deaths),
                ["assists"] = N(participant.Assists),
                ["cs"] = N(participant.Cs),
                ["goldEarned"] = N(participant.GoldEarned),
                ["totalDamageDealtToChampions"] = N(participant.TotalDamageDealtToChampions),
                ["visionScore"] = N(participant.VisionScore),
                ["roleBoundItemId"] = Optional(participant.RoleBoundItemId),
                ["teammates"] = L(participant.TeammatePuuids.Select(S).ToArray()),
                ["opponents"] = L(participant.OpponentPuuids.Select(S).ToArray()),
                ["laneOpponent"] = Optional(participant.LaneOpponentPuuid),
                ["teamPosition"] = Optional(participant.TeamPosition),
                ["individualPosition"] = Optional(participant.IndividualPosition),
                ["summonerSpell1Id"] = Optional(participant.SummonerSpell1Id),
                ["summonerSpell2Id"] = Optional(participant.SummonerSpell2Id),
                ["recordComplete"] = B(snapshot.IsDetailComplete),
                ["detailComplete"] = B(snapshot.IsDetailComplete),
                ["timelineComplete"] = B(snapshot.IsTimelineComplete),
                ["gsi1pk"] = Optional(snapshot.Patch is null ? null : $"BUILD#{snapshot.Patch}#{participant.ChampionId}#{participant.Role ?? "UNKNOWN"}#{snapshot.QueueId?.ToString(CultureInfo.InvariantCulture) ?? "UNKNOWN"}"),
                ["gsi1sk"] = S($"{snapshot.GameEndTimestamp.ToUnixTimeMilliseconds()}#{snapshot.MatchId}#{participant.Puuid}")
            };
            if (participant.ItemIds is not null) item["items"] = L(participant.ItemIds.Select(Optional).ToArray());
            if (participant.Runes is not null) item["runes"] = M(new Dictionary<string, AttributeValue>
            {
                ["primaryStyle"] = Optional(participant.Runes.PrimaryStyle),
                ["secondaryStyle"] = Optional(participant.Runes.SecondaryStyle),
                ["selections"] = L(participant.Runes.Selections.Select(N).ToArray()),
                ["statShards"] = L(participant.Runes.StatShards.Select(Optional).ToArray())
            });
            var participantEvents = snapshot.Timeline.Where(timelineEvent => timelineEvent.ParticipantId == participant.ParticipantId).ToArray();
            var purchaseSequence = TimelinePurchaseProcessor.Reconstruct(snapshot.Patch, participantEvents, snapshot.IsTimelineComplete);
            if (purchaseSequence.Steps.Count > 0)
                item["purchaseSequence"] = L(purchaseSequence.Steps.Select(step => S($"{step.EffectiveOrder}:{step.TimestampMilliseconds}:{step.Action}:{step.ItemId?.ToString(CultureInfo.InvariantCulture) ?? "?"}")).ToArray());
            EnrichParticipant(item, participant);
            yield return PutWithExpiry(item, expiresAt);
        }

        foreach (var timelineEvent in snapshot.Timeline)
        {
            yield return PutWithExpiry(new Dictionary<string, AttributeValue>
            {
                ["pk"] = S(matchKey),
                ["sk"] = S($"TIMELINE#{timelineEvent.TimestampMilliseconds:D13}#{timelineEvent.SourceOrder:D8}"),
                ["entity"] = S("timeline"),
                ["schemaVersion"] = S(snapshot.SchemaVersion),
                ["participantId"] = N(timelineEvent.ParticipantId),
                ["eventType"] = S(timelineEvent.EventType),
                ["timestamp"] = N(timelineEvent.TimestampMilliseconds),
                ["itemId"] = Optional(timelineEvent.ItemId),
                ["beforeItemId"] = Optional(timelineEvent.BeforeItemId),
                ["afterItemId"] = Optional(timelineEvent.AfterItemId),
                ["sourceOrder"] = N(timelineEvent.SourceOrder),
                ["recordComplete"] = B(snapshot.IsTimelineComplete && !timelineEvent.IsPartial)
            }, expiresAt);
        }

        foreach (var additional in BuildAdditionalRequests(snapshot)) yield return additional;

        var meta = new Dictionary<string, AttributeValue>
        {
            ["pk"] = S(matchKey),
            ["sk"] = S("META#" + snapshot.SchemaVersion),
            ["entity"] = S("match"),
            ["matchId"] = S(snapshot.MatchId),
            ["region"] = S(snapshot.PlatformRegion),
            ["schemaVersion"] = S(snapshot.SchemaVersion),
            ["gameVersion"] = Optional(snapshot.GameVersion),
            ["patch"] = Optional(snapshot.Patch),
            ["dataVersion"] = Optional(snapshot.DataVersion),
            ["queueId"] = Optional(snapshot.QueueId),
            ["gameEndTimestamp"] = N(snapshot.GameEndTimestamp.ToUnixTimeMilliseconds()),
            ["gameDurationSeconds"] = Optional(snapshot.DurationSeconds),
            ["gameCreation"] = Optional(snapshot.GameCreation?.ToUnixTimeMilliseconds()),
            ["gameStartTimestamp"] = Optional(snapshot.GameStartTimestamp?.ToUnixTimeMilliseconds()),
            ["gameMode"] = Optional(snapshot.GameMode),
            ["gameType"] = Optional(snapshot.GameType),
            ["mapId"] = Optional(snapshot.MapId),
            ["detailComplete"] = B(snapshot.IsDetailComplete),
            ["timelineComplete"] = B(snapshot.IsTimelineComplete),
            ["recordComplete"] = B(snapshot.IsDetailComplete)
        };
        EnrichMeta(meta, snapshot);
        yield return PutWithExpiry(meta, expiresAt);
    }

    private PutItemRequest PutWithExpiry(Dictionary<string, AttributeValue> item, long? expiresAt)
    {
        if (expiresAt.HasValue) item["expiresAt"] = N(expiresAt.Value);
        return Put(item);
    }

    private PutItemRequest Put(Dictionary<string, AttributeValue> item)
    {
        var size = JsonSerializer.SerializeToUtf8Bytes(item).Length;
        if (size > Math.Min(options.MaxItemBytes, DynamoDbHardItemLimitBytes)) throw new DynamoDbItemTooLargeException($"DynamoDB item exceeds the configured {options.MaxItemBytes} byte safety limit.");
        var entity = item["entity"].S;
        var condition = entity is "timeline" or "supplemental" or "frame"
            ? "attribute_not_exists(pk) OR recordComplete = :incomplete"
            : "attribute_not_exists(pk) OR attribute_not_exists(detailComplete) OR attribute_not_exists(timelineComplete) OR detailComplete = :incomplete OR timelineComplete = :timelineIncomplete";
        return new PutItemRequest
        {
            TableName = options.TableName,
            Item = item,
            ReturnConsumedCapacity = ReturnConsumedCapacity.INDEXES,
            ConditionExpression = condition,
            ExpressionAttributeValues = entity is "timeline" or "supplemental" or "frame"
                ? new Dictionary<string, AttributeValue> { [":incomplete"] = B(false) }
                : new Dictionary<string, AttributeValue> { [":incomplete"] = B(false), [":timelineIncomplete"] = B(false) }
        };
    }

    private async Task<T> ExecuteWithRetryAsync<T>(Func<Task<T>> operation, string name, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var response = await operation().ConfigureAwait(false);
                List<ConsumedCapacity> capacities = response switch
                {
                    PutItemResponse put when put.ConsumedCapacity is not null => [put.ConsumedCapacity],
                    QueryResponse query when query.ConsumedCapacity is not null => [query.ConsumedCapacity],
                    DeleteItemResponse delete when delete.ConsumedCapacity is not null => [delete.ConsumedCapacity],
                    TransactWriteItemsResponse transaction when transaction.ConsumedCapacity is not null => transaction.ConsumedCapacity,
                    _ => []
                };
                var readUnits = SumKnownCapacity(capacities.Select(capacity => capacity.ReadCapacityUnits
                    ?? (response is QueryResponse ? capacity.CapacityUnits : null)));
                var writeUnits = SumKnownCapacity(capacities.Select(capacity => capacity.WriteCapacityUnits
                    ?? (response is PutItemResponse or DeleteItemResponse ? capacity.CapacityUnits : null)));
                options.Observer?.Invoke(new DynamoDbTelemetry(name, "ok", attempt, 1, readUnits, writeUnits));
                return response;
            }
            catch (AmazonDynamoDBException error) when (IsRetryable(error) && attempt < options.MaxAttempts)
            {
                options.Observer?.Invoke(new DynamoDbTelemetry(name, "retry", attempt, 0));
                var exponential = Math.Min(options.MaxDelayMilliseconds, options.BaseDelayMilliseconds * Math.Pow(2, attempt - 1));
                var jitter = 1 + ((options.RandomSample() * 2 - 1) * 0.25);
                await options.DelayAsync(TimeSpan.FromMilliseconds(Math.Max(1, exponential * jitter)), cancellationToken).ConfigureAwait(false);
            }
            catch (AmazonDynamoDBException error)
            {
                var conditional = error is ConditionalCheckFailedException || error is TransactionCanceledException transaction
                    && transaction.CancellationReasons?.Any(reason => reason.Code == "ConditionalCheckFailed") == true;
                options.Observer?.Invoke(new DynamoDbTelemetry(name, conditional ? "conditional" : "failure", attempt, 0));
                throw;
            }
        }
    }

    private static double? SumKnownCapacity(IEnumerable<double?> values)
    {
        var known = values.Where(value => value.HasValue).ToArray();
        return known.Length == 0 ? null : known.Sum(value => value!.Value);
    }

    private void ValidateOptions()
    {
        if (options.DailyNewMatchLimit is < 1 or > 10000 || string.IsNullOrWhiteSpace(options.DailyQuotaNamespace)
            || options.DailyQuotaNamespace.Length > 80 || options.RetentionDays is < 1 or > 3650 || string.IsNullOrWhiteSpace(options.TableName) || options.MaxAttempts is < 1 or > 10 || options.BaseDelayMilliseconds < 1
            || options.MaxDelayMilliseconds < options.BaseDelayMilliseconds || options.MaxItemBytes is < 1 or > DynamoDbHardItemLimitBytes)
            throw new InvalidOperationException("DynamoDB build persistence options are invalid.");
    }

    private static bool IsRetryable(AmazonDynamoDBException error) =>
        error is TransactionCanceledException transaction && transaction.CancellationReasons?.Any(reason => reason.Code is "TransactionConflict" or "ThrottlingError" or "ProvisionedThroughputExceeded") == true
        || error is ProvisionedThroughputExceededException or RequestLimitExceededException or ThrottlingException
        || error.StatusCode is System.Net.HttpStatusCode.InternalServerError or System.Net.HttpStatusCode.BadGateway or System.Net.HttpStatusCode.ServiceUnavailable or System.Net.HttpStatusCode.GatewayTimeout;

    private static DynamoDbBuildQueryItem MapQueryItem(Dictionary<string, AttributeValue> item)
    {
        var runes = item.TryGetValue("runes", out var runeValue) && runeValue.M is not null ? MapRunes(runeValue.M) : null;
        var items = item.TryGetValue("items", out var itemValue) && itemValue.L is not null
            ? itemValue.L.Select(value => value.N is not null ? int.Parse(value.N, CultureInfo.InvariantCulture) : (int?)null).ToArray()
            : [];
        var purchaseSequence = item.TryGetValue("purchaseSequence", out var sequenceValue) && sequenceValue.L is not null
            ? sequenceValue.L.Select(value => value.S ?? "?").ToArray()
            : [];
        return new DynamoDbBuildQueryItem(
        GetString(item, "matchId") ?? "unknown", GetString(item, "patch"), GetInt(item, "championId"), GetString(item, "role"),
        GetNullableInt(item, "queueId"), GetBool(item, "win"), GetLong(item, "gameEndTimestamp"),
        GetString(item, "puuid") is { } puuid ? HashPuuid(puuid) : null, GetString(item, "gameVersion"), items, runes,
        GetNullableInt(item, "summonerSpell1Id"), GetNullableInt(item, "summonerSpell2Id"), purchaseSequence,
        GetBool(item, "timelineComplete"));
    }

    private static RuneSnapshot? MapRunes(Dictionary<string, AttributeValue> item)
    {
        var selections = item.TryGetValue("selections", out var selectionValue) && selectionValue.L is not null
            ? selectionValue.L.Where(value => value.N is not null).Select(value => int.Parse(value.N, CultureInfo.InvariantCulture)).ToArray()
            : [];
        var shards = item.TryGetValue("statShards", out var shardValue) && shardValue.L is not null
            ? shardValue.L.Select(value => value.N is not null ? int.Parse(value.N, CultureInfo.InvariantCulture) : (int?)null).ToArray()
            : [];
        return new RuneSnapshot(GetString(item, "primaryStyle"), GetString(item, "secondaryStyle"), selections, shards);
    }

    private static ParticipantBuildSnapshot MapParticipant(Dictionary<string, AttributeValue> item)
    {
        var finalItems = item.TryGetValue("items", out var items) && items.L is not null
            ? items.L.Select(value => value.N is not null ? int.Parse(value.N, CultureInfo.InvariantCulture) : (int?)null).ToArray()
            : null;
        var teammates = ReadStringList(item, "teammates");
        var opponents = ReadStringList(item, "opponents");
        return ReadParticipantExtras(new ParticipantBuildSnapshot(GetString(item, "puuid") ?? "", GetInt(item, "participantId"), GetInt(item, "teamId"),
            GetInt(item, "championId"), GetString(item, "role"), GetString(item, "roleSource") ?? "unknown", GetBool(item, "win"),
            GetInt(item, "kills"), GetInt(item, "deaths"), GetInt(item, "assists"), GetInt(item, "cs"), GetInt(item, "goldEarned"),
            GetInt(item, "totalDamageDealtToChampions"), GetInt(item, "visionScore"), GetNullableInt(item, "summonerSpell1Id"),
            GetNullableInt(item, "summonerSpell2Id"), item.TryGetValue("runes", out var runes) && runes.M is not null ? MapRunes(runes.M) : null,
            finalItems, GetNullableInt(item, "roleBoundItemId"))
        {
            ChampionName = GetString(item, "championName"),
            GameName = GetString(item, "gameName"),
            TagLine = GetString(item, "tagLine"),
            ProfileIconId = GetNullableInt(item, "profileIconId"),
            TeamPosition = GetString(item, "teamPosition"),
            IndividualPosition = GetString(item, "individualPosition"),
            TeammatePuuids = teammates,
            OpponentPuuids = opponents,
            LaneOpponentPuuid = GetString(item, "laneOpponent")
        }, item);
    }

    private static string[] ReadStringList(Dictionary<string, AttributeValue> item, string key) =>
        item.TryGetValue(key, out var value) && value.L is not null ? value.L.Where(element => element.S is not null).Select(element => element.S!).ToArray() : [];

    private static DateTimeOffset? GetDateTime(Dictionary<string, AttributeValue> item, string key) =>
        item.TryGetValue(key, out var value) && long.TryParse(value.N, NumberStyles.Integer, CultureInfo.InvariantCulture, out var timestamp)
            ? DateTimeOffset.FromUnixTimeMilliseconds(timestamp) : null;

    private static long GetLongOrDefault(Dictionary<string, AttributeValue> item, string key) => item.TryGetValue(key, out var value) && value.N is not null
        ? long.Parse(value.N, CultureInfo.InvariantCulture) : 0;

    private static string HashPuuid(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    private static string? GetString(Dictionary<string, AttributeValue> item, string key) => item.TryGetValue(key, out var value) && value.S is not null ? value.S : null;
    private static int GetInt(Dictionary<string, AttributeValue> item, string key) => GetNullableInt(item, key) ?? 0;
    private static int? GetNullableInt(Dictionary<string, AttributeValue> item, string key) => item.TryGetValue(key, out var value) && value.N is not null ? int.Parse(value.N, CultureInfo.InvariantCulture) : null;
    private static long GetLong(Dictionary<string, AttributeValue> item, string key) => long.Parse(item[key].N, CultureInfo.InvariantCulture);
    private static bool GetBool(Dictionary<string, AttributeValue> item, string key) => item.TryGetValue(key, out var value) && value.BOOL == true;

    private static string? EncodeCursor(Dictionary<string, AttributeValue>? key)
    {
        if (key is null || key.Count == 0) return null;
        var values = key.ToDictionary(pair => pair.Key, pair => pair.Value.S ?? pair.Value.N ?? string.Empty);
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(values)));
    }

    private static Dictionary<string, AttributeValue>? DecodeCursor(string? cursor)
    {
        if (string.IsNullOrWhiteSpace(cursor)) return null;
        try
        {
            var values = JsonSerializer.Deserialize<Dictionary<string, string>>(Encoding.UTF8.GetString(Convert.FromBase64String(cursor)));
            return values?.ToDictionary(pair => pair.Key, pair => S(pair.Value));
        }
        catch (FormatException) { throw new ArgumentException("The DynamoDB cursor is invalid.", nameof(cursor)); }
        catch (JsonException) { throw new ArgumentException("The DynamoDB cursor is invalid.", nameof(cursor)); }
    }

    private static AttributeValue S(string value) => new() { S = value };
    private static AttributeValue N(int value) => new() { N = value.ToString(CultureInfo.InvariantCulture) };
    private static AttributeValue N(long value) => new() { N = value.ToString(CultureInfo.InvariantCulture) };
    private static AttributeValue B(bool value) => new() { BOOL = value };
    private static AttributeValue Optional(string? value) => value is null ? new AttributeValue { NULL = true } : S(value);
    private static AttributeValue Optional(int? value) => value.HasValue ? N(value.Value) : new AttributeValue { NULL = true };
    private static AttributeValue Optional(long? value) => value.HasValue ? N(value.Value) : new AttributeValue { NULL = true };
    private static AttributeValue L(AttributeValue[] values) => new() { L = values.ToList() };
    private static AttributeValue M(Dictionary<string, AttributeValue> values) => new() { M = values };
}
