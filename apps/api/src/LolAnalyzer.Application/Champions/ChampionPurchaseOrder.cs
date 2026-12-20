using LolAnalyzer.Application.Builds;

namespace LolAnalyzer.Application.Champions;

public sealed record AcquisitionTiming(double MedianSeconds, double P25Seconds, double P75Seconds);
public sealed record PurchaseComponent(int ItemId, string Name, string DataVersion, AcquisitionTiming AcquisitionTiming);
public sealed record AcquisitionItem(int ItemId, string Name, string DataVersion, AcquisitionTiming AcquisitionTiming,
    IReadOnlyList<PurchaseComponent> PurchaseComponents);
public sealed record CoreBuildInsight(IReadOnlyList<AcquisitionItem> Items, int Games, double PickRate, double WinRate, double WilsonLower95);
public sealed record PurchaseOrderInsight(string Status, EquipmentCoverage Coverage, CoreBuildInsight? CoreBuild,
    IReadOnlyList<AcquisitionItem> PurchaseOrder);

public static class ChampionPurchaseOrder
{
    private sealed class Acquisition(int id, long timestamp)
    {
        public int Id { get; } = id;
        public long Timestamp { get; } = timestamp;
        public List<Acquisition> Components { get; } = [];
    }
    private sealed record Sample(bool Won, Acquisition[] Core, Acquisition[] Route, int CoreEnd);

    public static PurchaseOrderInsight Calculate(EquipmentData? data, string? patch, int total)
    {
        var minimum = data?.MinimumBuildSamples ?? 3;
        var catalog = (data?.Catalog ?? []).ToDictionary(x => x.ItemId);
        var boots = new HashSet<int> { 1001 };
        while (catalog.Values.Any(item => item.ComponentIds.Any(boots.Contains) && boots.Add(item.ItemId))) { }
        var samples = (data?.Observations ?? []).Select(Replay).OfType<Sample>().ToArray();
        var groups = samples.GroupBy(x => (x.Core[0].Id, x.Core[1].Id, x.Core[2].Id))
            .Select(g => new { Key = g.Key, Rows = g.ToArray(), Wins = g.Count(x => x.Won) })
            .Select(g => new { g.Key, g.Rows, g.Wins, Lower = BuildStatisticsEngine.Wilson(g.Wins, g.Rows.Length).Lower })
            .OrderByDescending(g => g.Rows.Length).ThenByDescending(g => g.Lower)
            .ThenByDescending(g => g.Wins).ThenBy(g => g.Key).ToArray();
        var best = groups.FirstOrDefault();
        var available = best is not null && best.Rows.Length >= minimum;
        var coverage = new EquipmentCoverage(total, samples.Length, Math.Max(0, total - samples.Length), groups.Length, available ? 1 : 0);
        if (best is null || !available) return new("insufficient_sample", coverage, null, []);

        var core = Enumerable.Range(0, 3).Select(i => Describe(best.Rows.Select(row => row.Core[i]).ToArray())).ToArray();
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
        return new("available", coverage, new(core, best.Rows.Length, 100d * best.Rows.Length / samples.Length,
            100d * best.Wins / best.Rows.Length, best.Lower * 100), order);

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
            if (!observation.TimelineComplete || !observation.PurchaseHistoryVerified || !observation.HasInitialFrames)
                return null;
            var events = observation.PurchaseEvents.OrderBy(e => e.TimestampMilliseconds).ThenBy(e => e.EventId).ToArray();
            var normalized = new List<PurchaseTimelineEvent>();
            foreach (var e in events)
            {
                var ids = new[] { e.ItemId, e.BeforeItemId, e.AfterItemId }.OfType<int>().Where(id => id > 0).ToArray();
                if (ids.Length == 0 || ids.Any(id => !catalog.ContainsKey(id))) return null;
                if (ids.All(id => catalog[id].Kind is "trinket" or "consumable")) continue;
                if (e.IsPartial || ids.Any(id => catalog[id].Kind == "trinket") ||
                    (e.EventType is "ITEM_TRANSFORM" or "ITEM_UPGRADE" && e.BeforeItemId is not > 0)) return null;
                normalized.Add(new(e.TimestampMilliseconds, 1, e.EventType, e.ItemId, e.BeforeItemId, false, e.AfterItemId, e.EventId));
            }
            // Free and quest items can produce destruction events without a purchase.
            // Ignore only unmatched non-final removals, preserving the provenance of
            // every finished item and never inferring a purchase from destruction.
            var reconstruction = TimelinePurchaseProcessor.Reconstruct(patch, normalized, true);
            if (reconstruction.Steps.Any(step => step.IsPartial &&
                (step.Action != "REMOVED" || step.ItemId is not int id || Final(id)))) return null;

            var annotated = TimelinePurchaseProcessor.AnnotateRevertedPurchases(normalized);
            var undone = annotated.Where(e => e.RevertedBySourceOrder.HasValue)
                .Select(e => e.RevertedBySourceOrder!.Value).ToHashSet();
            var holdings = new List<(int PhysicalId, Acquisition Item)>();
            var route = new List<Acquisition>();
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
                if (core is null)
                {
                    var finals = holdings.Select(slot => slot.Item).Where(x => Final(x.Id))
                        .OrderBy(route.IndexOf).Take(3).ToArray();
                    if (finals.Length == 3 && finals.Select(x => x.Id).Distinct().Count() == 3) core = finals;
                }
            }
            if (core is null) return null;
            var coreItems = core.ToHashSet(ReferenceEqualityComparer.Instance);
            var lastCore = route.FindIndex(item => ReferenceEquals(item, core[^1]));
            var principal = route.Take(lastCore + 1).Where(x => !Final(x.Id) || coreItems.Contains(x))
                .Concat(route.Skip(lastCore + 1)).Take(6).ToArray();
            return new(observation.Won, core, principal, Array.IndexOf(principal, core[^1]) + 1);
        }

        bool Final(int id) => catalog[id].Kind == "terminal_recipe_item" && !boots.Contains(id);
    }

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
