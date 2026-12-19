namespace LolAnalyzer.Application.Champions;

// These internal records deliberately contain no player or match identifiers.
// The data source groups events by match/participant before removing those keys.
public sealed record SkillOrderEvent(long TimestampMilliseconds, long EventId, long? SourceOrder, int? SkillSlot, string? LevelUpType);
public sealed record SkillOrderObservation(bool Won, bool TimelineComplete, int? FinalLevel, IReadOnlyList<SkillOrderEvent> Events);
public sealed record SkillOrderData(IReadOnlyList<SkillOrderObservation> Observations);
public sealed record SkillOrderStep(int Position, int? ChampionLevel, string Ability, int Rank);
public sealed record SkillOrderCoverage(int TotalObservations, int TimelineObservations, int ValidObservations, int CompleteObservations, int ExcludedObservations);
public sealed record SkillOrderReport(string Status, IReadOnlyList<string> Priority, IReadOnlyList<SkillOrderStep> Sequence,
    double? WinRate, double? PickRate, int EligibleObservations, int Observations, int Wins, SkillOrderCoverage Coverage,
    bool IsComplete, string Axis, string Selection, int PrefixLength);

public static class ChampionSkillOrderStatistics
{
    public const int MinimumConfigurationObservations = 2;
    private static readonly string[] Abilities = ["Q", "W", "E", "R"];
    // Profiles are opt-in: a standard rank budget must never be assumed for an
    // arbitrary champion (automatic ranks, transformations and extra points).
    private static bool HasSupportedProfile(int championId, string? patch) => patch == "16.24" && championId is 45 or 99 or 804;
    private sealed record ValidObservation(bool Won, int[] Slots);

    public static SkillOrderReport Calculate(SkillOrderData? data, int championId, int totalObservations, string? patch = "16.24")
    {
        var observations = data?.Observations ?? [];
        var total = Math.Max(Math.Max(0, totalObservations), observations.Count);
        var timelineCount = observations.Count(x => x.TimelineComplete);
        var valid = HasSupportedProfile(championId, patch)
            ? observations.Select(Reconstruct).Where(x => x is not null).Cast<ValidObservation>().ToArray()
            : [];
        var completeCount = valid.Count(x => x.Slots.Length == 18);
        var coverage = new SkillOrderCoverage(total, timelineCount, valid.Length, completeCount, total - valid.Length);
        var complete = MostFrequent(valid.Where(x => x.Slots.Length == 18).ToArray(), 18);
        if (complete is not null)
            return Report(complete.Value.Key, complete.Value.Matches, completeCount, coverage, true);

        // Conditional denominators address right censoring: games ending before
        // the chosen horizon neither vote for a fabricated suffix nor count as a
        // different configuration. Compare only sequences reaching that horizon.
        for (var horizon = 17; horizon >= 1; horizon--)
        {
            var comparable = valid.Where(x => x.Slots.Length >= horizon).ToArray();
            var prefix = MostFrequent(comparable, horizon);
            if (prefix is not null)
                return Report(prefix.Value.Key, prefix.Value.Matches, comparable.Length, coverage, false);
        }
        return new("insufficient_data", [], [], null, null, 0, 0, 0, coverage, false, "learningPosition", "observedPrefix", 0);
    }

    private static (int[] Key, ValidObservation[] Matches)? MostFrequent(ValidObservation[] observations, int length)
    {
        var group = observations.GroupBy(x => string.Join(',', x.Slots.Take(length)), StringComparer.Ordinal)
            .Where(x => x.Count() >= MinimumConfigurationObservations)
            .OrderByDescending(x => x.Count()).ThenBy(x => x.Key, StringComparer.Ordinal).FirstOrDefault();
        return group is null ? null : (group.First().Slots.Take(length).ToArray(), group.ToArray());
    }

    private static SkillOrderReport Report(int[] slots, ValidObservation[] matches, int eligible, SkillOrderCoverage coverage, bool complete)
    {
        var ranks = new int[4];
        var sequence = slots.Select((slot, index) => new SkillOrderStep(index + 1, null, Abilities[slot - 1], ++ranks[slot - 1])).ToArray();
        // Do not confuse unlock order with maxing order, or invent unfinished
        // basic-skill maxima for a partial prefix. R is never a basic priority.
        var maxima = sequence.Where(x => x.Ability != "R" && x.Rank == 5).OrderBy(x => x.Position).ToArray();
        var priority = maxima.Length == 3 ? maxima.Select(x => x.Ability).ToArray() : [];
        var wins = matches.Count(x => x.Won);
        return new(complete ? "available" : "partial", priority, sequence, 100d * wins / matches.Length,
            100d * matches.Length / eligible, eligible, matches.Length, wins, coverage, complete,
            "learningPosition", complete ? "completeSequence" : "observedPrefix", slots.Length);
    }

    private static ValidObservation? Reconstruct(SkillOrderObservation observation)
    {
        if (!observation.TimelineComplete || observation.FinalLevel is not (>= 1 and <= 18) || observation.Events.Count == 0)
            return null;
        var byId = new Dictionary<long, SkillOrderEvent>();
        var byOrder = new Dictionary<long, SkillOrderEvent>();
        foreach (var entry in observation.Events)
        {
            if (entry.TimestampMilliseconds < 0 || entry.EventId < 0 || entry.SourceOrder is not (>= 0)) return null;
            if (byId.TryGetValue(entry.EventId, out var existing) && existing != entry) return null;
            byId[entry.EventId] = entry;
            if (byOrder.TryGetValue(entry.SourceOrder.Value, out existing))
            {
                // Repeated copies of the same source event may have different
                // storage IDs; conflicting contents for one source order cannot.
                if (existing with { EventId = entry.EventId } != entry) return null;
            }
            else byOrder.Add(entry.SourceOrder.Value, entry);
        }
        var ordered = byOrder.Values.OrderBy(x => x.TimestampMilliseconds).ThenBy(x => x.SourceOrder).ToArray();
        if (ordered.Any(x => x.LevelUpType is not ("NORMAL" or "EVOLVE"))) return null;
        var normal = ordered.Where(x => x.LevelUpType == "NORMAL").ToArray();
        // The equality is an evidence check, not an assertion that position n
        // occurred at champion level n. Unspent points and missing events cannot
        // be distinguished reliably with the current persisted metadata.
        if (normal.Length != observation.FinalLevel || normal.Any(x => x.SkillSlot is not (>= 1 and <= 4))) return null;
        var ranks = new int[4];
        foreach (var entry in normal)
        {
            var slot = entry.SkillSlot!.Value - 1;
            if (++ranks[slot] > (slot == 3 ? 3 : 5)) return null;
        }
        var level = observation.FinalLevel.Value;
        var basicCap = Math.Min(5, (level + 1) / 2);
        var ultimateCap = level < 6 ? 0 : level < 11 ? 1 : level < 16 ? 2 : 3;
        if (ranks.Take(3).Any(rank => rank > basicCap) || ranks[3] > ultimateCap) return null;
        if (normal.Length == 18 && !ranks.SequenceEqual([5, 5, 5, 3])) return null;
        return new(observation.Won, normal.Select(x => x.SkillSlot!.Value).ToArray());
    }
}
