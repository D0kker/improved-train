using System.Text.Json;
using LolAnalyzer.Application.Champions;
using Xunit;

namespace LolAnalyzer.UnitTests;

public sealed class ChampionSkillOrderTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    // Q reaches rank 5 at position9, E at13 and W at18: unlock order Q,W,E
    // deliberately differs from maxing order Q,E,W.
    private static readonly int[] Full = [1, 2, 3, 1, 1, 4, 1, 3, 1, 3, 4, 3, 3, 2, 2, 4, 2, 2];
    private static readonly int[] Other = [3, 2, 1, 3, 3, 4, 3, 1, 3, 1, 4, 1, 1, 2, 2, 4, 2, 2];
    private static SkillOrderObservation Observation(int[] slots, bool won = true, bool complete = true, int? level = null) =>
        new(won, complete, level ?? slots.Length, slots.Select((slot, index) => new SkillOrderEvent(index * 1000L, index, index, slot, "NORMAL")).ToArray());
    private static SkillOrderReport Calculate(params SkillOrderObservation[] observations) =>
        ChampionSkillOrderStatistics.Calculate(new(observations), 99, observations.Length);

    [Fact]
    public void CompleteSequenceUsesConfigurationFrequencyAndItsOwnWinAndPickDenominators()
    {
        var report = Calculate(Observation(Full), Observation(Full, false), Observation(Other), Observation(Full[..12]));
        Assert.Equal("available", report.Status);
        Assert.True(report.IsComplete);
        Assert.Equal("completeSequence", report.Selection);
        Assert.Equal("learningPosition", report.Axis);
        Assert.Equal(18, report.Sequence.Count);
        Assert.Equal(["Q", "E", "W"], report.Priority);
        Assert.Equal(3, report.EligibleObservations);
        Assert.Equal(2, report.Observations);
        Assert.Equal(1, report.Wins);
        Assert.Equal(50, report.WinRate);
        Assert.Equal(200d / 3, report.PickRate);
        Assert.Equal(new SkillOrderCoverage(4, 4, 4, 3, 0), report.Coverage);
        Assert.All(report.Sequence, step => Assert.Null(step.ChampionLevel));
        Assert.Equal(5, report.Sequence[^1].Rank);
        Assert.DoesNotContain("R", report.Priority);
    }

    [Fact]
    public void PartialHorizonDoesNotInventSuffixOrPenalizeGamesThatEndedEarlier()
    {
        var report = Calculate(Observation(Full[..12]), Observation(Full[..12], false), Observation(Other[..12]), Observation(Full[..6]));
        Assert.Equal("partial", report.Status);
        Assert.False(report.IsComplete);
        Assert.Equal("observedPrefix", report.Selection);
        Assert.Equal(12, report.PrefixLength);
        Assert.Equal(12, report.Sequence.Count);
        Assert.Equal(3, report.EligibleObservations);
        Assert.Equal(2, report.Observations);
        Assert.Equal(50, report.WinRate);
        Assert.Equal(200d / 3, report.PickRate);
        Assert.Empty(report.Priority);
        Assert.Equal(4, report.Coverage.ValidObservations);
        Assert.Equal(0, report.Coverage.CompleteObservations);
    }

    [Fact]
    public void UniqueCompletePathsCanContributeToARealCommonPrefixInsteadOfAPerPositionMode()
    {
        var variant = Full.ToArray();
        (variant[13], variant[15]) = (variant[15], variant[13]);
        var report = Calculate(Observation(Full), Observation(variant), Observation(Full[..6]));
        Assert.Equal("partial", report.Status);
        Assert.Equal(13, report.Sequence.Count);
        Assert.Equal(2, report.EligibleObservations);
        Assert.Equal(100, report.PickRate);
        Assert.Equal(Full.Take(13).Select(slot => "QWER"[slot - 1].ToString()), report.Sequence.Select(step => step.Ability));
    }

    [Fact]
    public void ExactDuplicateEventsDoNotCreateExtraRanksAndConflictingSourceProvenanceIsRejected()
    {
        var original = Observation(Full);
        var duplicated = original with { Events = original.Events.Concat([original.Events[3], original.Events[3] with { EventId = 999 }]).ToArray() };
        var valid = Calculate(original, duplicated);
        Assert.Equal(2, valid.Observations);
        Assert.Equal(18, valid.Sequence.Count);
        var conflicting = original with { Events = original.Events.Concat([original.Events[3] with { SkillSlot = 2, EventId = 999 }]).ToArray() };
        var rejected = Calculate(original, conflicting);
        Assert.Equal(1, rejected.Coverage.ValidObservations);
        Assert.Equal(1, rejected.Coverage.ExcludedObservations);
        Assert.Equal("insufficient_data", rejected.Status);
    }

    [Fact]
    public void ChronologicalEventsWithEqualTimestampsUseSourceOrderNotStorageIdsOrInputOrder()
    {
        var original = Observation(Full);
        var sameTimestamp = original with
        {
            Events = original.Events.Select((entry, index) => entry with { TimestampMilliseconds = 1000, EventId = 100 - index }).Reverse().ToArray()
        };
        var report = Calculate(original, sameTimestamp);
        Assert.Equal("available", report.Status);
        Assert.Equal(2, report.Observations);
        Assert.Equal(Full.Select(slot => "QWER"[slot - 1].ToString()), report.Sequence.Select(step => step.Ability));
    }

    [Fact]
    public void SameTimestampAndAbilityWithDistinctSourceOrdersMayBeTwoActuallySpentPoints()
    {
        var original = Observation(Full);
        var savedPoints = original with
        {
            Events = original.Events.Select((entry, index) => index == 4 ? entry with { TimestampMilliseconds = 3000 } : entry).ToArray()
        };
        var report = Calculate(original, savedPoints);
        Assert.Equal("available", report.Status);
        Assert.Equal(18, report.Sequence.Count);
        Assert.Equal(3, report.Sequence[4].Rank);
    }

    [Fact]
    public void EvolutionEventsAreNeverCountedAsNormalPoints()
    {
        var original = Observation(Full);
        var evolution = original with { Events = original.Events.Concat([new SkillOrderEvent(100000, 999, 999, 1, "EVOLVE")]).ToArray() };
        var report = Calculate(original, evolution);
        Assert.Equal("available", report.Status);
        Assert.Equal(18, report.Sequence.Count);
    }

    [Fact]
    public void UnresolvedAutomaticRanksAndStatInvestmentsAreExplicitlyUnavailable()
    {
        foreach (var champion in new[] { 523, 126, 60, 43, 76, 350, 999999 })
        {
            var report = ChampionSkillOrderStatistics.Calculate(new([Observation(Full), Observation(Full)]), champion, 2);
            Assert.Equal("insufficient_data", report.Status);
            Assert.Equal("unsupported_mechanics", report.Reason);
            Assert.Empty(report.Sequence);
            Assert.Null(report.WinRate);
            Assert.Null(report.PickRate);
            Assert.Equal(2, report.Coverage.ExcludedObservations);
        }
    }

    [Fact]
    public void UdyrSixRankStancesAreNotForcedIntoAStandardUltimateBudget()
    {
        int[] stances = [1, 2, 3, 4, 1, 2, 3, 4, 1, 2, 3, 4, 1, 2, 3, 4, 4, 4];
        var report = ChampionSkillOrderStatistics.Calculate(new([Observation(stances), Observation(stances, false)]), 77, 2);
        Assert.Equal("available", report.Status);
        Assert.True(report.IsComplete);
        Assert.Equal(6, report.Sequence[^1].Rank);
        Assert.Equal("R", report.Sequence[^1].Ability);
        Assert.Empty(report.Priority);
        Assert.Equal(50, report.WinRate);
    }

    [Fact]
    public void MissingTimelineAndMissingEndLevelDoNotMasqueradeAsPartialPrefixes()
    {
        var report = Calculate(Observation(Full, complete: false), Observation(Full) with { FinalLevel = null });
        Assert.Equal("insufficient_data", report.Status);
        Assert.Equal(0, report.Coverage.ValidObservations);
        Assert.Equal(1, report.Coverage.TimelineObservations);
    }

    [Fact]
    public void UnspentOrMissingPointsAndUnknownEventTypesProduceInsufficientData()
    {
        var original = Observation(Full[..12]);
        var cases = new[]
        {
            original with { FinalLevel = 13 },
            original with { Events = original.Events.Select((entry, index) => index == 0 ? entry with { LevelUpType = "UNKNOWN" } : entry).ToArray() },
            original with { Events = original.Events.Select((entry, index) => index == 0 ? entry with { SourceOrder = null } : entry).ToArray() },
            original with { Events = original.Events.Select((entry, index) => index == 0 ? entry with { SkillSlot = 5 } : entry).ToArray() },
            Observation([4]), Observation([1, 1, 1]), Observation([1, 1, 1, 1, 1, 1])
        };
        foreach (var invalid in cases)
        {
            var report = Calculate(invalid, invalid);
            Assert.Equal("insufficient_data", report.Status);
            Assert.Empty(report.Sequence);
        }
    }

    [Fact]
    public void NoObservationsAndOneUnsupportedConfigurationRemainExplicitlyInsufficient()
    {
        foreach (var report in new[] { Calculate(), Calculate(Observation(Full)) })
        {
            Assert.Equal("insufficient_data", report.Status);
            Assert.Null(report.WinRate);
            Assert.Null(report.PickRate);
            Assert.Empty(report.Sequence);
            Assert.Equal(0, report.EligibleObservations);
        }
    }

    [Fact]
    public void ConfigurationSelectionNeverOptimizesWinRateAndTiesAreDeterministic()
    {
        var report = Calculate(Observation(Other), Observation(Other), Observation(Full, false), Observation(Full, false));
        Assert.Equal(0, report.WinRate);
        Assert.Equal(50, report.PickRate);
        Assert.Equal("Q", report.Sequence[0].Ability);
    }

    [Fact]
    public void CatalogSupportsStandardChampionsBeyondTheOriginalThree()
    {
        var data = new SkillOrderData([Observation(Full), Observation(Full, false)]);
        foreach (var champion in new[] { 45, 99, 804, 103, 22, 1, 901, 221 })
        {
            var report = ChampionSkillOrderStatistics.Calculate(data, champion, 2, "16.24");
            Assert.Equal("available", report.Status);
            Assert.Equal(["Q", "E", "W"], report.Priority);
        }
    }

    [Fact]
    public void OtherPatchesRetainObservedVectorsWithoutInventingVerifiedMaxRanks()
    {
        var data = new SkillOrderData([Observation(Full), Observation(Full, false)]);
        foreach (var champion in new[] { 103, 22 })
            foreach (var patch in new string?[] { null, "16.23", "16.25" })
            {
                var report = ChampionSkillOrderStatistics.Calculate(data, champion, 2, patch);
                Assert.Equal("partial", report.Status);
                Assert.Equal("unverified_ranks", report.Reason);
                Assert.False(report.IsComplete);
                Assert.Equal(18, report.Sequence.Count);
                Assert.Empty(report.Priority);
                Assert.Equal(50, report.WinRate);
                Assert.Equal(100, report.PickRate);
            }
    }

    [Fact]
    public void NegativeProvenanceAndConflictingStorageIdsAreRejected()
    {
        var original = Observation(Full);
        var cases = new[]
        {
            original with { Events = original.Events.Select((entry, index) => index == 0 ? entry with { TimestampMilliseconds = -1 } : entry).ToArray() },
            original with { Events = original.Events.Select((entry, index) => index == 0 ? entry with { EventId = -1 } : entry).ToArray() },
            original with { Events = original.Events.Select((entry, index) => index == 0 ? entry with { SourceOrder = -1 } : entry).ToArray() },
            original with { Events = original.Events.Concat([original.Events[0] with { SkillSlot = 2 }]).ToArray() },
            original with { FinalLevel = 19 },
            original with { FinalLevel = 0 }
        };
        foreach (var invalid in cases)
        {
            var report = Calculate(invalid, invalid);
            Assert.Equal("insufficient_data", report.Status);
            Assert.Equal(2, report.Coverage.ExcludedObservations);
        }
    }

    [Fact]
    public void InsightsApiAddsSkillOrderWithoutPlayerOrMatchIdentifiers()
    {
        var data = ChampionInsightsTests.Data() with
        {
            ChampionId = 99,
            Games = 2,
            Wins = 1,
            SkillOrder = new([Observation(Full), Observation(Full, false)])
        };
        var report = ChampionInsightsStatistics.Calculate(data, DateTimeOffset.UnixEpoch);
        Assert.Equal("available", report.SkillOrder.Status);
        var json = JsonSerializer.Serialize(report.SkillOrder, JsonOptions);
        foreach (var forbidden in new[] { "puuid", "riotId", "matchId", "participantId", "sourceOrder", "timestampMilliseconds", "eventId", "wilson" })
            Assert.DoesNotContain(forbidden, json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"championLevel\":null", json);
    }
}
