using Ralphy.Api.Entities.Tournaments;
using Ralphy.Api.Entities.Enums.Tournaments;

namespace Ralphy.Api.Features.Tournaments.Rules;

public sealed record BattleScore(
    int HomeWon, int AwayWon, int HomePoints, int AwayPoints, Side? Winner, bool NeedsDecider);

/// <summary>Works out who won a group battle from the matches inside it.</summary>
public static class Battles
{
    public static int PlannedLines(Division division) =>
        division.BattleDoubles + division.BattleSingles;

    public static BattleScore Score(Division division, Match match)
    {
        var regular = match.Lines.Where(l => !l.IsDecider).ToList();
        var homeWon = regular.Count(l => l.WinnerSide == Side.Home);
        var awayWon = regular.Count(l => l.WinnerSide == Side.Away);
        var games = regular.SelectMany(l => ScoringRules.Parse(l.Scores)).ToList();
        var (homePoints, awayPoints) = (games.Sum(g => g.Home), games.Sum(g => g.Away));

        BattleScore Result(Side? winner, bool needsDecider = false) =>
            new(homeWon, awayWon, homePoints, awayPoints, winner, needsDecider);

        var planned = PlannedLines(division);

        if (homeWon + awayWon < planned)
        {
            // A knockout battle is over once one team cannot be caught. In a group
            // every match counts for the table, so all of them are waited for.
            var decided = match.Stage == MatchStage.Knockout
                && Math.Max(homeWon, awayWon) * 2 > planned;
            return Result(decided ? Lead(homeWon, awayWon) : null);
        }

        if (homeWon != awayWon)
            return Result(Lead(homeWon, awayWon));

        if (division.BattleTieBreak == BattleTieBreak.TotalPoints && homePoints != awayPoints)
            return Result(Lead(homePoints, awayPoints));

        var decider = match.Lines.FirstOrDefault(l => l.IsDecider);
        if (decider?.WinnerSide is { } side)
            return new(homeWon + (side == Side.Home ? 1 : 0), awayWon + (side == Side.Away ? 1 : 0),
                homePoints, awayPoints, side, NeedsDecider: true);

        return Result(null, needsDecider: true);
    }

    private static Side Lead(int home, int away) => home > away ? Side.Home : Side.Away;
}
