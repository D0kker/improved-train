using System.Globalization;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using LolAnalyzer.Application.Builds;

namespace LolAnalyzer.Infrastructure.Builds;

public sealed partial class DynamoDbBuildRepository
{
    // A global admission marker and the UTC daily counter commit atomically. Retried
    // captures and captures resumed on another day reuse the same reservation.
    public async Task<bool> TryAdmitAsync(string matchId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(matchId);
        if (!options.Enabled) return false;
        if (!options.DailyQuotaEnabled) return true;
        ValidateOptions();
        var reservation = $"ADMISSION#{options.DailyQuotaNamespace}#{matchId}";
        if ((await ReadPartitionAsync(reservation, cancellationToken).ConfigureAwait(false)).Count > 0)
        {
            options.Observer?.Invoke(new DynamoDbTelemetry("DailyQuota", "duplicate", 1, 0));
            return true;
        }
        // Completed legacy records must remain accessible without consuming new quota.
        var existing = await GetCompletionStatusAsync("", matchId, cancellationToken).ConfigureAwait(false);
        if (existing is not null) return true;
        var now = options.Clock.GetUtcNow();
        var counter = $"QUOTA#{options.DailyQuotaNamespace}#{now:yyyy-MM-dd}";
        var request = new TransactWriteItemsRequest
        {
            ReturnConsumedCapacity = ReturnConsumedCapacity.INDEXES,
            TransactItems =
            [
                new TransactWriteItem { Put = new Put
                {
                    TableName = options.TableName,
                    Item = new Dictionary<string, AttributeValue>
                    {
                        ["pk"] = S(reservation), ["sk"] = S("RESERVED"), ["entity"] = S("admission"),
                        ["day"] = S(now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                        // Admission outlives the data and retained local work. It
                        // need not retain a Match ID forever after its data expires.
                        ["expiresAt"] = N(now.AddDays((options.RetentionDays ?? 30) + 7).ToUnixTimeSeconds())
                    },
                    ConditionExpression = "attribute_not_exists(pk)"
                } },
                new TransactWriteItem { Update = new Update
                {
                    TableName = options.TableName,
                    Key = Key(counter, "COUNTER"),
                    UpdateExpression = "SET #used = if_not_exists(#used, :zero) + :one, expiresAt = :expiry",
                    ConditionExpression = "attribute_not_exists(#used) OR #used < :limit",
                    ExpressionAttributeNames = new Dictionary<string, string> { ["#used"] = "used" },
                    ExpressionAttributeValues = new Dictionary<string, AttributeValue>
                    {
                        [":zero"] = N(0), [":one"] = N(1), [":limit"] = N(options.DailyNewMatchLimit),
                        [":expiry"] = N(now.AddDays(3).ToUnixTimeSeconds())
                    }
                } }
            ]
        };
        try
        {
            await ExecuteWithRetryAsync(() => store.TransactWriteItemsAsync(request, cancellationToken), "DailyQuota", cancellationToken).ConfigureAwait(false);
            options.Observer?.Invoke(new DynamoDbTelemetry("DailyQuota", "admitted", 1, 1));
            return true;
        }
        catch (TransactionCanceledException error) when (error.CancellationReasons?.Any(reason => reason.Code == "ConditionalCheckFailed") == true)
        {
            // Another process may have committed this same Match ID. A strongly
            // consistent marker read distinguishes that case from an exhausted day.
            var admitted = (await ReadPartitionAsync(reservation, cancellationToken).ConfigureAwait(false)).Count > 0;
            options.Observer?.Invoke(new DynamoDbTelemetry("DailyQuota", admitted ? "duplicate" : "exhausted", 1, 0));
            return admitted;
        }
    }

    private async Task RegisterParticipantsAsync(MatchBuildSnapshot snapshot, CancellationToken cancellationToken)
    {
        var hashes = snapshot.Participants.Select(participant => HashPuuid(participant.Puuid)).Distinct(StringComparer.Ordinal).ToArray();
        var writes = hashes.Select(hash => new TransactWriteItem { ConditionCheck = NotDeleted($"PUUID#{hash}", "SUPPRESSED") }).ToList();
        writes.Add(new TransactWriteItem { ConditionCheck = NotDeleted($"MATCH#{snapshot.MatchId}", "DELETED") });
        foreach (var hash in hashes)
        {
            var item = new Dictionary<string, AttributeValue>
            {
                ["pk"] = S($"PUUID#{hash}"),
                ["sk"] = S($"MATCH#{snapshot.MatchId}"),
                ["entity"] = S("participantLookup"),
                ["matchId"] = S(snapshot.MatchId),
                ["participantHashes"] = L(hashes.Select(S).ToArray()),
                ["dimensions"] = L(snapshot.Participants.Where(participant => snapshot.Patch is not null && snapshot.QueueId.HasValue)
                    .Select(participant => S($"BUILD#{snapshot.Patch}#{participant.ChampionId}#{participant.Role ?? "UNKNOWN"}#{snapshot.QueueId}")).DistinctBy(value => value.S).ToArray())
            };
            if (options.RetentionDays is { } days) item["expiresAt"] = N(snapshot.GameEndTimestamp.AddDays(days).ToUnixTimeSeconds());
            writes.Add(new TransactWriteItem { Put = new Put { TableName = options.TableName, Item = item } });
        }
        try
        {
            // Register every lookup atomically with every suppression check. A
            // concurrent deletion either discovers every mapping or rejects all.
            await ExecuteWithRetryAsync(() => store.TransactWriteItemsAsync(new TransactWriteItemsRequest
            {
                ReturnConsumedCapacity = ReturnConsumedCapacity.INDEXES,
                TransactItems = writes
            }, cancellationToken), "RegisterParticipants", cancellationToken).ConfigureAwait(false);
        }
        catch (TransactionCanceledException error) when (error.CancellationReasons?.Any(reason => reason.Code == "ConditionalCheckFailed") == true)
        {
            throw new BuildParticipantSuppressedException();
        }
    }

    private Task<TransactWriteItemsResponse> WriteProtectedAsync(string matchId, PutItemRequest request, CancellationToken cancellationToken) =>
        ExecuteWithRetryAsync(() => store.TransactWriteItemsAsync(new TransactWriteItemsRequest
        {
            ReturnConsumedCapacity = ReturnConsumedCapacity.INDEXES,
            TransactItems =
            [
                new TransactWriteItem { ConditionCheck = NotDeleted($"MATCH#{matchId}", "DELETED") },
                new TransactWriteItem { Put = new Put
                {
                    TableName = request.TableName, Item = request.Item,
                    ConditionExpression = request.ConditionExpression,
                    ExpressionAttributeValues = request.ExpressionAttributeValues
                } }
            ]
        }, cancellationToken), "ProtectedPut", cancellationToken);

    private ConditionCheck NotDeleted(string pk, string sk) => new()
    {
        TableName = options.TableName,
        Key = Key(pk, sk),
        ConditionExpression = "attribute_not_exists(pk)"
    };

    // Deletion removes whole matches, including all copies of participant
    // relationships and derived purchase sequences. Hash-only suppression records
    // have no TTL: otherwise a later query could silently capture the person again.
    public async Task<BuildDeletionResult> DeleteByPuuidAsync(string puuid, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(puuid);
        if (!options.Enabled || !options.EnablePuuidIndex) return new BuildDeletionResult(0, 0, false);
        ValidateOptions();
        var hash = HashPuuid(puuid);
        var partition = $"PUUID#{hash}";
        await PutTombstoneAsync(partition, "SUPPRESSED", cancellationToken).ConfigureAwait(false);
        var mappings = (await ReadPartitionAsync(partition, cancellationToken).ConfigureAwait(false))
            .Where(row => GetString(row, "entity") == "participantLookup").ToArray();
        var deleted = 0;
        var dimensions = new HashSet<(string Dimension, string MatchId)>();
        foreach (var mapping in mappings)
        {
            var matchId = GetString(mapping, "matchId")!;
            var matchPartition = $"MATCH#{matchId}";
            await PutTombstoneAsync(matchPartition, "DELETED", cancellationToken).ConfigureAwait(false);
            foreach (var dimension in ReadStringList(mapping, "dimensions")) dimensions.Add((dimension, matchId));
            var rows = await ReadPartitionAsync(matchPartition, cancellationToken).ConfigureAwait(false);
            foreach (var row in rows.Where(row => GetString(row, "entity") != "suppression"))
            {
                if (GetString(row, "gsi1pk") is { } dimension) dimensions.Add((dimension, matchId));
                await DeleteKeyAsync(row["pk"].S, row["sk"].S, cancellationToken).ConfigureAwait(false);
                deleted++;
            }
            foreach (var peer in ReadStringList(mapping, "participantHashes").Where(peer => peer != hash))
            {
                await DeleteKeyAsync($"PUUID#{peer}", $"MATCH#{matchId}", cancellationToken).ConfigureAwait(false);
                deleted++;
            }
            if ((await ReadPartitionAsync(matchPartition, cancellationToken).ConfigureAwait(false)).Any(row => GetString(row, "entity") != "suppression"))
                return new BuildDeletionResult(mappings.Length, deleted, false);
        }
        // GSI reads are eventual; wait boundedly for each affected dimension.
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var remaining = false;
            foreach (var dimension in dimensions)
            {
                if (await GsiContainsMatchAsync(dimension.Dimension, dimension.MatchId, cancellationToken).ConfigureAwait(false)) remaining = true;
            }
            if (!remaining)
            {
                // The initiating lookups form a durable deletion manifest. Only
                // remove them after base-table and GSI verification, so a crash
                // or expired credential can safely resume the same request.
                foreach (var mapping in mappings)
                {
                    await DeleteKeyAsync(partition, mapping["sk"].S, cancellationToken).ConfigureAwait(false);
                    deleted++;
                }
                var verified = !(await ReadPartitionAsync(partition, cancellationToken).ConfigureAwait(false))
                    .Any(row => GetString(row, "entity") == "participantLookup");
                return new BuildDeletionResult(mappings.Length, deleted, verified);
            }
            await options.DelayAsync(TimeSpan.FromMilliseconds(100 + attempt * 50), cancellationToken).ConfigureAwait(false);
        }
        return new BuildDeletionResult(mappings.Length, deleted, false);
    }

    private async Task<bool> GsiContainsMatchAsync(string dimension, string matchId, CancellationToken cancellationToken)
    {
        Dictionary<string, AttributeValue>? cursor = null;
        do
        {
            var page = await ExecuteWithRetryAsync(() => store.QueryAsync(new QueryRequest
            {
                TableName = options.TableName,
                IndexName = "by-build-dimension",
                KeyConditionExpression = "gsi1pk = :dimension",
                ExpressionAttributeValues = new Dictionary<string, AttributeValue> { [":dimension"] = S(dimension) },
                ExclusiveStartKey = cursor,
                ReturnConsumedCapacity = ReturnConsumedCapacity.INDEXES
            }, cancellationToken), "DeleteGsiVerification", cancellationToken).ConfigureAwait(false);
            if (page.Items.Any(row => GetString(row, "matchId") == matchId)) return true;
            cursor = page.LastEvaluatedKey;
        } while (cursor is { Count: > 0 });
        return false;
    }

    private Task<PutItemResponse> PutTombstoneAsync(string partition, string sort, CancellationToken cancellationToken) =>
        ExecuteWithRetryAsync(() => store.PutItemAsync(new PutItemRequest
        {
            TableName = options.TableName,
            Item = new Dictionary<string, AttributeValue>
            {
                ["pk"] = S(partition),
                ["sk"] = S(sort),
                ["entity"] = S("suppression"),
                ["capturedAt"] = N(options.Clock.GetUtcNow().ToUnixTimeMilliseconds())
            },
            ReturnConsumedCapacity = ReturnConsumedCapacity.INDEXES
        }, cancellationToken), "Suppress", cancellationToken);

    private Task<DeleteItemResponse> DeleteKeyAsync(string pk, string sk, CancellationToken cancellationToken) =>
        ExecuteWithRetryAsync(() => store.DeleteItemAsync(new DeleteItemRequest
        {
            TableName = options.TableName,
            Key = Key(pk, sk),
            ReturnConsumedCapacity = ReturnConsumedCapacity.INDEXES
        }, cancellationToken), "DeleteItem", cancellationToken);

    private async Task<List<Dictionary<string, AttributeValue>>> ReadPartitionAsync(string partition, CancellationToken cancellationToken)
    {
        var rows = new List<Dictionary<string, AttributeValue>>();
        Dictionary<string, AttributeValue>? cursor = null;
        do
        {
            var page = await ExecuteWithRetryAsync(() => store.QueryAsync(new QueryRequest
            {
                TableName = options.TableName,
                ConsistentRead = true,
                KeyConditionExpression = "pk = :pk",
                ExpressionAttributeValues = new Dictionary<string, AttributeValue> { [":pk"] = S(partition) },
                ExclusiveStartKey = cursor,
                ReturnConsumedCapacity = ReturnConsumedCapacity.INDEXES
            }, cancellationToken), "ControlQuery", cancellationToken).ConfigureAwait(false);
            rows.AddRange(page.Items);
            cursor = page.LastEvaluatedKey;
        } while (cursor is { Count: > 0 });
        return rows;
    }

    private static Dictionary<string, AttributeValue> Key(string partition, string sort) => new() { ["pk"] = S(partition), ["sk"] = S(sort) };
}
