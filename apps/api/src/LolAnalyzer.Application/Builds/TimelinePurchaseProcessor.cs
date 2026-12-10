namespace LolAnalyzer.Application.Builds;

public static class TimelinePurchaseProcessor
{
    // Follow inventory occurrences, so an undo only invalidates the purchase it removes.
    public static PurchaseTimelineEvent[] AnnotateRevertedPurchases(IEnumerable<PurchaseTimelineEvent> events)
    {
        var ordered = events.OrderBy(x => x.TimestampMilliseconds).ThenBy(x => x.SourceOrder).ToArray();
        var inventory = new Dictionary<int, List<int>>();
        for (var index = 0; index < ordered.Length; index++)
        {
            var item = ordered[index];
            if (!inventory.TryGetValue(item.ParticipantId, out var slots))
                inventory[item.ParticipantId] = slots = [];
            if (item.EventType == "ITEM_PURCHASED") slots.Add(index);
            else if (item.EventType is "ITEM_SOLD" or "ITEM_DESTROYED" or "ITEM_UNDO")
            {
                var removed = item.EventType == "ITEM_UNDO" ? item.BeforeItemId ?? item.ItemId : item.ItemId;
                var slot = slots.FindLastIndex(i => ordered[i].ItemId == removed);
                if (slot >= 0)
                {
                    var purchase = slots[slot];
                    if (item.EventType == "ITEM_UNDO")
                        ordered[purchase] = ordered[purchase] with { RevertedBySourceOrder = item.SourceOrder };
                    slots.RemoveAt(slot);
                }
            }
        }
        return ordered;
    }

    public static PurchaseSequenceResult Reconstruct(string? patch, IEnumerable<PurchaseTimelineEvent> events, bool timelineComplete)
    {
        ArgumentNullException.ThrowIfNull(events);
        var inventory = new List<int>();
        var steps = new List<PurchaseSequenceStep>();
        long effectiveOrder = 0;
        foreach (var item in events.OrderBy(x => x.TimestampMilliseconds).ThenBy(x => x.SourceOrder))
        {
            var partial = item.IsPartial;
            int? related = null;
            var action = item.EventType switch
            {
                "ITEM_PURCHASED" => Add(item.ItemId, inventory, ref partial, out related),
                "ITEM_SOLD" or "ITEM_DESTROYED" => Remove(item.ItemId, inventory, ref partial, out related),
                "ITEM_UNDO" => Undo(item, inventory, ref partial, out related),
                "ITEM_TRANSFORM" or "ITEM_UPGRADE" => Transform(item, inventory, ref partial, out related),
                _ => "IGNORED"
            };
            if (action == "IGNORED") continue;
            steps.Add(new PurchaseSequenceStep(item.TimestampMilliseconds, item.ParticipantId, action, item.ItemId, related,
                inventory.OrderBy(value => value).ToArray(), partial, effectiveOrder++));
        }
        return new PurchaseSequenceResult(patch, steps, inventory.OrderBy(value => value).ToArray(), timelineComplete && steps.All(step => !step.IsPartial));
    }

    private static string Add(int? itemId, List<int> inventory, ref bool partial, out int? related)
    {
        related = null;
        if (!itemId.HasValue || itemId <= 0) { partial = true; return "ACQUIRED"; }
        inventory.Add(itemId.Value);
        return "ACQUIRED";
    }

    private static string Remove(int? itemId, List<int> inventory, ref bool partial, out int? related)
    {
        related = null;
        if (!itemId.HasValue || !inventory.Remove(itemId.Value)) partial = true;
        return "REMOVED";
    }

    private static string Undo(PurchaseTimelineEvent item, List<int> inventory, ref bool partial, out int? related)
    {
        // Match-V5 beforeId is removed when undoing a purchase; afterId is
        // restored when undoing a sale. Zero means no item on that side.
        related = item.AfterItemId;
        var removed = item.BeforeItemId ?? item.ItemId;
        if (removed is > 0 && !inventory.Remove(removed.Value)) partial = true;
        if (item.AfterItemId is > 0) inventory.Add(item.AfterItemId.Value);
        if (removed is not > 0 && item.AfterItemId is not > 0) partial = true;
        return "UNDONE";
    }

    private static string Transform(PurchaseTimelineEvent item, List<int> inventory, ref bool partial, out int? related)
    {
        related = item.BeforeItemId;
        if (!item.ItemId.HasValue || item.ItemId <= 0) { partial = true; return "TRANSFORMED"; }
        if (item.BeforeItemId.HasValue && !inventory.Remove(item.BeforeItemId.Value)) partial = true;
        inventory.Add(item.ItemId.Value);
        return item.EventType == "ITEM_UPGRADE" ? "UPGRADED" : "TRANSFORMED";
    }
}
