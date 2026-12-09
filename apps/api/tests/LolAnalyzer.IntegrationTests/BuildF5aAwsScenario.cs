using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using LolAnalyzer.Application.Builds;
using LolAnalyzer.Application.Observability;
using LolAnalyzer.Application.Riot;
using LolAnalyzer.Application.Stateless;
using LolAnalyzer.Infrastructure.Builds;
using LolAnalyzer.Testing;
using Xunit;

namespace LolAnalyzer.IntegrationTests;

// Runs the production capture service with an in-memory Riot client and the real Development table.
internal static class BuildF5aAwsScenario
{
    private static readonly string[] Roles = ["TOP", "JUNGLE", "MIDDLE", "BOTTOM", "UTILITY"];

    private sealed class SizingStore(IDynamoDbStore inner) : IDynamoDbStore
    {
        public List<Dictionary<string, AttributeValue>> Items { get; } = [];
        public Task<PutItemResponse> PutItemAsync(PutItemRequest request, CancellationToken token)
        {
            Items.Add(request.Item.ToDictionary());
            return inner.PutItemAsync(request, token);
        }
        public Task<QueryResponse> QueryAsync(QueryRequest request, CancellationToken token) => inner.QueryAsync(request, token);
    }

    private sealed class SyntheticRiot(string runId, int champion) : IRiotApiClient
    {
        public string MatchId => $"QA-{runId}-f5a";
        public string PartialId => $"QA-{runId}-partial";
        public bool PartialTimelineAvailable { get; set; }
        public ConcurrentDictionary<string, int> DetailCalls { get; } = new();
        public ConcurrentDictionary<string, int> TimelineCalls { get; } = new();
        public Task<RiotAccount?> GetAccountByRiotIdAsync(string gameName, string tagLine, CancellationToken token) => throw new NotSupportedException();
        public Task<IReadOnlyList<string>> GetMatchIdsAsync(string puuid, int start, int count, CancellationToken token) =>
            Task.FromResult<IReadOnlyList<string>>(start == 0 && count > 0 ? [MatchId] : []);
        public Task<RiotMatchData?> GetMatchAsync(string id, CancellationToken token)
        {
            DetailCalls.AddOrUpdate(id, 1, (_, value) => value + 1);
            var now = DateTimeOffset.UtcNow;
            var participants = Enumerable.Range(1, 10).Select(index => new RiotMatchParticipantData(
                $"synthetic-{runId}-{index}", "Synthetic", "QA", index <= 5 ? 100 : 200, index,
                champion, "SyntheticChampion", Roles[(index - 1) % 5], Roles[(index - 1) % 5],
                index, 2, 3, index <= 5, 1000, 2000, 20, 100,
                4, 14, new RiotPerksData("8000", "8100", [new RiotPerkSelection("", 8005, 0, 0, 0)], 5008, 5008, 5001),
                [1001, 2003, 3031, 0, 0, 0, 3340])).ToArray();
            return Task.FromResult<RiotMatchData?>(new RiotMatchData(id, 420, now.AddMinutes(-30), now.AddMinutes(-30), now,
                1800, "16.1.1", "{}", participants)
            { GameMode = "CLASSIC", GameType = "MATCHED_GAME", MapId = 11 });
        }
        public Task<string?> GetMatchTimelineAsync(string id, CancellationToken token)
        {
            TimelineCalls.AddOrUpdate(id, 1, (_, value) => value + 1);
            if (id == PartialId && !PartialTimelineAvailable) return Task.FromResult<string?>(null);
            var count = id == MatchId ? 100 : 2;
            var events = Enumerable.Range(0, count).Select(index =>
            {
                var round = index / 10;
                var type = round switch { 6 => "ITEM_SOLD", 7 => "ITEM_UNDO", 8 => "ITEM_TRANSFORM", _ => "ITEM_PURCHASED" };
                return new Dictionary<string, object>
                {
                    ["type"] = type,
                    ["timestamp"] = (index / 2) * 1000L,
                    ["participantId"] = index % 10 + 1,
                    ["itemId"] = round == 8 ? 3031 : round % 2 == 0 ? 1001 : 2003,
                    ["beforeId"] = 1001,
                    ["afterId"] = round == 8 ? 3031 : 2003
                };
            }).ToArray();
            return Task.FromResult<string?>(JsonSerializer.Serialize(new { info = new { frames = new[] { new { events } } } }));
        }
    }

    public static async Task RunAsync(IAmazonDynamoDB client, string table, string manifestDirectory,
        Action<string> output, CancellationToken token)
    {
        using var scenario = new BuildHarnessScenario(client, table, manifestDirectory) { WriteInterval = TimeSpan.FromMilliseconds(125) };
        var store = new SizingStore(scenario.Store);
        var repository = new DynamoDbBuildRepository(store, new DynamoDbBuildRepositoryOptions
        { Enabled = true, TableName = table, RetentionDays = 30, MaxAttempts = 3, DelayAsync = scenario.RetryDelayAsync });
        var champion = BuildHarnessScenario.RuntimeChampion(scenario.RunId);
        var riot = new SyntheticRiot(scenario.RunId, champion);
        var service = new OnDemandAnalysisService(riot, StatelessFixture.Calculator(), new OnDemandAnalysisOptions(),
            new OperationalMetrics(), repository);
        try
        {
            scenario.Phase = "F5A_initial";
            var initialTimer = Stopwatch.StartNew();
            await service.RecentAsync($"synthetic-{scenario.RunId}-1", "la1", 0, 1, token);
            output($"F5A initialMilliseconds={initialTimer.Elapsed.TotalMilliseconds:F1}");
            Assert.True(File.Exists(scenario.ManifestPath));
            var snapshot = await repository.GetSnapshotAsync("la1", riot.MatchId, token);
            Assert.NotNull(snapshot);
            Assert.True(snapshot.IsTimelineComplete);
            Assert.Equal(10, snapshot.Participants.Count);
            Assert.Equal(100, snapshot.Timeline.Count);
            Assert.Equal(1, riot.DetailCalls[riot.MatchId]);
            Assert.Equal(1, riot.TimelineCalls[riot.MatchId]);
            Assert.Equal(111, store.Items.Count);
            Assert.Equal(111, JsonDocument.Parse(await File.ReadAllTextAsync(scenario.ManifestPath, token))
                .RootElement.GetProperty("Keys").GetArrayLength());
            foreach (var participant in snapshot.Participants)
            {
                Assert.Equal(4, participant.TeammatePuuids.Count);
                Assert.Equal(5, participant.OpponentPuuids.Count);
                Assert.NotNull(participant.LaneOpponentPuuid);
                Assert.Equal(participant.TeamId == 100, participant.Win);
                Assert.Equal(7, participant.ItemIds?.Count);
                Assert.NotNull(participant.Runes);
            }
            Assert.Equal("16.1", snapshot.Patch);
            Assert.Equal(420, snapshot.QueueId);
            Assert.True(snapshot.Timeline.Zip(snapshot.Timeline.Skip(1)).All(pair =>
                pair.First.TimestampMilliseconds < pair.Second.TimestampMilliseconds ||
                pair.First.TimestampMilliseconds == pair.Second.TimestampMilliseconds && pair.First.SourceOrder < pair.Second.SourceOrder));
            Assert.Contains(snapshot.Timeline, item => item.EventType == "ITEM_SOLD");
            Assert.Contains(snapshot.Timeline, item => item.EventType == "ITEM_UNDO");
            Assert.Contains(snapshot.Timeline, item => item.EventType == "ITEM_TRANSFORM");
            Assert.Equal(10, snapshot.Timeline.GroupBy(item => item.ParticipantId).Count());
            var sequence = TimelinePurchaseProcessor.Reconstruct(snapshot.Patch, snapshot.Timeline, snapshot.IsTimelineComplete);
            Assert.Equal(100, sequence.Steps.Count);
            Assert.True(sequence.IsComplete);
            Assert.Equal(Enumerable.Range(0, 100).Select(index => (long)index), sequence.Steps.Select(step => step.EffectiveOrder));
            Assert.NotEqual(snapshot.Participants[0].ItemIds, sequence.NetItems.Cast<int?>().ToArray());
            foreach (var participant in snapshot.Participants)
            {
                var personal = TimelinePurchaseProcessor.Reconstruct(snapshot.Patch,
                    snapshot.Timeline.Where(item => item.ParticipantId == participant.ParticipantId), true);
                Assert.Equal(10, personal.Steps.Count);
                Assert.True(personal.IsComplete);
            }

            var rows = store.Items.Take(111).ToArray();
            var indexed = rows.Where(item => item.ContainsKey("gsi1pk")).ToArray();
            output($"F5A estimatedTableWRU={rows.Sum(DynamoDbSizeEstimate.WriteUnits)} estimatedGsiWRU={indexed.Sum(DynamoDbSizeEstimate.WriteUnits)} estimatedStorageBytes={rows.Sum(DynamoDbSizeEstimate.StorageBytes) + indexed.Sum(DynamoDbSizeEstimate.StorageBytes)} referenceWRU=121 referenceBytes=52229");

            scenario.Phase = "F5A_repeated";
            var repeatedTimer = Stopwatch.StartNew();
            foreach (var participant in snapshot.Participants)
                await service.RecentAsync(participant.Puuid, "la1", 0, 1, token);
            output($"F5A repeatedTenMilliseconds={repeatedTimer.Elapsed.TotalMilliseconds:F1}");
            Assert.Equal(1, riot.DetailCalls[riot.MatchId]);
            Assert.Equal(1, riot.TimelineCalls[riot.MatchId]);
            Assert.Equal(111, store.Items.Count);
            Assert.Equal(111, (await repository.GetSnapshotAsync("la1", riot.MatchId, token))!.Timeline.Count + 11);

            scenario.Phase = "F5A_partial";
            await service.AnalyzeAsync(riot.PartialId, $"synthetic-{scenario.RunId}-1", "la1", token);
            Assert.Equal(new BuildCompletionStatus(true, false), await repository.GetCompletionStatusAsync("la1", riot.PartialId, token));
            riot.PartialTimelineAvailable = true;
            await service.AnalyzeAsync(riot.PartialId, $"synthetic-{scenario.RunId}-1", "la1", token);
            Assert.Equal(new BuildCompletionStatus(true, true), await repository.GetCompletionStatusAsync("la1", riot.PartialId, token));
            Assert.Equal(2, (await repository.GetSnapshotAsync("la1", riot.PartialId, token))!.Timeline.Count);

            scenario.Phase = "F5A_history";
            var page = await repository.QueryByDimensionAsync("16.1", champion, "MIDDLE", 420, 100, null, token);
            Assert.Equal(4, page.Items.Count(item => item.MatchId is var id && (id == riot.MatchId || id == riot.PartialId)));
            var observations = page.Items.Where(item => item.MatchId == riot.MatchId).Select(item => new BuildObservation(
                item.Patch!, item.ChampionId, item.Role!, item.QueueId!.Value, item.Win,
                item.FinalItemIds, item.Runes, item.SummonerSpell1Id, item.SummonerSpell2Id,
                TimelinePurchaseProcessor.Reconstruct(item.Patch,
                    snapshot.Timeline.Where(e => e.ParticipantId == (item.Win ? 3 : 8)), true)));
            var report = BuildStatisticsEngine.Aggregate(observations, new BuildStatisticsQuery("16.1", champion, "MIDDLE", 420));
            Assert.Equal(2, report.SampleSize);
            Assert.Equal(1, report.Wins);
            output($"F5A historicalSample={report.SampleSize} historicalWins={report.Wins}");

            scenario.BeforeManifestDelete = async cleanupToken =>
            {
                scenario.Phase = "F5A_gsi_convergence";
                foreach (var role in Roles)
                {
                    var clear = false;
                    for (var attempt = 0; attempt < 10; attempt++)
                    {
                        var response = await scenario.Store.QueryAsync(new QueryRequest
                        {
                            TableName = table,
                            IndexName = "by-build-dimension",
                            Limit = 100,
                            KeyConditionExpression = "gsi1pk = :dimension",
                            FilterExpression = "contains(matchId, :run)",
                            ExpressionAttributeValues = new()
                            {
                                [":dimension"] = new() { S = $"BUILD#16.1#{champion}#{role}#420" },
                                [":run"] = new() { S = scenario.RunId }
                            }
                        }, cleanupToken);
                        if (response.Items.Count == 0) { clear = true; break; }
                        await Task.Delay(250 * (attempt + 1), cleanupToken);
                    }
                    Assert.True(clear, $"GSI cleanup did not converge for {role}");
                }
            };
        }
        finally
        {
            try { if (File.Exists(scenario.ManifestPath)) await scenario.CleanupAsync(CancellationToken.None); }
            finally { scenario.WriteSummary(output); }
        }
        Assert.False(File.Exists(scenario.ManifestPath));
        output("F5A cleanup: all manifest keys absent by consistent reads; GSI converged");
    }
}
