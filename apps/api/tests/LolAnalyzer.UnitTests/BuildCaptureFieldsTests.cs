using LolAnalyzer.Application.Builds;
using LolAnalyzer.Application.Riot;
using Xunit;

namespace LolAnalyzer.UnitTests;

public sealed class BuildCaptureFieldsTests
{
    [Fact]
    public void SnapshotKeepsReviewedFieldsAcrossCachedDetailRoundtripAndMissingFieldsUnknown()
    {
        var participant = Player with
        {
            Lane = "MIDDLE",
            OriginalRole = "SOLO",
            Performance = new RiotParticipantPerformance { Kills = 1, Deaths = 2, Assists = 3, ChampionLevel = 18, GoldSpent = 14000, TotalDamageTaken = 12000 },
            Perks = new RiotPerksData("8000", "8100", [new RiotPerkSelection("primaryStyle", 8005, 17, 20, 30)], 5005, null, 5001)
        };
        var source = Match(participant) with
        {
            GameId = 9876543210,
            Teams = [new RiotMatchTeamData(100, true, new Dictionary<string, RiotObjectiveData> { ["dragon"] = new(4, true) })]
        };
        var snapshot = MatchBuildNormalizer.Normalize(source, "LA1");
        var player = Assert.Single(snapshot.Participants);
        Assert.Equal("americas", snapshot.RegionalRouting);
        Assert.Equal(9876543210, snapshot.GameId);
        Assert.Equal(4, Assert.Single(snapshot.Teams).Objectives["dragon"].Kills);
        Assert.Equal("SOLO", player.OriginalRole);
        Assert.Equal("MIDDLE", player.Lane);
        Assert.Equal(18, player.Performance!.ChampionLevel);
        Assert.Null(player.Performance.TotalHeal);
        Assert.Null(player.Performance.DragonKills);
        Assert.Equal(8005, player.Runes!.Keystone);
        Assert.Equal(17, Assert.Single(player.Runes.DetailedSelections).Var1);
        Assert.Equal(2, player.Kda);
        Assert.Equal(3340, player.TrinketId);
        Assert.NotNull(snapshot.CapturedAt);

        var restored = MatchBuildNormalizer.ToRiotMatchData(snapshot);
        Assert.Equal(source.Teams, restored.Teams);
        Assert.Equal(source.GameId, restored.GameId);
        Assert.Equal(participant.Performance, Assert.Single(restored.Participants).Performance);
        Assert.Equal(participant.Perks!.Selections, restored.Participants[0].Perks!.Selections);
    }

    [Fact]
    public void SupplementalEventsUseOriginalGlobalOrderAndPreserveAllObservedFrames()
    {
        const string timeline = """
        {"info":{"frames":[
          {"timestamp":0,"participantFrames":{"1":{"participantId":1,"currentGold":500,"totalGold":500,"xp":0,"level":1}},"events":[
            {"type":"ITEM_PURCHASED","timestamp":10,"participantId":1,"itemId":1055},
            {"type":"SKILL_LEVEL_UP","timestamp":10,"participantId":1,"skillSlot":1,"levelUpType":"NORMAL"},
            {"type":"CHAMPION_KILL","timestamp":10,"killerId":1,"victimId":2,"assistingParticipantIds":[3,99]}]},
          {"timestamp":60000,"participantFrames":{"1":{"participantId":1,"totalGold":700,"position":{"x":500,"y":600}}},"events":[]},
          {"timestamp":300001,"participantFrames":{"1":{"participantId":1,"totalGold":2000,"xp":1500,"level":5}},"events":[
            {"type":"WARD_PLACED","timestamp":300000,"creatorId":2,"wardType":"YELLOW_TRINKET"},
            {"type":"ELITE_MONSTER_KILL","timestamp":300000,"killerId":3,"monsterType":"DRAGON","monsterSubType":"FIRE_DRAGON"},
            {"type":"BUILDING_KILL","timestamp":300000,"teamId":200,"killerId":1,"buildingType":"TOWER_BUILDING","towerType":"OUTER_TURRET","laneType":"MID_LANE"},
            {"type":"WARD_KILL","timestamp":300000,"killerId":1,"wardType":"CONTROL_WARD"},
            {"type":"UNREVIEWED_EVENT","timestamp":300000,"rawSecret":"not-retained"}]}
        ]}}
        """;
        var source = Match(Player, Player with { Puuid = "fixture-2", ParticipantId = 2 }, Player with { Puuid = "fixture-3", ParticipantId = 3 });
        var snapshot = MatchBuildNormalizer.Normalize(source, "la1", timeline);
        Assert.Equal(6, snapshot.SupplementalTimeline.Count);
        Assert.Equal([1L, 2L, 3L, 4L, 5L, 6L], snapshot.SupplementalTimeline.Select(item => item.SourceOrder));
        Assert.Equal([3], snapshot.SupplementalTimeline[1].AssistingParticipantIds);
        Assert.Equal(2, snapshot.SupplementalTimeline[2].ParticipantId);
        Assert.Equal("FIRE_DRAGON", snapshot.SupplementalTimeline[3].MonsterSubType);
        Assert.Equal(200, snapshot.SupplementalTimeline[4].TeamId);
        Assert.Equal(3, snapshot.ParticipantFrames.Count);
        Assert.Equal([0L, 60000L, 300001L], snapshot.ParticipantFrames.Select(item => item.TimestampMilliseconds));
        Assert.Null(snapshot.ParticipantFrames[1].CurrentGold);
        Assert.Equal(500, snapshot.ParticipantFrames[1].PositionX);
        Assert.Equal(600, snapshot.ParticipantFrames[1].PositionY);
        Assert.Equal(2000, snapshot.ParticipantFrames[2].TotalGold);
    }

    [Theory]
    [InlineData("{\"info\":{\"frames\":[{\"events\":[1]}]}}")]
    [InlineData("{\"info\":{\"frames\":[1]}}")]
    [InlineData("[]")]
    public void MalformedTimelineCannotInventValuesOrClaimComplete(string timeline)
    {
        var snapshot = MatchBuildNormalizer.Normalize(Match(Player), "la1", timeline);
        Assert.False(snapshot.IsTimelineComplete);
        Assert.Empty(snapshot.Timeline);
        Assert.Empty(snapshot.SupplementalTimeline);
        Assert.Empty(snapshot.ParticipantFrames);
    }

    [Fact]
    public void DuplicatePositionOnOwnTeamDoesNotProduceFalseUnambiguousMatchup()
    {
        var snapshot = MatchBuildNormalizer.Normalize(Match(Player,
            Player with { Puuid = "fixture-2", ParticipantId = 2 },
            Player with { Puuid = "fixture-3", ParticipantId = 3, TeamId = 200 }), "la1");
        Assert.All(snapshot.Participants.Where(item => item.TeamId == 100), item => Assert.Null(item.LaneOpponentPuuid));
    }

    [Fact]
    public void UndoPurchaseAndUndoSaleReconstructInventoryWithoutInventingUnknownItems()
    {
        const string timeline = """
        {"info":{"frames":[{"events":[
          {"type":"ITEM_PURCHASED","timestamp":1,"participantId":1,"itemId":1055},
          {"type":"ITEM_UNDO","timestamp":2,"participantId":1,"beforeId":1055,"afterId":0},
          {"type":"ITEM_PURCHASED","timestamp":3,"participantId":1,"itemId":1001},
          {"type":"ITEM_SOLD","timestamp":4,"participantId":1,"itemId":1001},
          {"type":"ITEM_UNDO","timestamp":5,"participantId":1,"beforeId":0,"afterId":1001}
        ]}]}}
        """;
        var snapshot = MatchBuildNormalizer.Normalize(Match(Player), "la1", timeline);
        var sequence = TimelinePurchaseProcessor.Reconstruct(snapshot.Patch, snapshot.Timeline, snapshot.IsTimelineComplete);
        Assert.True(sequence.IsComplete);
        Assert.Equal([1001], sequence.NetItems);
        Assert.Empty(sequence.Steps[1].NetItems);
        Assert.Equal([1001], sequence.Steps[4].NetItems);

        var unknown = MatchBuildNormalizer.Normalize(Match(Player), "la1",
            """{"info":{"frames":[{"events":[{"type":"ITEM_UNDO","timestamp":1,"participantId":1,"beforeId":0,"afterId":0}]}]}}""");
        Assert.False(unknown.IsTimelineComplete);
        Assert.True(Assert.Single(unknown.Timeline).IsPartial);
        var unknownSequence = TimelinePurchaseProcessor.Reconstruct(unknown.Patch, unknown.Timeline, unknown.IsTimelineComplete);
        Assert.False(unknownSequence.IsComplete);
        Assert.Empty(unknownSequence.NetItems);
    }

    private static RiotMatchParticipantData Player => new("fixture-1", null, null, 100, 1, 1, "Annie", "MIDDLE", null,
        1, 2, 3, true, 10000, 5000, 5, 80, ItemIds: [1055, 0, 0, 0, 0, 0, 3340]);
    private static RiotMatchData Match(params RiotMatchParticipantData[] participants) => new("LA1_FIXTURE", 420,
        DateTimeOffset.FromUnixTimeMilliseconds(1700000000000), DateTimeOffset.FromUnixTimeMilliseconds(1700000000000),
        DateTimeOffset.FromUnixTimeMilliseconds(1700001800000), 1800, "26.1.123", "{}", participants);
}
