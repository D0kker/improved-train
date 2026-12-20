using System.Globalization;
using System.Text.Json;
using LolAnalyzer.Application.Builds;

namespace LolAnalyzer.Application.Champions;

public sealed record EquipmentCatalogItem(int ItemId, string Name, string DataVersion, string Kind, IReadOnlyList<int> ComponentIds);
public sealed record EquipmentEvent(long TimestampMilliseconds, long EventId, string EventType, int? ItemId, int? BeforeItemId, int? AfterItemId, bool IsPartial, bool ElixirPurchaseVerified = false);
public sealed record EquipmentObservation(bool Won, bool TimelineComplete, bool HasInitialFrames, bool PurchaseHistoryVerified,
    JsonElement Inventory, IReadOnlyList<EquipmentEvent> InitialEvents, IReadOnlyList<int> PurchasedItemIds, IReadOnlyList<int> ObservedItemIds)
{
    public IReadOnlyList<EquipmentEvent> PurchaseEvents { get; init; } = [];
}
public sealed record EquipmentData(IReadOnlyList<EquipmentCatalogItem> Catalog, IReadOnlyList<EquipmentObservation> Observations, int StartingWindowSeconds)
{
    public int MinimumBuildSamples { get; init; } = 3;
}
public sealed record EquipmentCoverage(int TotalObservations, int EligibleObservations, int UncoveredObservations, int Groups, int ShownEntries);
public sealed record EquipmentSection<T>(string Status, string ObservationType, EquipmentCoverage Coverage, IReadOnlyList<T> Entries);
public sealed record EquipmentItemQuantity(int ItemId, int Quantity, string Name, string DataVersion);
public sealed record StartingBuildInsight(string Key, IReadOnlyList<EquipmentItemQuantity> Items, double FrequencyPercent, InsightResults Results);
public sealed record EquipmentItemInsight(int ItemId, string Name, string DataVersion, string Stage, double FrequencyPercent, InsightResults Results);
public sealed record ChampionEquipmentReport(int StartingWindowSeconds, EquipmentSection<StartingBuildInsight> StartingBuilds,
    EquipmentSection<EquipmentItemInsight> Boots, EquipmentSection<EquipmentItemInsight> Trinkets, EquipmentSection<EquipmentItemInsight> FinalItems);

public static class ChampionEquipmentStatistics
{
    private sealed record Outcome(int Games, int Wins);
    private static InsightResults Results(int games, int wins)
    {
        var (lower, upper) = BuildStatisticsEngine.Wilson(wins, games);
        return new(games, wins, games - wins, games == 0 ? 0 : 100d * wins / games, lower * 100, upper * 100);
    }
    private static double Frequency(int games, int eligible) => eligible == 0 ? 0 : 100d * games / eligible;

    public static ChampionEquipmentReport Calculate(EquipmentData? data, string? patch, int totalObservations)
    {
        var catalog = (data?.Catalog ?? []).Where(x => x.ItemId > 0).GroupBy(x => x.ItemId).ToDictionary(x => x.Key, x => x.First());
        var observations = data?.Observations ?? [];
        var seconds = data?.StartingWindowSeconds ?? 120;
        var boots = new Dictionary<int, int>();
        if (catalog.ContainsKey(1001))
        {
            boots[1001] = 0;
            var changed = true;
            while (changed)
            {
                changed = false;
                foreach (var item in catalog.Values)
                {
                    if (boots.ContainsKey(item.ItemId)) continue;
                    var depths = item.ComponentIds.Where(boots.ContainsKey).Select(id => boots[id]).ToArray();
                    if (depths.Length == 0) continue;
                    boots[item.ItemId] = depths.Min() + 1;
                    changed = true;
                }
            }
        }
        var trinkets = catalog.Values.Where(x => x.Kind == "trinket" && x.ItemId is 3340 or 3363 or 3364)
            .Select(x => x.ItemId).Order().ToArray();
        var starters = new Dictionary<string, (IReadOnlyList<EquipmentItemQuantity> Items, Outcome Outcome)>(StringComparer.Ordinal);
        var bootGroups = new Dictionary<int, Outcome>();
        var trinketGroups = new Dictionary<int, Outcome>();
        var finalGroups = new Dictionary<int, Outcome>();
        int startEligible = 0, bootsEligible = 0, trinketsEligible = 0, finalEligible = 0;
        var startCatalogGap = catalog.Count == 0;
        foreach (var observation in observations)
        {
            var inventoryValid = ValidInventory(observation.Inventory, catalog, out var inventory);
            var purchaseValid = observation.TimelineComplete && observation.PurchaseHistoryVerified;
            if (purchaseValid && boots.Count > 0)
            {
                bootsEligible++;
                foreach (var id in observation.PurchasedItemIds.Distinct().Where(id => boots.TryGetValue(id, out var depth) && depth > 0))
                    Add(bootGroups, id, observation.Won);
            }
            if ((purchaseValid || inventoryValid) && trinkets.Length == 3)
            {
                trinketsEligible++;
                var used = (purchaseValid ? observation.ObservedItemIds : []).Concat(inventoryValid ? inventory : []).Distinct();
                foreach (var id in used.Where(trinkets.Contains)) Add(trinketGroups, id, observation.Won);
            }
            if (inventoryValid && boots.Count > 0)
            {
                finalEligible++;
                foreach (var id in inventory.Distinct().Where(id => catalog[id].Kind == "terminal_recipe_item" && !boots.ContainsKey(id)))
                    Add(finalGroups, id, observation.Won);
            }
            if (!observation.TimelineComplete || !observation.HasInitialFrames || catalog.Count == 0) continue;
            var events = observation.InitialEvents.Where(x => x.TimestampMilliseconds >= 0 && x.TimestampMilliseconds <= seconds * 1000L)
                .OrderBy(x => x.TimestampMilliseconds).ThenBy(x => x.EventId).ToArray();
            var normalized = new List<PurchaseTimelineEvent>();
            var reliable = true;
            foreach (var item in events)
            {
                var ids = new[] { item.ItemId, item.BeforeItemId, item.AfterItemId }.Where(x => x is > 0).Select(x => x!.Value).ToArray();
                if (ids.Any(id => !catalog.ContainsKey(id))) { startCatalogGap = true; reliable = false; break; }
                var trinketEvent = ids.Any(id => catalog[id].Kind == "trinket");
                if (trinketEvent)
                {
                    if (ids.Any(id => catalog[id].Kind != "trinket")) reliable = false;
                    continue;
                }
                if (item.IsPartial || (item.EventType is "ITEM_TRANSFORM" or "ITEM_UPGRADE" && item.BeforeItemId is not > 0))
                { reliable = false; break; }
                normalized.Add(new(item.TimestampMilliseconds, 1, item.EventType, item.ItemId, item.BeforeItemId, false, item.AfterItemId, item.EventId));
            }
            if (!reliable) continue;
            var reconstructed = TimelinePurchaseProcessor.Reconstruct(patch, normalized, true);
            if (!reconstructed.IsComplete || reconstructed.NetItems.Count == 0) continue;
            var items = reconstructed.NetItems.GroupBy(x => x).OrderBy(x => x.Key)
                .Select(x => new EquipmentItemQuantity(x.Key, x.Count(), catalog[x.Key].Name, catalog[x.Key].DataVersion)).ToArray();
            var key = string.Join(',', items.Select(x => x.ItemId.ToString(CultureInfo.InvariantCulture) + ":" + x.Quantity.ToString(CultureInfo.InvariantCulture)));
            startEligible++;
            if (starters.TryGetValue(key, out var existing)) starters[key] = (items, new(existing.Outcome.Games + 1, existing.Outcome.Wins + (observation.Won ? 1 : 0)));
            else starters[key] = (items, new(1, observation.Won ? 1 : 0));
        }
        EquipmentSection<T> Section<T>(IReadOnlyList<T> entries, int eligible, int groups, string type, bool catalogAvailable, bool timeline)
            => new(!catalogAvailable ? "catalog_unavailable" : eligible == 0 ? timeline && totalObservations > 0 ? "insufficient_timeline" : "empty" : groups == 0 ? "empty" : "available",
                type, new(totalObservations, eligible, Math.Max(0, totalObservations - eligible), groups, entries.Count), entries);
        EquipmentItemInsight[] Items(Dictionary<int, Outcome> groups, int eligible, int limit, Func<int, string> stage) => groups
            .Select(x => new EquipmentItemInsight(x.Key, catalog[x.Key].Name, catalog[x.Key].DataVersion, stage(x.Key), Frequency(x.Value.Games, eligible), Results(x.Value.Games, x.Value.Wins)))
            .OrderByDescending(x => x.Results.Games).ThenByDescending(x => x.Results.WilsonLower95).ThenByDescending(x => x.Results.WinRate).ThenBy(x => x.ItemId).Take(limit).ToArray();
        var starting = starters.Select(x => new StartingBuildInsight(x.Key, x.Value.Items, Frequency(x.Value.Outcome.Games, startEligible), Results(x.Value.Outcome.Games, x.Value.Outcome.Wins)))
            .OrderByDescending(x => x.Results.Games).ThenByDescending(x => x.Results.WilsonLower95).ThenByDescending(x => x.Results.WinRate).ThenBy(x => x.Key, StringComparer.Ordinal).Take(2).ToArray();
        foreach (var id in trinkets) trinketGroups.TryAdd(id, new(0, 0));
        return new(seconds,
            Section(starting, startEligible, starters.Count, "initial_inventory_at_window_end", catalog.Count > 0 && (!startCatalogGap || startEligible > 0), true),
            Section(Items(bootGroups, bootsEligible, 2, id => boots[id] > 1 ? "upgrade" : "standard"), bootsEligible, bootGroups.Count, "verified_purchase", boots.Count > 0, true),
            Section(Items(trinketGroups, trinketsEligible, 3, _ => "trinket"), trinketsEligible, trinkets.Length, "observed_usage", trinkets.Length == 3, false),
            Section(Items(finalGroups, finalEligible, 8, _ => "completed"), finalEligible, finalGroups.Count, "final_inventory", catalog.Count > 0 && boots.Count > 0, false));
    }
    private static void Add(Dictionary<int, Outcome> groups, int id, bool won)
    {
        var old = groups.GetValueOrDefault(id, new(0, 0));
        groups[id] = new(old.Games + 1, old.Wins + (won ? 1 : 0));
    }
    private static bool ValidInventory(JsonElement value, Dictionary<int, EquipmentCatalogItem> catalog, out int[] items)
    {
        var valid = new List<int>();
        items = [];
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != 7) return false;
        foreach (var slot in value.EnumerateArray())
        {
            if (slot.ValueKind == JsonValueKind.Null) continue;
            if (slot.ValueKind != JsonValueKind.Number || !slot.TryGetInt32(out var id) || id < 0) return false;
            if (id == 0) continue;
            if (!catalog.ContainsKey(id)) return false;
            valid.Add(id);
        }
        items = valid.ToArray();
        return true;
    }
}
