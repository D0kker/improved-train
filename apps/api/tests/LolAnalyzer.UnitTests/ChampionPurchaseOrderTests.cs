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
        new(1001, "Boots", "16.24.1", "component_or_upgradeable", [])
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
}
