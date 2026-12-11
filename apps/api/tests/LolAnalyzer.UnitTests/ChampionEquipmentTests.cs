using System.Text.Json;
using LolAnalyzer.Application.Champions;
using Xunit;

namespace LolAnalyzer.UnitTests;

public sealed class ChampionEquipmentTests
{
    public static readonly EquipmentCatalogItem[] Catalog = [
        new(1001, "Boots", "16.24.1", "component_or_upgradeable", []),
        new(3006, "Boots one", "16.24.1", "component_or_upgradeable", [1001]),
        new(3047, "Boots two", "16.24.1", "terminal_recipe_item", [1001]),
        new(3172, "Boots upgrade", "16.24.1", "terminal_recipe_item", [3006]),
        new(3340, "Ward", "16.24.1", "trinket", []), new(3363, "Far", "16.24.1", "trinket", []), new(3364, "Lens", "16.24.1", "trinket", []),
        new(1055, "Starter", "16.24.1", "standalone", []), new(2003, "Potion", "16.24.1", "consumable", []),
        new(1036, "Component", "16.24.1", "component_or_upgradeable", []),
        new(3031, "Complete", "16.24.1", "terminal_recipe_item", [1036])];
    public static EquipmentObservation Observation(bool won = true, int[]? inventory = null, EquipmentEvent[]? events = null,
        int[]? purchased = null, int[]? used = null) => new(won, true, true, true,
            JsonSerializer.SerializeToElement(inventory ?? [3031, 3031, 3006, 3340, 1055, 2003, 0]),
            events ?? [Event(1, "ITEM_PURCHASED", 1055), Event(2, "ITEM_PURCHASED", 2003)], purchased ?? [3006], used ?? [3340]);
    public static EquipmentEvent Event(long order, string type, int? id, int? before = null, int? after = null, long timestamp = 1000) => new(timestamp, order, type, id, before, after, false);
    public static ChampionEquipmentReport Calculate(params EquipmentObservation[] observations) => ChampionEquipmentStatistics.Calculate(new(Catalog, observations, 120), "16.24", observations.Length);

    [Fact]
    public void StartingCombinationsKeepQuantitiesUndoSalesAndWindowBoundaries()
    {
        var one = Observation(events: [Event(1, "ITEM_PURCHASED", 1055), Event(2, "ITEM_PURCHASED", 2003), Event(3, "ITEM_PURCHASED", 2003),
            Event(4, "ITEM_UNDO", null, 2003, 0), Event(5, "ITEM_PURCHASED", 3340), Event(6, "ITEM_PURCHASED", 2003, timestamp: 120001)]);
        var two = Observation(false, events: [Event(1, "ITEM_PURCHASED", 1055), Event(2, "ITEM_PURCHASED", 2003), Event(3, "ITEM_PURCHASED", 2003)]);
        var report = Calculate(one, two);
        Assert.Equal(2, report.StartingBuilds.Entries.Count);
        Assert.Equal([1, 2], report.StartingBuilds.Entries.Select(x => x.Items.Single(i => i.ItemId == 2003).Quantity).Order());
        Assert.All(report.StartingBuilds.Entries, x => { Assert.Equal(50, x.FrequencyPercent); Assert.DoesNotContain(x.Items, i => i.ItemId == 3340); });
        var sold = Calculate(Observation(events: [Event(1, "ITEM_PURCHASED", 1055), Event(2, "ITEM_PURCHASED", 2003), Event(3, "ITEM_SOLD", 2003)]));
        Assert.Single(sold.StartingBuilds.Entries[0].Items);
        var restored = Calculate(Observation(events: [Event(1, "ITEM_PURCHASED", 1055), Event(2, "ITEM_SOLD", 1055), Event(3, "ITEM_UNDO", null, 0, 1055)]));
        Assert.Equal(1055, restored.StartingBuilds.Entries[0].Items[0].ItemId);
    }

    [Fact]
    public void ReconstructsDestructionAndExplicitTransformButRejectsUnexplainedInventory()
    {
        var transformed = Calculate(Observation(events: [Event(1, "ITEM_PURCHASED", 1001), Event(2, "ITEM_TRANSFORM", 3006, 1001), Event(3, "ITEM_PURCHASED", 2003), Event(4, "ITEM_DESTROYED", 2003)]));
        Assert.Equal(3006, Assert.Single(transformed.StartingBuilds.Entries[0].Items).ItemId);
        foreach (var events in new[] {
            new[] { Event(1, "ITEM_SOLD", 1055) },
            new[] { Event(1, "ITEM_TRANSFORM", 3006) },
            new[] { Event(1, "ITEM_PURCHASED", 99999) },
            new[] { Event(1, "ITEM_PURCHASED", 1055) with { IsPartial = true } } })
            Assert.Equal(0, Calculate(Observation(events: events)).StartingBuilds.Coverage.EligibleObservations);
    }

    [Fact]
    public void EachSourceHasAnIndependentDenominatorAndCountsEachItemOnce()
    {
        var invalidInventory = Observation(false, inventory: [3031]) with { TimelineComplete = false };
        var report = Calculate(Observation(purchased: [1001, 3006, 3006, 3047], used: [3340, 3364]), invalidInventory);
        Assert.Equal(1, report.StartingBuilds.Coverage.EligibleObservations);
        Assert.Equal(1, report.Boots.Coverage.EligibleObservations);
        Assert.Equal(1, report.Trinkets.Coverage.EligibleObservations);
        Assert.Equal(1, report.FinalItems.Coverage.EligibleObservations);
        Assert.Equal(1, report.FinalItems.Coverage.UncoveredObservations);
        Assert.All(report.Boots.Entries, x => { Assert.Equal(1, x.Results.Games); Assert.Equal(100, x.FrequencyPercent); });
        Assert.Equal(200, report.Boots.Entries.Sum(x => x.FrequencyPercent));
        Assert.DoesNotContain(report.Boots.Entries, x => x.ItemId == 1001);
        Assert.Equal(3031, Assert.Single(report.FinalItems.Entries).ItemId);
        Assert.Equal(1, report.FinalItems.Entries[0].Results.Games);
    }

    [Fact]
    public void FreeTrinketInventoryProvesUsageWithoutPretendingPurchaseAndShowsUnusedTypes()
    {
        var report = Calculate(Observation(purchased: [], used: []) with { TimelineComplete = false });
        Assert.Equal(0, report.Boots.Coverage.EligibleObservations);
        Assert.Equal(1, report.Trinkets.Coverage.EligibleObservations);
        Assert.Equal("observed_usage", report.Trinkets.ObservationType);
        Assert.Equal(3, report.Trinkets.Entries.Count);
        Assert.Equal(1, report.Trinkets.Entries.Single(x => x.ItemId == 3340).Results.Games);
        Assert.Equal(0, report.Trinkets.Entries.Single(x => x.ItemId == 3364).Results.Games);
    }

    [Fact]
    public void PopularityComesBeforeWinRateWithStableLimitsAndSharedWilson()
    {
        var items = Enumerable.Range(5000, 12).Select(id => new EquipmentCatalogItem(id, "Complete", "16.24.1", "terminal_recipe_item", [1036])).ToArray();
        var observations = Enumerable.Range(0, 3).Select(_ => Observation(false, inventory: [5000, 5001, 5002, 5003, 5004, 5005, 5006], purchased: [3006], events: [Event(1, "ITEM_PURCHASED", 1055)]))
            .Concat([Observation(inventory: [5007, 5008, 5009, 5010, 5011, 0, 0], purchased: [3047, 3172], events: [Event(1, "ITEM_PURCHASED", 2003)]), Observation(events: [Event(1, "ITEM_PURCHASED", 1036)])]).ToArray();
        var report = ChampionEquipmentStatistics.Calculate(new(Catalog.Concat(items).ToArray(), observations, 120), "16.24", observations.Length);
        Assert.Equal(2, report.StartingBuilds.Entries.Count); Assert.Equal(2, report.Boots.Entries.Count);
        Assert.Equal(3, report.Trinkets.Entries.Count); Assert.Equal(8, report.FinalItems.Entries.Count);
        Assert.Equal(5000, report.FinalItems.Entries[0].ItemId);
        Assert.Equal(0, report.FinalItems.Entries[0].Results.WinRate);
        var first = report.StartingBuilds.Entries[0];
        var expected = TierListStatistics.CalculateChampion(new(1, "Fixture", "TOP", first.Results.Games, first.Results.Wins));
        Assert.Equal(expected.WilsonLower95, first.Results.WilsonLower95);
        Assert.Equal(60, first.FrequencyPercent);
    }

    [Fact]
    public void WindowIsConfigurableAndUpgradedBootsNeverEnterFinalItems()
    {
        var observation = Observation(inventory: [3172, 3031, 0, 0, 0, 0, 0], purchased: [3172],
            events: [Event(1, "ITEM_PURCHASED", 1055), Event(2, "ITEM_PURCHASED", 2003, timestamp: 90000)]);
        var report = ChampionEquipmentStatistics.Calculate(new(Catalog, [observation], 60), "16.24", 1);
        Assert.Equal(60, report.StartingWindowSeconds);
        Assert.Equal(1055, Assert.Single(report.StartingBuilds.Entries[0].Items).ItemId);
        Assert.Equal("upgrade", report.Boots.Entries[0].Stage);
        Assert.Equal(3031, Assert.Single(report.FinalItems.Entries).ItemId);
    }

    [Fact]
    public void MissingCatalogMalformedInventoryAndIncompleteFramesDoNotInventStatistics()
    {
        var report = ChampionEquipmentStatistics.Calculate(new([], [Observation()], 120), "16.24", 1);
        Assert.Equal("catalog_unavailable", report.StartingBuilds.Status);
        Assert.Empty(report.Boots.Entries); Assert.Empty(report.FinalItems.Entries);
        var uncovered = Calculate(Observation() with { HasInitialFrames = false, Inventory = JsonSerializer.SerializeToElement(new { invalid = true }) });
        Assert.Equal("insufficient_timeline", uncovered.StartingBuilds.Status);
        Assert.Equal(0, uncovered.FinalItems.Coverage.EligibleObservations);
        var empty = Calculate();
        Assert.Equal(3, empty.Trinkets.Entries.Count);
        Assert.All(empty.Trinkets.Entries, x => Assert.True(double.IsFinite(x.Results.WilsonLower95)));
        Assert.Equal(0, empty.FinalItems.Coverage.TotalObservations);
    }
}
