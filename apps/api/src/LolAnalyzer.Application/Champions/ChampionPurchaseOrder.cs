using LolAnalyzer.Application.Builds;

namespace LolAnalyzer.Application.Champions;

public sealed record AcquisitionTiming(double MedianSeconds, double P25Seconds, double P75Seconds);
public sealed record PurchaseComponent(int ItemId, string Name, string DataVersion, AcquisitionTiming AcquisitionTiming);
public sealed record AcquisitionItem(int ItemId, string Name, string DataVersion, AcquisitionTiming AcquisitionTiming,
    IReadOnlyList<PurchaseComponent> PurchaseComponents);
public sealed record CoreBuildInsight(IReadOnlyList<AcquisitionItem> Items, int Games, double PickRate, double WinRate, double WilsonLower95);
public sealed record PurchaseOrderInsight(string Status, EquipmentCoverage Coverage, CoreBuildInsight? CoreBuild,
    IReadOnlyList<AcquisitionItem> PurchaseOrder);

public sealed record TimedEquipmentInsight(int ItemId, string Name, string DataVersion, double FrequencyPercent,
    InsightResults Results, AcquisitionTiming AcquisitionTiming);
public sealed record SituationalSlotInsight(int Position, string Status, EquipmentCoverage Coverage, IReadOnlyList<TimedEquipmentInsight> Entries);
public sealed record ChampionPurchaseAnalysis(PurchaseOrderInsight PurchaseBuild, IReadOnlyList<SituationalSlotInsight> SituationalItemsBySlot,
    EquipmentSection<TimedEquipmentInsight> Elixirs);

public static class ChampionPurchaseOrder
{
    private sealed class Acquisition(int id, long timestamp)
    {
        public int Id { get; } = id;
        public long Timestamp { get; } = timestamp;
        public List<Acquisition> Components { get; } = [];
    }
    private sealed record Sample(bool Won, Acquisition[]? Core, Acquisition[] Route, int CoreEnd, Acquisition[] Completed);
    private sealed record ElixirSample(bool Won, Acquisition[] Purchases);

    public static PurchaseOrderInsight Calculate(EquipmentData? data, string? patch, int total) => Analyze(data, patch, total).PurchaseBuild;

    public static ChampionPurchaseAnalysis Analyze(EquipmentData? data, string? patch, int total)
    {
        var minimum = data?.MinimumBuildSamples ?? 3;
        var catalog = (data?.Catalog ?? []).ToDictionary(x => x.ItemId);
        var boots = new HashSet<int> { 1001 };
        while (catalog.Values.Any(item => item.ComponentIds.Any(boots.Contains) && boots.Add(item.ItemId))) { }
        var elixirIds = catalog.Values.Where(IsTraditionalElixir).Select(x => x.ItemId).ToHashSet();
        var elixirSamples = new List<ElixirSample>();
        var samples = (data?.Observations ?? []).Select(Replay).OfType<Sample>().ToArray();
        var slots = Enumerable.Range(4, 3).Select(position =>
        {
            var observations = samples.Where(row => row.Completed.Length >= position)
                .Select(row => (row.Won, Item: row.Completed[position - 1])).ToArray();
            var section = Summarize(observations, observations.Length, "completed_purchase_position", 4);
            return new SituationalSlotInsight(position, section.Status, section.Coverage, section.Entries);
        }).ToArray();
        var elixirs = Summarize(elixirSamples.SelectMany(row => row.Purchases.Select(item => (row.Won, Item: item))),
            elixirSamples.Count, "verified_elixir_purchase", 3);
        var coreSamples = samples.Where(x => x.Core is not null).ToArray();
        var groups = coreSamples.GroupBy(x => (x.Core![0].Id, x.Core[1].Id, x.Core[2].Id))
            .Select(g => new { Key = g.Key, Rows = g.ToArray(), Wins = g.Count(x => x.Won) })
            .Select(g => new { g.Key, g.Rows, g.Wins, Lower = BuildStatisticsEngine.Wilson(g.Wins, g.Rows.Length).Lower })
            .OrderByDescending(g => g.Rows.Length).ThenByDescending(g => g.Lower)
            .ThenByDescending(g => g.Wins).ThenBy(g => g.Key).ToArray();
        var best = groups.FirstOrDefault();
        var available = best is not null && best.Rows.Length >= minimum;
        var coverage = new EquipmentCoverage(total, coreSamples.Length, Math.Max(0, total - coreSamples.Length), groups.Length, available ? 1 : 0);
        if (best is null || !available) return new(new("insufficient_sample", coverage, null, []), slots, elixirs);

        var core = Enumerable.Range(0, 3).Select(i => Describe(best.Rows.Select(row => row.Core![i]).ToArray())).ToArray();
        var prefix = best.Rows.GroupBy(row => string.Join(',', row.Route.Take(row.CoreEnd).Select(item => item.Id)))
            .Where(group => group.Count() >= minimum).OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key, StringComparer.Ordinal).FirstOrDefault();
        // The core itself is a verified path even if no starter/boot placement
        // repeats often enough. Only extend an observed principal prefix.
        var order = new List<AcquisitionItem>();
        if (prefix is null) order.AddRange(core);
        if (prefix is not null)
        {
            var cohort = prefix.ToArray();
            for (var i = 0; i < cohort[0].CoreEnd; i++)
                order.Add(Describe(cohort.Select(row => row.Route[i]).ToArray()));
            while (order.Count < 6)
            {
                var index = order.Count;
                var next = cohort.Where(row => row.Route.Length > index).GroupBy(row => row.Route[index].Id)
                    .Where(group => group.Count() >= minimum).OrderByDescending(group => group.Count())
                    .ThenBy(group => group.Key).FirstOrDefault();
                if (next is null) break;
                cohort = next.ToArray();
                order.Add(Describe(cohort.Select(row => row.Route[index]).ToArray()));
            }
        }
        return new(new("available", coverage, new(core, best.Rows.Length, 100d * best.Rows.Length / coreSamples.Length,
            100d * best.Wins / best.Rows.Length, best.Lower * 100), order), slots, elixirs);

        EquipmentSection<TimedEquipmentInsight> Summarize(IEnumerable<(bool Won, Acquisition Item)> observations,
            int eligible, string type, int limit)
        {
            var groups = observations.GroupBy(x => x.Item.Id).ToArray();
            var entries = groups.Where(group => group.Count() >= minimum).Select(group =>
            {
                int games = group.Count(), wins = group.Count(x => x.Won);
                var (lower, upper) = BuildStatisticsEngine.Wilson(wins, games);
                var item = catalog[group.Key];
                return new TimedEquipmentInsight(item.ItemId, item.Name, item.DataVersion, 100d * games / eligible,
                    new(games, wins, games - wins, 100d * wins / games, 100 * lower, 100 * upper),
                    Timing(group.Select(x => x.Item)));
            }).OrderByDescending(x => x.Results.Games).ThenByDescending(x => x.Results.WilsonLower95)
                .ThenBy(x => x.ItemId).Take(limit).ToArray();
            return new(entries.Length > 0 ? "available" : "insufficient_sample", type,
                new(total, eligible, Math.Max(0, total - eligible), groups.Length, entries.Length), entries);
        }

        AcquisitionItem Describe(Acquisition[] acquisitions)
        {
            var item = catalog[acquisitions[0].Id];
            var components = acquisitions[0].Components;
            var consistent = acquisitions.All(x => x.Components.Select(c => c.Id).SequenceEqual(components.Select(c => c.Id)));
            return new(item.ItemId, item.Name, item.DataVersion, Timing(acquisitions),
                consistent ? components.Select((component, index) =>
                {
                    var entry = catalog[component.Id];
                    return new PurchaseComponent(entry.ItemId, entry.Name, entry.DataVersion,
                        Timing(acquisitions.Select(x => x.Components[index])));
                }).ToArray() : []);
        }

        Sample? Replay(EquipmentObservation observation)
        {
            if (!observation.TimelineComplete || !observation.PurchaseHistoryVerified) return null;
            var events = observation.PurchaseEvents.OrderBy(e => e.TimestampMilliseconds).ThenBy(e => e.EventId).ToArray();
            if (elixirIds.Count > 0)
            {
                var purchases = events.Where(e => e is { EventType: "ITEM_PURCHASED", IsPartial: false, ElixirPurchaseVerified: true, ItemId: int id }
                        && e.TimestampMilliseconds >= 0 && elixirIds.Contains(id))
                    .DistinctBy(e => e.ItemId).Select(e => new Acquisition(e.ItemId!.Value, e.TimestampMilliseconds)).ToArray();
                if (purchases.Length > 0) elixirSamples.Add(new(observation.Won, purchases));
            }
            if (!observation.HasInitialFrames) return null;
            var normalized = new List<PurchaseTimelineEvent>();
            foreach (var e in events)
            {
                var ids = new[] { e.ItemId, e.BeforeItemId, e.AfterItemId }.OfType<int>().Where(id => id > 0).ToArray();
                if (ids.Length == 0 || ids.Any(id => !catalog.ContainsKey(id))) return null;
                if (ids.All(id => catalog[id].Kind is "trinket" or "consumable")) continue;
                if (e.IsPartial || e.TimestampMilliseconds < 0 || ids.Any(id => catalog[id].Kind == "trinket") ||
                    (e.EventType is "ITEM_PURCHASED" or "ITEM_TRANSFORM" or "ITEM_UPGRADE" && e.ItemId is not > 0) ||
                    (e.EventType is "ITEM_TRANSFORM" or "ITEM_UPGRADE" && e.BeforeItemId is not > 0)) return null;
                normalized.Add(new(e.TimestampMilliseconds, 1, e.EventType, e.ItemId, e.BeforeItemId, false, e.AfterItemId, e.EventId));
            }
            var annotated = TimelinePurchaseProcessor.AnnotateRevertedPurchases(normalized);
            var undone = annotated.Where(e => e.RevertedBySourceOrder.HasValue)
                .Select(e => e.RevertedBySourceOrder!.Value).ToHashSet();
            var holdings = new List<(int PhysicalId, Acquisition Item)>();
            var route = new List<Acquisition>();
            var completed = new List<Acquisition>(6);
            Acquisition[]? core = null;
            foreach (var batch in annotated.GroupBy(e => e.TimestampMilliseconds))
            {
                var removed = new List<Acquisition>();
                var purchasedInBatch = new List<Acquisition>();
                foreach (var e in batch)
                {
                    if (e.EventType == "ITEM_UNDO")
                    {
                        // A recipe undo can restore multiple consumed occurrences without identifying them.
                        if (!undone.Contains(e.SourceOrder) || e.AfterItemId is > 0) return null;
                        continue;
                    }
                    if (e.RevertedBySourceOrder.HasValue)
                    {
                        if (catalog[e.ItemId!.Value].ComponentIds.Count > 0 && batch.Any(x => x.EventType == "ITEM_DESTROYED")) return null;
                        continue;
                    }
                    if (e.EventType == "ITEM_PURCHASED" && e.ItemId is int purchased)
                    {
                        var item = new Acquisition(purchased, e.TimestampMilliseconds);
                        holdings.Add((purchased, item));
                        purchasedInBatch.Add(item);
                        if (Final(purchased) || boots.Contains(purchased) || (route.Count == 0 && e.TimestampMilliseconds <= 120000 && catalog[purchased].Kind == "standalone"))
                            route.Add(item);
                    }
                    else
                    {
                        var transform = e.EventType is "ITEM_TRANSFORM" or "ITEM_UPGRADE";
                        var id = transform ? e.BeforeItemId : e.ItemId;
                        var index = holdings.FindLastIndex(x => x.PhysicalId == id);
                        if (index < 0)
                        {
                            if (e.EventType == "ITEM_DESTROYED" && id is int missing && !Final(missing)) continue;
                            return null;
                        }
                        var old = holdings[index].Item;
                        holdings.RemoveAt(index);
                        if (e.EventType == "ITEM_DESTROYED") removed.Add(old);
                        if (transform && e.ItemId is int upgraded)
                        {
                            var replacement = Final(old.Id) || boots.Contains(old.Id)
                                ? old : new Acquisition(upgraded, e.TimestampMilliseconds);
                            holdings.Insert(index, (upgraded, replacement));
                            // Keep the observed purchase identity for an automatic upgrade.
                            if (!ReferenceEquals(replacement, old) && Final(upgraded)) route.Add(replacement);
                        }
                        // Until the core exists, drop items that did not survive to its completion.
                        else if (core is null && Final(old.Id)) route.Remove(old);
                    }
                }
                foreach (var component in removed.OrderBy(item => item.Timestamp))
                {
                    var candidates = purchasedInBatch.Where(item =>
                        catalog[item.Id].ComponentIds.Count(id => id == component.Id) >
                        item.Components.Count(part => part.Id == component.Id)).ToArray();
                    if (candidates.Length == 1) candidates[0].Components.Add(component);
                }
                foreach (var item in purchasedInBatch)
                {
                    if (completed.Count == 6) break;
                    // A recipe upgrade of already completed boots is the same slot.
                    if (Final(item.Id) || (FinishedBoot(item.Id) && !item.Components.Any(part => FinishedBoot(part.Id))))
                        completed.Add(item);
                }
                if (core is null)
                {
                    var finals = holdings.Select(slot => slot.Item).Where(x => Final(x.Id))
                        .OrderBy(route.IndexOf).Take(3).ToArray();
                    if (finals.Length == 3 && finals.Select(x => x.Id).Distinct().Count() == 3) core = finals;
                }
            }
            if (core is null) return new(observation.Won, null, [], 0, completed.ToArray());
            var coreItems = core.ToHashSet(ReferenceEqualityComparer.Instance);
            var lastCore = route.FindIndex(item => ReferenceEquals(item, core[^1]));
            var principal = route.Take(lastCore + 1).Where(x => !Final(x.Id) || coreItems.Contains(x))
                .Concat(route.Skip(lastCore + 1)).Take(6).ToArray();
            return new(observation.Won, core, principal, Array.IndexOf(principal, core[^1]) + 1, completed.ToArray());
        }

        bool FinishedBoot(int id) => id != 1001 && boots.Contains(id);
        bool Final(int id) => catalog[id].Kind == "terminal_recipe_item" && !boots.Contains(id);
    }

    private static bool IsTraditionalElixir(EquipmentCatalogItem item) => item.Kind == "consumable" &&
        (item.ItemId, item.Name) is (2138, "Elixir of Iron") or (2139, "Elixir of Sorcery") or (2140, "Elixir of Wrath");

    private static AcquisitionTiming Timing(IEnumerable<Acquisition> observations)
    {
        var times = observations.Select(x => x.Timestamp / 1000d).Order().ToArray();
        double Percentile(double p)
        {
            var index = (times.Length - 1) * p;
            var lower = (int)index;
            return times[lower] + (times[(int)Math.Ceiling(index)] - times[lower]) * (index - lower);
        }
        return new(Percentile(.5), Percentile(.25), Percentile(.75));
    }
}
