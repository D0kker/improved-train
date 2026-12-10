using LolAnalyzer.Application.Builds;
using LolAnalyzer.Application.Riot;
using LolAnalyzer.Infrastructure.Builds;
using Xunit;

namespace LolAnalyzer.UnitTests;

public sealed class BuildIntelligenceTests
{
    [Fact]
    public void SystemPurchaseDoesNotInvalidateTimelineOrBecomeAPlayerObservation()
    {
        const string json = """
        {"info":{"frames":[{"events":[
          {"type":"ITEM_PURCHASED","timestamp":0,"participantId":0,"itemId":1001},
          {"type":"ITEM_PURCHASED","timestamp":1,"participantId":1,"itemId":1055}
        ]}]}}
        """;
        var snapshot = MatchBuildNormalizer.Normalize(CreateMatch("16.24.1", CreateParticipant(1)), "la1", json);
        Assert.True(snapshot.IsTimelineComplete);
        Assert.Equal(2, snapshot.Timeline.Count);
        Assert.Equal(0, snapshot.Timeline[0].ParticipantId);
        Assert.Single(snapshot.Timeline, e => e.ParticipantId == 1);
    }

    [Fact]
    public void UndoMarksOnlyTheRemovedOccurrenceOfRepeatedPurchases()
    {
        var events = TimelinePurchaseProcessor.AnnotateRevertedPurchases([
            new(1000, 1, "ITEM_PURCHASED", 1001, null, false, null, 0),
            new(1000, 1, "ITEM_PURCHASED", 1001, null, false, null, 1),
            new(2000, 1, "ITEM_UNDO", null, 1001, false, 0, 2),
            new(2000, 2, "ITEM_PURCHASED", 1001, null, false, null, 3)]);
        Assert.Null(events[0].RevertedBySourceOrder);
        Assert.Equal(2L, events[1].RevertedBySourceOrder);
        Assert.Null(events[3].RevertedBySourceOrder);
    }

    [Fact]
    public void NormalizerPreservesExactVersionAndNormalizesPatch()
    {
        var match = CreateMatch("15.18.1", CreateParticipant(1), CreateParticipant(2));

        var result = MatchBuildNormalizer.Normalize(match, "LA1", dataVersion: "15.18.1");

        Assert.Equal("15.18.1", result.GameVersion);
        Assert.Equal("15.18", result.Patch);
        Assert.Equal("15.18.1", result.DataVersion);
        Assert.Equal("la1", result.PlatformRegion);
        Assert.Equal(2, result.Participants.Count);
    }

    [Fact]
    public void NormalizerKeepsRoleSourceAndOptionalBuildData()
    {
        var participant = CreateParticipant(1) with
        {
            TeamPosition = "utility",
            IndividualPosition = "support",
            SummonerSpell1Id = 4,
            SummonerSpell2Id = 14,
            Perks = new RiotPerksData("8100", " sorcery ", [new RiotPerkSelection("primary", 8005, 0, 0, 0)], 5001, 5008, null),
            ItemIds = [1001, 0, null, 0, 0, 0, 3363]
        };

        var result = MatchBuildNormalizer.Normalize(CreateMatch("16.1.1", participant), "americas");
        var normalized = Assert.Single(result.Participants);

        Assert.Equal("UTILITY", normalized.Role);
        Assert.Equal("teamPosition", normalized.RoleSource);
        Assert.Equal(4, normalized.SummonerSpell1Id);
        Assert.Equal([8005], normalized.Runes!.Selections);
        Assert.Equal(7, normalized.ItemIds!.Count);
        Assert.Null(normalized.ItemIds[2]);
    }

    [Fact]
    public void TimelineNormalizerOrdersPurchaseLifecycleAndMarksComplete()
    {
        const string timeline = """
        {"info":{"frames":[{"events":[
          {"timestamp":3000,"participantId":1,"type":"ITEM_SOLD","itemId":1001},
          {"timestamp":1000,"participantId":1,"type":"ITEM_PURCHASED","itemId":1055},
          {"timestamp":2000,"participantId":1,"type":"ITEM_UNDO","itemId":1055,"beforeItem":1001},
          {"timestamp":4000,"participantId":1,"type":"ITEM_DESTROYED","itemId":1001}
        ]}]}}
        """;
        var result = MatchBuildNormalizer.Normalize(CreateMatch("16.1.1", CreateParticipant(1)), "la1", timeline);

        Assert.True(result.IsTimelineComplete);
        Assert.Equal("complete", result.TimelineMetadata.Status);
        Assert.Equal(["ITEM_PURCHASED", "ITEM_UNDO", "ITEM_SOLD", "ITEM_DESTROYED"], result.Timeline.Select(x => x.EventType));
    }

    [Fact]
    public void TimelineNormalizerMarksMalformedEventsPartialAndSupportsEvolution()
    {
        const string timeline = """
        {"info":{"frames":[{"events":[
          {"timestamp":1000,"participantId":1,"type":"ITEM_PURCHASED","itemId":1001},
          {"timestamp":2000,"participantId":1,"type":"ITEM_TRANSFORM","itemId":3006,"beforeId":1001},
          {"participantId":1,"type":"ITEM_UPGRADE","itemId":3100}
        ]}]}}
        """;
        var result = MatchBuildNormalizer.Normalize(CreateMatch("16.1.1", CreateParticipant(1)), "la1", timeline);

        Assert.False(result.IsTimelineComplete);
        Assert.Equal("partial", result.TimelineMetadata.Status);
        var sequence = TimelinePurchaseProcessor.Reconstruct(result.Patch, result.Timeline, result.IsTimelineComplete);
        Assert.Equal(["ACQUIRED", "TRANSFORMED"], sequence.Steps.Select(step => step.Action));
        Assert.False(sequence.IsComplete);
        Assert.Equal([3006], sequence.NetItems);
        Assert.Equal([0L, 1L], sequence.Steps.Select(step => step.EffectiveOrder));
    }

    [Fact]
    public void TenPlayerFixtureKeepsTeamRelationsUniqueAndOnlyPairsUnambiguousLanes()
    {
        var positions = new[] { "TOP", "JUNGLE", "MIDDLE", "BOTTOM", "UTILITY" };
        var players = Enumerable.Range(1, 10).Select(id => CreateParticipant(id) with
        {
            TeamPosition = positions[(id - 1) % 5],
            IndividualPosition = positions[(id - 1) % 5],
            TeamId = id <= 5 ? 100 : 200,
            ParticipantId = id,
            ItemIds = [1000 + id, 0, 0, 0, 0, 0, 3363]
        }).ToArray();
        var match = CreateMatch("16.1.1", players) with { GameMode = "CLASSIC", MapId = 11, GameType = "MATCHED_GAME" };

        var snapshot = MatchBuildNormalizer.Normalize(match, "la1");
        var middle = snapshot.Participants.Single(player => player.ParticipantId == 3);

        Assert.True(snapshot.IsCompatibleFiveVsFive);
        Assert.True(MatchBuildNormalizer.Normalize(match with { GameMode = "ARAM", MapId = 12, QueueId = 450 }, "la1").IsCompatibleFiveVsFive);
        Assert.Equal(10, snapshot.Participants.Select(player => player.Puuid).Distinct().Count());
        Assert.Equal(4, middle.TeammatePuuids.Count);
        Assert.Equal(5, middle.OpponentPuuids.Count);
        Assert.Equal("puuid-8", middle.LaneOpponentPuuid);
        Assert.Equal(7, middle.ItemIds!.Count);

        var ambiguous = MatchBuildNormalizer.Normalize(match with
        {
            Participants = players.Select(player => player.ParticipantId == 9 ? player with { TeamPosition = "MIDDLE" } : player).ToArray()
        }, "la1");
        Assert.Null(ambiguous.Participants.Single(player => player.ParticipantId == 3).LaneOpponentPuuid);
    }

    [Fact]
    public void TimelineUsesStableSourceOrderForEqualTimestampsAndDoesNotInventMissingTimestamps()
    {
        const string timeline = """
        {"info":{"frames":[{"events":[
          {"timestamp":1000,"participantId":1,"type":"ITEM_PURCHASED","itemId":1055},
          {"timestamp":1000,"participantId":1,"type":"ITEM_SOLD","itemId":1055},
          {"participantId":1,"type":"ITEM_PURCHASED","itemId":1001}
        ]}]}}
        """;

        var snapshot = MatchBuildNormalizer.Normalize(CreateMatch("16.1.1", CreateParticipant(1)), "la1", timeline);

        Assert.False(snapshot.IsTimelineComplete);
        Assert.Equal(["ITEM_PURCHASED", "ITEM_SOLD"], snapshot.Timeline.Select(item => item.EventType));
        Assert.Equal([0L, 1L], snapshot.Timeline.Select(item => item.SourceOrder));
        Assert.All(snapshot.Timeline, item => Assert.Equal(1000, item.TimestampMilliseconds));
    }

    [Fact]
    public void PurchaseProcessorKeepsFinalInventorySeparateFromPurchaseSequence()
    {
        var events = new[]
        {
            new PurchaseTimelineEvent(1, 1, "ITEM_PURCHASED", 1001, null, false),
            new PurchaseTimelineEvent(2, 1, "ITEM_SOLD", 1001, null, false)
        };

        var sequence = TimelinePurchaseProcessor.Reconstruct("16.1", events, true);

        Assert.Equal(2, sequence.Steps.Count);
        Assert.Empty(sequence.NetItems);
    }

    [Fact]
    public void StatisticsEngineSegmentsByExactPatchAndReturnsWilsonInterval()
    {
        var observations = Enumerable.Range(0, 10).Select(index => new BuildObservation(
            index == 9 ? "15.17" : "15.18", 1, "MIDDLE", 420, index < 6,
            [1001, 3089, null], new RuneSnapshot("8100", "8200", [8005], [5005, null, 5001]), 4, 14,
            new PurchaseSequenceResult("15.18", [], [1001], true))).ToArray();

        var report = BuildStatisticsEngine.Aggregate(observations, new BuildStatisticsQuery("15.18", 1, "middle", 420), new BuildStatisticsOptions(9));

        Assert.Equal(9, report.SampleSize);
        Assert.Equal(6, report.Wins);
        Assert.True(report.MeetsMinimumSample);
        Assert.InRange(report.WilsonLower95, 0, report.WinRate);
        Assert.InRange(report.WilsonUpper95, report.WinRate, 1);
        Assert.Equal(9, report.ItemFrequency[1001]);
        Assert.DoesNotContain("15.17", report.Query.Patch);
    }

    [Fact]
    public async Task DisabledRepositoryDoesNotTouchAws()
    {
        var repository = new DynamoDbBuildRepository(null!, new DynamoDbBuildRepositoryOptions { Enabled = false });
        var result = await repository.SaveAsync(MatchBuildNormalizer.Normalize(CreateMatch("16.1.1", CreateParticipant(1)), "la1"), CancellationToken.None);

        Assert.Equal(new BuildPersistenceResult(0, 0), result);
    }

    private static RiotMatchData CreateMatch(string version, params RiotMatchParticipantData[] participants) =>
        new("LA1_123", 420, DateTimeOffset.UtcNow.AddMinutes(-30), DateTimeOffset.UtcNow.AddMinutes(-29), DateTimeOffset.UtcNow, 1800, version, "{}", participants);

    private static RiotMatchParticipantData CreateParticipant(int id) => new(
        $"puuid-{id}", $"player{id}", "LAN", id <= 5 ? 100 : 200, id, 1, "Annie", "MIDDLE", null,
        1, 2, 3, true, 1000, 2000, 10, 120);
}
