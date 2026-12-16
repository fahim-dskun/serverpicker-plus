using System;
using System.Collections.Generic;
using System.Linq;

namespace ServerPickerX.Services.Party;

internal enum PartyPick { MiddleGround, Majority, Alternative, Squad, LastResort, HighPing }

internal sealed record PartyRecommendation(string Id, PartyPick Kind, int Max, int Majority, int LowCount, int LowMax)
{
    public string Label(int count) => Kind switch
    {
        PartyPick.MiddleGround => $"Best middle ground · All ≤ {Max} ms",
        PartyPick.Majority => $"Best for majority · {count / 2 + 1}/{count} ≤ {Majority} ms · Max {Max} ms",
        PartyPick.Squad => $"Squad pick · {LowCount}/{count} ≤ {LowMax} ms · 1 outlier at {Max} ms",
        PartyPick.LastResort => $"Last resort · Max {Max} ms",
        PartyPick.HighPing => $"High ping · >200 ms · Max {Max} ms",
        _ => $"Balanced · All ≤ {Max} ms"
    };
}

internal static class PartyOptimalServerService
{
    private sealed record Candidate(string Id, int[] Sorted)
    {
        public int Max => Sorted[^1];
        public int Majority => Sorted[Sorted.Length / 2];
        public bool Squad => Sorted.Length >= 5 && Max > 185 && Sorted[^2] <= 110;
        public PartyRecommendation Pick(PartyPick kind) =>
            new(Id, kind, Max, Majority, Sorted.Count(p => p <= 110), Sorted.Length > 1 ? Sorted[^2] : Sorted[0]);
    }

    // Each column represents the same reporting member across every cluster.
    public static IReadOnlyList<PartyRecommendation> Rank(int reportingCount, IReadOnlyDictionary<string, int?[]> rows)
    {
        if (reportingCount is < 1 or > 12) return [];
        // The first threshold that covers everyone is the largest sample.
        var ordered = rows.Where(r => r.Value.Length == reportingCount && r.Value.All(p => p is >= 0 and <= 5000))
            .Select(r => new Candidate(r.Key, r.Value.Select(p => p!.Value).Order().ToArray()))
            .OrderBy(c => c.Max).ThenBy(c => c.Sorted.Sum()).ThenBy(c => c.Max - c.Sorted[0])
            .ThenBy(c => c.Majority).ThenBy(c => c.Id, StringComparer.Ordinal).ToList();
        var playable = ordered.Where(c => c.Max <= 185).ToList();
        var squad = ordered.Where(c => c.Squad && c.Max <= 200).ToList();
        var result = new List<PartyRecommendation>();
        void Add(Candidate c, PartyPick kind)
        {
            if (result.Count < 5 && !result.Any(r => r.Id == c.Id)) result.Add(c.Pick(kind));
        }

        if (playable.Count > 0)
        {
            Add(playable[0], PartyPick.MiddleGround);
            if (reportingCount >= 3)
            {
                var majority = playable.MinBy(c => c.Majority)!;
                var exception = squad.MinBy(c => c.Sorted[^2]);
                if (exception != null && exception.Sorted[^2] < majority.Majority)
                    Add(exception, PartyPick.Squad);
                else Add(majority, PartyPick.Majority);
            }
            foreach (var c in playable) Add(c, PartyPick.Alternative);
        }
        foreach (var c in squad) Add(c, PartyPick.Squad);
        foreach (var c in ordered.Where(c => c.Max is > 185 and <= 200)) Add(c, PartyPick.LastResort);
        if (result.Count == 0 && ordered.Count > 0) Add(ordered[0], PartyPick.HighPing);
        return result;
    }
}
