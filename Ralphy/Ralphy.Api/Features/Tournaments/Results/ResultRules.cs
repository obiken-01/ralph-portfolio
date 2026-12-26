using Ralphy.Api.Features.Tournaments.Rules;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Api.Entities.Tournaments;
using Ralphy.Api.Entities.Enums.Tournaments;

namespace Ralphy.Api.Features.Tournaments.Results;

internal static class ResultRules
{
    public static void EnsurePlayable(Division division, Match match)
    {
        if (division.DrawStatus != DrawStatus.Published)
            throw new InvalidOperationException("Publish the draw before you enter results.");
        if (match.IsBye)
            throw new InvalidOperationException("A bye is not played.");
        if (match.HomeEntryId is null || match.AwayEntryId is null)
            throw new InvalidOperationException("This match still waits for an earlier result.");
    }

    public static BattleLine Line(Match match, int number) =>
        match.Lines.FirstOrDefault(l => l.Number == number)
        ?? throw new KeyNotFoundException("Set the line-ups first.");

    /// <summary>
    /// Works out a battle again after one of its matches changed. The deciding match
    /// goes if the battle is no longer level.
    /// </summary>
    public static void ScoreBattle(Division division, Match match)
    {
        var score = Battles.Score(division, match);
        if (!score.NeedsDecider)
            foreach (var decider in match.Lines.Where(l => l.IsDecider).ToList())
                match.Lines.Remove(decider);

        match.WinnerSide = score.Winner;
        match.Outcome = MatchOutcome.Played;
    }

    /// <summary>
    /// Carries a changed result through the draw. If that takes away the result of a
    /// later match, the organizer has to confirm it first.
    /// </summary>
    public static void CarryThrough(Division division, Match match, bool force)
    {
        // A new result in a group can make an old drawing of lots meaningless.
        if (match.Stage == MatchStage.Group)
            foreach (var entry in EntriesOfGroup(division, match.GroupNumber))
                entry.Lot = null;

        var removed = Progress.Refresh(division);
        OwnedDivisions.Confirm(removed.Count > 0, force,
            removed.Count == 1
                ? "This changes who plays in a later match that already has a result. That result will be removed."
                : $"This changes who plays in {removed.Count} later matches that already have results. Those results will be removed.");
    }

    private static IEnumerable<Entry> EntriesOfGroup(Division division, int? group)
    {
        var ids = division.Matches.Where(m => m.Stage == MatchStage.Group && m.GroupNumber == group)
            .SelectMany(m => new[] { m.HomeEntryId, m.AwayEntryId }).ToHashSet();
        return division.Entries.Where(e => ids.Contains(e.Id));
    }
}
