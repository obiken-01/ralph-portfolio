using Ralphy.Api.Entities.Tournaments;
using Ralphy.Api.Entities.Enums.Tournaments;

namespace Ralphy.Api.Features.Tournaments.Rules;

/// <summary>Builds the matches of a division from its entries.</summary>
public static class DrawMaker
{
    private const int Shuffles = 200;

    public static List<Match> Make(Division division, Random random)
    {
        var entries = division.Entries.ToList();
        if (entries.Count < 2)
            throw new InvalidOperationException("A draw needs at least 2 entries.");

        switch (division.DrawType)
        {
            case DrawType.Knockout:
                if (entries.Count > 128)
                    throw new InvalidOperationException("A knockout takes at most 128 entries.");
                return Knockout(entries, random);

            case DrawType.RoundRobin:
                if (entries.Count > 24)
                    throw new InvalidOperationException(
                        "A round robin takes at most 24 entries. Use groups, then knockout.");
                return RoundRobin(Ranked(entries, random), group: 0);

            default:
                return GroupsThenKnockout(division, entries, random);
        }
    }

    // ── Knockout ─────────────────────────────────────────────────────

    /// <summary>
    /// The place of each rank, top to bottom: 1 and 2 can only meet in the final,
    /// 1 to 4 in the semifinals, and so on. For 8: 1 8 5 4 3 6 7 2.
    /// </summary>
    public static int[] BracketOrder(int size)
    {
        int[] order = [1];
        while (order.Length < size)
        {
            var sum = order.Length * 2 + 1;
            order = order.SelectMany((rank, i) =>
                i % 2 == 0 ? new[] { rank, sum - rank } : [sum - rank, rank]).ToArray();
        }
        return order;
    }

    private static int BracketSize(int entries)
    {
        var size = 2;
        while (size < entries) size *= 2;
        return size;
    }

    private static List<Match> Knockout(List<Entry> entries, Random random)
    {
        var order = BracketOrder(BracketSize(entries.Count));

        var ranked = FewestClashes(entries, random, candidate =>
            Pairs(order, candidate.Count).Count(p =>
                SameClub(candidate[p.Home - 1], candidate[p.Away - 1])));

        Entry? At(int rank) => rank <= ranked.Count ? ranked[rank - 1] : null;

        var first = new List<Match>();
        for (var i = 0; i < order.Length; i += 2)
        {
            var (home, away) = (At(order[i]), At(order[i + 1]));
            first.Add(new Match
            {
                Stage = MatchStage.Knockout, Round = 1, Position = i / 2,
                HomeEntryId = home?.Id, AwayEntryId = away?.Id,
                IsBye = home is null || away is null,
            });
        }

        return [.. first, .. LaterRounds(first.Count)];
    }

    private static IEnumerable<(int Home, int Away)> Pairs(int[] order, int entries)
    {
        for (var i = 0; i < order.Length; i += 2)
            if (order[i] <= entries && order[i + 1] <= entries)
                yield return (order[i], order[i + 1]);
    }

    private static IEnumerable<Match> LaterRounds(int firstRoundMatches)
    {
        for (int round = 2, count = firstRoundMatches / 2; count >= 1; round++, count /= 2)
            for (var position = 0; position < count; position++)
                yield return new Match
                {
                    Stage = MatchStage.Knockout, Round = round, Position = position,
                };
    }

    // ── Groups ───────────────────────────────────────────────────────

    private static List<Match> GroupsThenKnockout(Division division, List<Entry> entries, Random random)
    {
        var (groups, advance) = (division.GroupCount, division.AdvancePerGroup);
        var smallest = entries.Count / groups;

        if (smallest < 2 || smallest < advance)
            throw new InvalidOperationException(
                $"{entries.Count} entries are too few for {groups} groups with {advance} going through. "
                + "Use fewer groups, or let fewer through.");
        if (entries.Count > groups * 12)
            throw new InvalidOperationException("A group takes at most 12 entries. Use more groups.");

        var ranked = FewestClashes(entries, random, candidate =>
            Snake(candidate, groups).Sum(group =>
                group.SelectMany((a, i) => group.Skip(i + 1).Select(b => SameClub(a, b))).Count(x => x)));

        return
        [
            .. Snake(ranked, groups).SelectMany(RoundRobin),
            .. QualifierKnockout(groups, advance),
        ];
    }

    /// <summary>1 2 3 / 6 5 4 / 7 8 9: the groups come out equally strong.</summary>
    private static List<List<Entry>> Snake(List<Entry> ranked, int groups)
    {
        var result = Enumerable.Range(0, groups).Select(_ => new List<Entry>()).ToList();
        for (var i = 0; i < ranked.Count; i++)
        {
            var (row, column) = (i / groups, i % groups);
            result[row % 2 == 0 ? column : groups - 1 - column].Add(ranked[i]);
        }
        return result;
    }

    /// <summary>Everyone meets everyone once, in rounds where nobody plays twice.</summary>
    private static List<Match> RoundRobin(List<Entry> entries, int group)
    {
        var circle = entries.Select(e => (int?)e.Id).ToList();
        if (circle.Count % 2 == 1)
            circle.Add(null); // whoever meets the gap rests this round

        var matches = new List<Match>();
        for (var round = 1; round < circle.Count; round++)
        {
            var position = 0;
            for (var i = 0; i < circle.Count / 2; i++)
            {
                var (a, b) = (circle[i], circle[circle.Count - 1 - i]);
                if (a is null || b is null)
                    continue;

                matches.Add(new Match
                {
                    Stage = MatchStage.Group, GroupNumber = group, Round = round, Position = position++,
                    HomeEntryId = a, AwayEntryId = b,
                });
            }

            circle.Insert(1, circle[^1]);
            circle.RemoveAt(circle.Count - 1);
        }
        return matches;
    }

    /// <summary>
    /// The knockout waits for the groups: its first round holds places ("A1")
    /// instead of entries. Group winners rank first, and two from the same group
    /// are kept out of each other's first match, and half, where possible.
    /// </summary>
    private static List<Match> QualifierKnockout(int groups, int advance)
    {
        var order = BracketOrder(BracketSize(groups * advance));
        var ranked = Enumerable.Range(0, groups).Select(g => (Group: g, Place: 1)).ToList();

        for (var place = 2; place <= advance; place++)
        {
            var straight = Enumerable.Range(0, groups).ToList();
            var candidates = new[] { straight, Enumerable.Reverse(straight).ToList() }
                .SelectMany(list => Enumerable.Range(0, groups)
                    .Select(shift => list.Skip(shift).Concat(list.Take(shift)).ToList()));

            ranked = candidates
                .Select(c => ranked.Concat(c.Select(g => (Group: g, Place: place))).ToList())
                .MinBy(c => SameGroupMeetings(c, order))!;
        }

        string? At(int rank) => rank <= ranked.Count
            ? SourceName(ranked[rank - 1].Group, ranked[rank - 1].Place) : null;

        var first = new List<Match>();
        for (var i = 0; i < order.Length; i += 2)
        {
            var (home, away) = (At(order[i]), At(order[i + 1]));
            first.Add(new Match
            {
                Stage = MatchStage.Knockout, Round = 1, Position = i / 2,
                HomeSource = home, AwaySource = away,
                IsBye = home is null || away is null,
            });
        }
        return [.. first, .. LaterRounds(first.Count)];
    }

    private static int SameGroupMeetings(List<(int Group, int Place)> ranked, int[] order)
    {
        int? GroupAt(int i) => order[i] <= ranked.Count ? ranked[order[i] - 1].Group : null;

        var cost = 0;
        for (var i = 0; i < order.Length; i++)
            for (var j = i + 1; j < order.Length; j++)
            {
                if (GroupAt(i) is not { } group || GroupAt(j) != group)
                    continue;
                if (i / 2 == j / 2) cost += 1000;
                else if (i / (order.Length / 2) == j / (order.Length / 2)) cost += 1;
            }
        return cost;
    }

    /// <summary>Group 0, place 1 is "A1".</summary>
    public static string SourceName(int group, int place) => $"{(char)('A' + group)}{place}";

    // ── Order of entries ─────────────────────────────────────────────

    /// <summary>Seeds in order, then everyone else at random.</summary>
    private static List<Entry> Ranked(List<Entry> entries, Random random)
    {
        var unseeded = entries.Where(e => e.Seed is null).ToArray();
        random.Shuffle(unseeded);
        return [.. entries.Where(e => e.Seed is not null).OrderBy(e => e.Seed), .. unseeded];
    }

    private static List<Entry> FewestClashes(
        List<Entry> entries, Random random, Func<List<Entry>, int> clashes)
    {
        var best = Ranked(entries, random);
        var fewest = clashes(best);

        for (var i = 1; i < Shuffles && fewest > 0; i++)
        {
            var candidate = Ranked(entries, random);
            var count = clashes(candidate);
            if (count < fewest)
                (best, fewest) = (candidate, count);
        }
        return best;
    }

    private static bool SameClub(Entry a, Entry b) =>
        Clubs(a).Intersect(Clubs(b), StringComparer.OrdinalIgnoreCase).Any();

    private static IEnumerable<string> Clubs(Entry entry) =>
        entry.Players.Where(p => !string.IsNullOrWhiteSpace(p.Club)).Select(p => p.Club!.Trim());
}
