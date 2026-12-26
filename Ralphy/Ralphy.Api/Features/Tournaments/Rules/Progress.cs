using Ralphy.Api.Entities.Tournaments;
using Ralphy.Api.Entities.Enums.Tournaments;

namespace Ralphy.Api.Features.Tournaments.Rules;

public sealed record GroupTable(int Number, List<TableRow> Rows, bool IsComplete)
{
    public string Name => $"Group {(char)('A' + Number)}";

    /// <summary>All matches are in and the order still depends on a drawing of lots.</summary>
    public bool NeedsLots => IsComplete && Rows.Any(r => r.NeedsLot);
}

/// <summary>Moves winners through the draw.</summary>
public static class Progress
{
    /// <summary>
    /// Fills every knockout side from the results it depends on. Safe to run at any
    /// time: it only changes what the results no longer support. Returns the
    /// matches whose own results had to be removed because a side changed.
    /// </summary>
    public static List<Match> Refresh(Division division)
    {
        var removed = new List<Match>();
        var knockout = division.Matches.Where(m => m.Stage == MatchStage.Knockout)
            .OrderBy(m => m.Round).ThenBy(m => m.Position).ToList();
        if (knockout.Count == 0)
            return removed;

        var places = Places(division);
        var byPlace = knockout.ToDictionary(m => (m.Round, m.Position));

        foreach (var match in knockout)
        {
            var home = match.HomeEntryId;
            var away = match.AwayEntryId;

            if (match.Round > 1)
            {
                home = WinnerId(byPlace[(match.Round - 1, match.Position * 2)]);
                away = WinnerId(byPlace[(match.Round - 1, match.Position * 2 + 1)]);
            }
            else
            {
                if (match.HomeSource is not null) home = places.GetValueOrDefault(match.HomeSource);
                if (match.AwaySource is not null) away = places.GetValueOrDefault(match.AwaySource);
            }

            if (home != match.HomeEntryId || away != match.AwayEntryId)
            {
                if (HasResult(match))
                    removed.Add(match);
                Clear(match);
                match.HomeEntryId = home;
                match.AwayEntryId = away;
            }

            if (match.IsBye)
                match.WinnerSide = match.HomeEntryId is not null ? Side.Home
                    : match.AwayEntryId is not null ? Side.Away : null;
        }

        return removed;
    }

    public static bool HasResult(Match match) =>
        !match.IsBye && (match.WinnerSide is not null || match.Lines.Any(l => l.WinnerSide is not null));

    public static int? WinnerId(Match match) => match.WinnerSide switch
    {
        Side.Home => match.HomeEntryId,
        Side.Away => match.AwayEntryId,
        _ => null,
    };

    public static void Clear(Match match)
    {
        match.WinnerSide = null;
        match.Outcome = MatchOutcome.Played;
        match.Scores = string.Empty;
        match.LiveScore = null;
        match.LineupsPublished = false;
        match.Lines.Clear();
    }

    public static List<GroupTable> Groups(Division division)
    {
        var entries = division.Entries.ToDictionary(e => e.Id);

        return division.Matches.Where(m => m.Stage == MatchStage.Group)
            .GroupBy(m => m.GroupNumber!.Value)
            .OrderBy(g => g.Key)
            .Select(group =>
            {
                var members = group.SelectMany(m => new[] { m.HomeEntryId, m.AwayEntryId })
                    .OfType<int>().Distinct().Order().Select(id => (id, entries[id].Lot)).ToList();
                var results = group.Where(m => m.WinnerSide is not null)
                    .Select(m => Result(division, m)).ToList();

                return new GroupTable(group.Key, Standings.Rank(members, results),
                    group.All(m => m.WinnerSide is not null));
            })
            .ToList();
    }

    private static TableResult Result(Division division, Match match)
    {
        var (home, away, winner) =
            (match.HomeEntryId!.Value, match.AwayEntryId!.Value, match.WinnerSide!.Value);

        if (division.Type == DivisionType.GroupBattle)
        {
            var score = Battles.Score(division, match);
            return new(home, away, winner, score.HomeWon, score.AwayWon, score.HomePoints, score.AwayPoints);
        }

        // A game left unfinished by a retirement counts for points, not as a game won.
        var games = ScoringRules.Parse(match.Scores);
        var finished = match.Outcome == MatchOutcome.Retired
            ? games.Where((g, i) => ScoringRules.IsFinishedGame(ScoringRules.Get(division.Scoring), g, i)).ToList()
            : games;

        return new(home, away, winner,
            finished.Count(g => g.Winner == Side.Home), finished.Count(g => g.Winner == Side.Away),
            games.Sum(g => g.Home), games.Sum(g => g.Away));
    }

    /// <summary>"A1" to entry id, for each group whose qualifying places are settled.</summary>
    private static Dictionary<string, int?> Places(Division division)
    {
        var places = new Dictionary<string, int?>();

        foreach (var group in Groups(division).Where(g => g.IsComplete))
        {
            var through = group.Rows.Take(division.AdvancePerGroup).ToList();
            if (through.Any(r => r.NeedsLot))
                continue;

            for (var i = 0; i < through.Count; i++)
                places[DrawMaker.SourceName(group.Number, i + 1)] = through[i].EntryId;
        }
        return places;
    }
}
