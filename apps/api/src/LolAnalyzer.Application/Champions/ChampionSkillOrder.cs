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
    bool IsComplete, string Axis, string Selection, int PrefixLength)
{
    public string Reason { get; init; } = "";
}

public static class ChampionSkillOrderStatistics
{
    public const int MinimumConfigurationObservations = 2;
    private static readonly string[] Abilities = ["Q", "W", "E", "R"];
    private sealed record ValidObservation(bool Won, int[] Slots, bool IsComplete);

    public static SkillOrderReport Calculate(SkillOrderData? data, int championId, int totalObservations, string? patch = "16.24")
    {
        var observations = data?.Observations ?? [];
        var total = Math.Max(Math.Max(0, totalObservations), observations.Count);
        var timelineCount = observations.Count(x => x.TimelineComplete);
        var caps = ChampionSkillRankProfiles.GetCaps(championId);
        var standard = caps?.SequenceEqual([5, 5, 5, 3]) == true;
        // Udyr has four basic stances with six ranks, not a 5/5/5/3 budget.
        var fourStances = caps?.SequenceEqual([6, 6, 6, 6]) == true;
        // Aphelios' NORMAL slots denote stat investments, not Q/W/E casts.
        // Automatic starting ranks/transformations in the other nonstandard
        // profiles need baseline evidence the persisted contract does not have.
        var reconstructible = standard || fourStances;
        var capsVerified = patch == ChampionSkillRankProfiles.VerifiedPatch;
        var valid = reconstructible
            ? observations.Select(x => Reconstruct(x, caps!, capsVerified, standard)).Where(x => x is not null).Cast<ValidObservation>().ToArray()
            : [];
        var completeCount = valid.Count(x => x.IsComplete);
        var coverage = new SkillOrderCoverage(total, timelineCount, valid.Length, completeCount, total - valid.Length);
        var complete = MostFrequent(valid.Where(x => x.IsComplete).ToArray(), 18);
        if (complete is not null)
            return Report(complete.Value.Key, complete.Value.Matches, completeCount, coverage, true, caps!, capsVerified, fourStances);

        // Conditional denominators address right censoring: games ending before
        // the chosen horizon neither vote for a fabricated suffix nor count as a
        // different configuration. Compare only sequences reaching that horizon.
        // A full observed vector with unverified rank metadata remains partial.
        for (var horizon = 18; horizon >= 1; horizon--)
        {
            var comparable = valid.Where(x => x.Slots.Length >= horizon).ToArray();
            var prefix = MostFrequent(comparable, horizon);
            if (prefix is not null)
                return Report(prefix.Value.Key, prefix.Value.Matches, comparable.Length, coverage, false, caps!, capsVerified, fourStances);
        }
        var reason = !reconstructible ? "unsupported_mechanics"
            : timelineCount == 0 ? "missing_timeline"
            : valid.Length == 0 ? "invalid_events" : "insufficient_observations";
        return new("insufficient_data", [], [], null, null, 0, 0, 0, coverage, false, "learningPosition", "observedPrefix", 0) { Reason = reason };
    }

    private static (int[] Key, ValidObservation[] Matches)? MostFrequent(ValidObservation[] observations, int length)
    {
        var group = observations.GroupBy(x => string.Join(',', x.Slots.Take(length)), StringComparer.Ordinal)
            .Where(x => x.Count() >= MinimumConfigurationObservations)
            .OrderByDescending(x => x.Count()).ThenBy(x => x.Key, StringComparer.Ordinal).FirstOrDefault();
        return group is null ? null : (group.First().Slots.Take(length).ToArray(), group.ToArray());
    }

    private static SkillOrderReport Report(int[] slots, ValidObservation[] matches, int eligible, SkillOrderCoverage coverage,
        bool complete, IReadOnlyList<int> caps, bool capsVerified, bool fourStances)
    {
        var ranks = new int[4];
        var sequence = slots.Select((slot, index) => new SkillOrderStep(index + 1, null, Abilities[slot - 1], ++ranks[slot - 1])).ToArray();
        // Emit maxing priority only with verified caps and observed completion.
        // Udyr's R is a fourth basic stance; do not call it an ultimate or invent
        // a total priority when only some of the four stances reach their cap.
        var requiredMaxima = fourStances ? 4 : 3;
        var maxima = capsVerified ? sequence.Where(x =>
            (fourStances || x.Ability != "R") && x.Rank == caps[Array.IndexOf(Abilities, x.Ability)]).OrderBy(x => x.Position).ToArray() : [];
        var priority = maxima.Length == requiredMaxima ? maxima.Select(x => x.Ability).ToArray() : [];
        var wins = matches.Count(x => x.Won);
        return new(complete ? "available" : "partial", priority, sequence, 100d * wins / matches.Length,
            100d * matches.Length / eligible, eligible, matches.Length, wins, coverage, complete,
            "learningPosition", complete ? "completeSequence" : "observedPrefix", slots.Length)
        { Reason = !capsVerified ? "unverified_ranks" : complete ? "" : "partial_sequence" };
    }

    private static ValidObservation? Reconstruct(SkillOrderObservation observation, IReadOnlyList<int> caps, bool capsVerified, bool standard)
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
        // A missing point could be a gap or an unspent point; without extra
        // provenance it cannot certify a prefix. All reconstructible profiles
        // here spend one normal point per champion level. Special budgets are
        // never silently forced into that rule: they are unavailable above.
        if (normal.Length != observation.FinalLevel || normal.Any(x => x.SkillSlot is not (>= 1 and <= 4))) return null;
        var ranks = new int[4];
        foreach (var entry in normal)
        {
            var slot = entry.SkillSlot!.Value - 1;
            if (++ranks[slot] > (capsVerified ? caps[slot] : 18)) return null;
        }
        if (capsVerified && standard)
        {
            // This is a final-level evidence check, never an assertion that
            // learning position n happened at champion level n (saved points).
            var level = observation.FinalLevel.Value;
            var basicCap = Math.Min(5, (level + 1) / 2);
            var ultimateCap = level < 6 ? 0 : level < 11 ? 1 : level < 16 ? 2 : 3;
            if (ranks.Take(3).Any(rank => rank > basicCap) || ranks[3] > ultimateCap) return null;
        }
        var complete = capsVerified && normal.Length == 18;
        return new(observation.Won, normal.Select(x => x.SkillSlot!.Value).ToArray(), complete);
    }
}
