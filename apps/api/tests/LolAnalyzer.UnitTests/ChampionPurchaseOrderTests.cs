using LolAnalyzer.Application.Champions;
using Xunit;

namespace LolAnalyzer.UnitTests;

public sealed class ChampionPurchaseOrderTests
{
    private static readonly EquipmentCatalogItem[] Catalog =
    [
        new(1, "A", "16.24.1", "terminal_recipe_item", [5]),
        new(2, "B", "16.24.1", "terminal_recipe_item", [5]),
        new(3, "C", "16.24.1", "terminal_recipe_item", [5]),
        new(4, "D", "16.24.1", "terminal_recipe_item", [5]),
        new(5, "Component", "16.24.1", "component_or_upgradeable", []),
        new(6, "Upgrade", "16.24.1", "terminal_recipe_item", [1]),
        new(1001, "Boots", "16.24.1", "component_or_upgradeable", []),
        new(3006, "Finished boots", "16.24.1", "component_or_upgradeable", [1001]),
        new(3007, "Improved boots", "16.24.1", "terminal_recipe_item", [3006]),
        new(2138, "Elixir of Iron", "16.24.1", "consumable", []),
        new(2139, "Elixir of Sorcery", "16.24.1", "consumable", []),
        new(2140, "Other consumable", "16.24.1", "consumable", [])
    ];

    private static EquipmentEvent Buy(int id, int second, int order = 0) =>
        new(second * 1000L, order, "ITEM_PURCHASED", id, null, null, false);

    private static EquipmentObservation Observation(bool won, params EquipmentEvent[] events) =>
        new(won, true, true, true, default, [], [], []) { PurchaseEvents = events };

    private static PurchaseOrderInsight Calculate(params EquipmentObservation[] observations) =>
        ChampionPurchaseOrder.Calculate(new(Catalog, observations, 120) { MinimumBuildSamples = 2 }, "16.24", observations.Length);

    [Fact]
    public void PartitionsByOrderAndComputesConditionalRatesAndPercentiles()
    {
        var report = Calculate(
            Observation(true, Buy(1, 300), Buy(2, 600), Buy(3, 900)),
            Observation(false, Buy(1, 400), Buy(2, 700), Buy(3, 1000)),
            Observation(true, Buy(2, 250), Buy(1, 500), Buy(3, 970)),
            Observation(true, Buy(1, 310), Buy(2, 600)),
            Observation(true, Buy(1, 300), Buy(2, 600), Buy(3, 900)) with { TimelineComplete = false });
        var core = Assert.IsType<CoreBuildInsight>(report.CoreBuild);
        Assert.Equal(3, report.Coverage.EligibleObservations);
        Assert.Equal(2, report.Coverage.Groups);
        Assert.Equal([1, 2, 3], core.Items.Select(item => item.ItemId));
        Assert.Equal(200d / 3, core.PickRate, 8);
        Assert.Equal(50, core.WinRate);
        Assert.Equal(new AcquisitionTiming(350, 325, 375), core.Items[0].AcquisitionTiming);
    }

    [Fact]
    public void ReplaysCoincidentRecipesSalesRepurchasesUndosAndAutomaticUpgrades()
    {
        var events = new[]
        {
            Buy(4, 90, 1), new EquipmentEvent(100000, 2, "ITEM_UNDO", null, 4, 0, false),
            Buy(1, 200, 3), new EquipmentEvent(210000, 4, "ITEM_SOLD", 1, null, null, false),
            Buy(1001, 250, 5), Buy(5, 280, 6), Buy(2, 300, 7),
            new EquipmentEvent(300000, 8, "ITEM_DESTROYED", 5, null, null, false),
            Buy(1, 400, 9), new EquipmentEvent(450000, 10, "ITEM_UPGRADE", 6, 1, null, false),
            Buy(3, 500, 11), new EquipmentEvent(600000, 12, "ITEM_SOLD", 6, null, null, false)
        };
        var report = Calculate(Observation(true, events), Observation(true, events));
        var core = Assert.IsType<CoreBuildInsight>(report.CoreBuild);
        Assert.Equal([2, 1, 3], core.Items.Select(item => item.ItemId));
        Assert.Equal(400, core.Items[1].AcquisitionTiming.MedianSeconds);
        Assert.Equal(5, Assert.Single(core.Items[0].PurchaseComponents).ItemId);
        Assert.Equal([1001, 2, 1, 3], report.PurchaseOrder.Select(item => item.ItemId));
    }

    [Fact]
    public void DoesNotInventABootPositionOrAContinuation()
    {
        var report = Calculate(
            Observation(true, Buy(1, 200), Buy(1001, 250), Buy(2, 400), Buy(3, 600), Buy(4, 800)),
            Observation(true, Buy(1001, 100), Buy(1, 220), Buy(2, 420), Buy(3, 620)));
        Assert.NotNull(report.CoreBuild);
        Assert.Equal([1, 2, 3], report.PurchaseOrder.Select(item => item.ItemId));
        Assert.Null(Calculate(Observation(true, Buy(1, 200), Buy(2, 400), Buy(3, 600))).CoreBuild);
    }

    [Fact]
    public void PositionsKeepSoldPurchasesAndCountCompletedBootsOnlyOnce()
    {
        var first = Observation(true, Buy(1, 100, 1), Buy(1001, 110, 2), Buy(3006, 120, 3), Buy(2, 200, 4),
            new(210000, 5, "ITEM_UPGRADE", 3007, 3006, 3007, false), Buy(3, 300, 6),
            new(310000, 7, "ITEM_SOLD", 1, null, null, false), Buy(4, 400, 8), Buy(1, 500, 9), Buy(2, 600, 10));
        var second = Observation(false, Buy(1, 100, 1), Buy(2, 200, 2), Buy(3006, 210, 3), Buy(3, 320, 4),
            Buy(4, 420, 5), Buy(1, 520, 6));
        var third = Observation(true, Buy(1, 100, 1), Buy(2, 200, 2), Buy(3, 300, 3), Buy(4, 400, 4));
        var shortGame = Observation(true, Buy(1, 100), Buy(2, 200));
        var result = ChampionPurchaseOrder.Analyze(new(Catalog,
            [first, second, third, shortGame, first with { TimelineComplete = false }], 120)
        { MinimumBuildSamples = 2 }, "16.24", 5);
        Assert.Equal([4, 5, 6], result.SituationalItemsBySlot.Select(slot => slot.Position));
        Assert.Equal([3, 2, 2], result.SituationalItemsBySlot.Select(slot => slot.Coverage.EligibleObservations));
        Assert.Equal([3, 4, 1], result.SituationalItemsBySlot.Select(slot => Assert.Single(slot.Entries).ItemId));
        var fourth = Assert.Single(result.SituationalItemsBySlot[0].Entries);
        Assert.Equal(200d / 3, fourth.FrequencyPercent, 8);
        Assert.Equal(50, fourth.Results.WinRate);
        Assert.Equal(new AcquisitionTiming(310, 305, 315), fourth.AcquisitionTiming);
        Assert.Equal([1, 2, 3], Assert.IsType<CoreBuildInsight>(result.PurchaseBuild.CoreBuild).Items.Select(x => x.ItemId));
    }

    [Fact]
    public void ElixirsRequireVerifiedPaidEventsAndCountFirstPurchaseOfEachType()
    {
        var first = Observation(true, Buy(2138, 1300) with { ElixirPurchaseVerified = true },
            Buy(2138, 1500) with { ElixirPurchaseVerified = true }, Buy(2139, 1400) with { ElixirPurchaseVerified = true },
            Buy(2140, 1400) with { ElixirPurchaseVerified = true });
        var second = Observation(false, Buy(2138, 1500) with { ElixirPurchaseVerified = true },
            Buy(2139, 1600) with { ElixirPurchaseVerified = true },
            new(1000000, 4, "ITEM_TRANSFORM", 2138, 2139, 2138, false, true));
        var result = ChampionPurchaseOrder.Analyze(new(Catalog, [first, second,
            Observation(true, Buy(2138, 1100)), first with { TimelineComplete = false }], 120)
        { MinimumBuildSamples = 2 }, "16.24", 4);
        Assert.Equal(2, result.Elixirs.Coverage.EligibleObservations);
        Assert.Equal([2138, 2139], result.Elixirs.Entries.Select(entry => entry.ItemId));
        Assert.All(result.Elixirs.Entries, entry =>
        {
            Assert.Equal(2, entry.Results.Games);
            Assert.Equal(100, entry.FrequencyPercent);
            Assert.Equal(50, entry.Results.WinRate);
        });
        Assert.Equal(1400, result.Elixirs.Entries[0].AcquisitionTiming.MedianSeconds);
        Assert.All(result.SituationalItemsBySlot, slot => Assert.Empty(slot.Entries));
    }

    [Fact]
    public void PaidBootRecipeUpgradeAndRevertedPurchaseDoNotCreatePositions()
    {
        var game = Observation(true, Buy(1001, 100, 1), Buy(3006, 200, 2), Buy(1, 300, 3),
            new(400000, 4, "ITEM_DESTROYED", 3006, null, null, false), Buy(3007, 400, 5),
            Buy(4, 450, 6), new(460000, 7, "ITEM_UNDO", null, 4, 0, false),
            Buy(2, 500, 8), Buy(3, 600, 9));
        var result = ChampionPurchaseOrder.Analyze(new(Catalog, [game, game], 120) { MinimumBuildSamples = 2 }, "16.24", 2);
        Assert.Equal(3, Assert.Single(result.SituationalItemsBySlot[0].Entries).ItemId);
        Assert.All(result.SituationalItemsBySlot.Skip(1), slot => Assert.Equal("insufficient_sample", slot.Status));
        Assert.Empty(result.Elixirs.Entries);
    }
}
