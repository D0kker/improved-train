namespace LolAnalyzer.Application.Builds;

public static class TimelinePurchaseProcessor
{
    public static PurchaseSequenceResult Reconstruct(string? patch, IEnumerable<PurchaseTimelineEvent> events, bool timelineComplete)
    {
        ArgumentNullException.ThrowIfNull(events);
        var inventory = new List<int>();
        var steps = new List<PurchaseSequenceStep>();
        foreach (var item in events.OrderBy(x => x.TimestampMilliseconds).ThenBy(x => x.ParticipantId).ThenBy(x => x.EventType, StringComparer.Ordinal))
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
                inventory.OrderBy(value => value).ToArray(), partial));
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
        related = item.BeforeItemId;
        var after = item.AfterItemId ?? item.ItemId;
        if (after.HasValue && !inventory.Remove(after.Value)) partial = true;
        if (item.BeforeItemId is > 0) inventory.Add(item.BeforeItemId.Value);
        else partial = true;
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
