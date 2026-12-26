using Ralphy.Api.Entities.Enums.Tournaments;

namespace Ralphy.Api.Features.Tournaments.Rules;

/// <summary>One game, or one set in tennis. Home first.</summary>
public readonly record struct GameScore(int Home, int Away)
{
    public Side Winner => Home > Away ? Side.Home : Side.Away;
}

/// <summary>
/// How a match is won. A set is a game that ends at 6, 7-5 or 7-6; every other
/// game goes to <paramref name="Points"/>, win by 2, up to <paramref name="Cap"/>.
/// With <paramref name="IsRally"/> every rally scores; without it only the serving side can.
/// </summary>
public sealed record ScoringRule(
    string Key, Sport Sport, string Label, int BestOf, int Points,
    int? Cap = null, bool IsSets = false, bool FinalSetIsTiebreak = false, bool IsRally = true)
{
    public int GamesToWin => BestOf / 2 + 1;
    public string GameWord => IsSets ? "Set" : "Game";
}

public static class ScoringRules
{
    /// <summary>The first rule of each sport is its default.</summary>
    public static readonly IReadOnlyList<ScoringRule> All =
    [
        new("badminton-3x15", Sport.Badminton, "Best of 3 to 15", 3, 15, Cap: 21),
        new("badminton-3x21", Sport.Badminton, "Best of 3 to 21", 3, 21, Cap: 30),
        new("badminton-1x15", Sport.Badminton, "One game to 15", 1, 15, Cap: 21),
        new("badminton-1x21", Sport.Badminton, "One game to 21", 1, 21, Cap: 30),

        new("tennis-3sets", Sport.Tennis, "Best of 3 sets", 3, 6, IsSets: true),
        new("tennis-2sets-tiebreak", Sport.Tennis, "Best of 3, last set is a tiebreak to 10", 3, 6,
            IsSets: true, FinalSetIsTiebreak: true),
        new("tennis-1set", Sport.Tennis, "One set", 1, 6, IsSets: true),

        new("tabletennis-5x11", Sport.TableTennis, "Best of 5 to 11", 5, 11),
        new("tabletennis-3x11", Sport.TableTennis, "Best of 3 to 11", 3, 11),
        new("tabletennis-7x11", Sport.TableTennis, "Best of 7 to 11", 7, 11),

        new("pickleball-1x11", Sport.Pickleball, "One game to 11", 1, 11, IsRally: false),
        new("pickleball-3x11", Sport.Pickleball, "Best of 3 to 11", 3, 11, IsRally: false),
        new("pickleball-1x15", Sport.Pickleball, "One game to 15", 1, 15, IsRally: false),
        new("pickleball-1x21", Sport.Pickleball, "One game to 21", 1, 21, IsRally: false),
        new("pickleball-1x11-rally", Sport.Pickleball, "One game to 11, a point on every rally", 1, 11),
        new("pickleball-3x11-rally", Sport.Pickleball, "Best of 3 to 11, a point on every rally", 3, 11),
        new("pickleball-1x15-rally", Sport.Pickleball, "One game to 15, a point on every rally", 1, 15),
        new("pickleball-1x21-rally", Sport.Pickleball, "One game to 21, a point on every rally", 1, 21),
    ];

    public static ScoringRule? Find(string? key) => All.FirstOrDefault(r => r.Key == key);

    public static ScoringRule Get(string key) => Find(key)
        ?? throw new InvalidOperationException("Choose one of the scoring rules for this sport.");

    /// <summary>
    /// The winner of a finished match. Anything that could not be a final score is
    /// refused with a message the person typing it can act on.
    /// </summary>
    public static Side Winner(ScoringRule rule, IReadOnlyList<GameScore> games)
    {
        if (games.Count == 0)
            throw new InvalidOperationException("Enter the score.");

        int home = 0, away = 0;
        for (var i = 0; i < games.Count; i++)
        {
            var word = $"{rule.GameWord} {i + 1}";

            if (home == rule.GamesToWin || away == rule.GamesToWin)
                throw new InvalidOperationException(
                    $"The match was already won before {word.ToLower()}. Remove the extra score.");

            if (!IsFinishedGame(rule, games[i], i))
                throw new InvalidOperationException(
                    $"{word}: {games[i].Home}-{games[i].Away} is not a final score. {Explain(rule, i)}");

            if (games[i].Winner == Side.Home) home++; else away++;
        }

        if (home != rule.GamesToWin && away != rule.GamesToWin)
            throw new InvalidOperationException(
                $"Nobody has won {rule.GamesToWin} {rule.GameWord.ToLower()}s yet. "
                + "Enter the rest, or mark the match as retired.");

        return home > away ? Side.Home : Side.Away;
    }

    /// <summary>
    /// For a match stopped by a retirement: the last game may be unfinished, and
    /// nobody may have won yet.
    /// </summary>
    public static void CheckRetired(ScoringRule rule, IReadOnlyList<GameScore> games)
    {
        int home = 0, away = 0;
        for (var i = 0; i < games.Count; i++)
        {
            var finished = i < rule.BestOf && IsFinishedGame(rule, games[i], i);

            if (home == rule.GamesToWin || away == rule.GamesToWin || i >= rule.BestOf
                || (!finished && (i < games.Count - 1 || !IsUnfinished(rule, games[i], i))))
                throw new InvalidOperationException(
                    $"{rule.GameWord} {i + 1}: {games[i].Home}-{games[i].Away} does not fit this match. {Explain(rule, i)}");

            if (finished)
            {
                if (games[i].Winner == Side.Home) home++; else away++;
            }
        }

        if (home == rule.GamesToWin || away == rule.GamesToWin)
            throw new InvalidOperationException("This score is a finished match, not a retirement.");
    }

    private static bool IsTiebreak(ScoringRule rule, int index) =>
        rule.FinalSetIsTiebreak && index == rule.BestOf - 1;

    public static bool IsFinishedGame(ScoringRule rule, GameScore game, int index)
    {
        var (high, low) = (Math.Max(game.Home, game.Away), Math.Min(game.Home, game.Away));
        if (low < 0)
            return false;

        if (rule.IsSets && !IsTiebreak(rule, index))
            return (high == 6 && low <= 4) || (high == 7 && low is 5 or 6 && high > low);

        var target = IsTiebreak(rule, index) ? 10 : rule.Points;
        if (high == target)
            return low <= target - 2;
        if (rule.Cap is { } cap && high == cap)
            return low == cap - 1 || low == cap - 2;
        return high > target && high < (rule.Cap ?? 100) && high - low == 2;
    }

    /// <summary>A score a game can stand at while it is still being played.</summary>
    private static bool IsUnfinished(ScoringRule rule, GameScore game, int index)
    {
        var (high, low) = (Math.Max(game.Home, game.Away), Math.Min(game.Home, game.Away));
        if (low < 0)
            return false;

        if (rule.IsSets && !IsTiebreak(rule, index))
            return high <= 5 || (high == 6 && low >= 5);

        var target = IsTiebreak(rule, index) ? 10 : rule.Points;
        return high < target || (high - low <= 1 && high < (rule.Cap ?? 100));
    }

    private static string Explain(ScoringRule rule, int index) =>
        IsTiebreak(rule, index) ? "The deciding tiebreak goes to 10, win by 2."
        : rule.IsSets ? "A set ends at 6-0 to 6-4, 7-5 or 7-6."
        : $"A game goes to {rule.Points}, win by 2"
            + (rule.Cap is { } cap ? $", and stops at {cap}." : ".");

    public static string Format(IEnumerable<GameScore> games) =>
        string.Join(' ', games.Select(g => $"{g.Home}-{g.Away}"));

    public static List<GameScore> Parse(string scores) =>
        scores.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(g => g.Split('-'))
            .Select(g => new GameScore(int.Parse(g[0]), int.Parse(g[1])))
            .ToList();
}
