using Ralphy.Api.Features.Tournaments.Entries;
using Ralphy.Api.Features.Tournaments.Rules;
using Ralphy.Api.Features.Tournaments.SignUps;
using Ralphy.Api.Entities.Tournaments;
using Ralphy.Api.Entities.Enums.Tournaments;

namespace Ralphy.Api.Features.Tournaments.Shared;

public record PlayerView(
    int Id, string Name, string? Municipality, string? Province, string? Club, PlayerLevel? Level);

public record EntryView(int Id, string Name, int? Seed, int? Lot, List<PlayerView> Players);

public record ScoringView(
    string Key, Sport Sport, string Label, int BestOf, int Points, int? Cap, bool IsSets, bool FinalSetIsTiebreak,
    bool IsRally);

public record BattleRulesView(
    int TeamMin, int TeamMax, int Doubles, int Singles, int MaxMatchesPerPlayer,
    bool AllowRepeatPairs, BattleTieBreak TieBreak);

/// <summary>One side of a match. Without an entry yet, the name says where it comes from.</summary>
public record SideView(int? EntryId, string Name);

/// <summary>The score of a match that is being played. Points are tennis only, such as 30-15.</summary>
public record LiveView(List<GameScore> Scores, string? Points)
{
    internal static LiveView? Of(string? score, Side? winner)
    {
        if (score is null || winner is not null)
            return null;
        var parts = score.Split('|');
        return new(ScoringRules.Parse(parts[0]), parts.ElementAtOrDefault(1));
    }
}

public record LineView(
    int Number, bool IsDoubles, bool IsDecider, List<PlayerView> Home, List<PlayerView> Away,
    Side? Winner, MatchOutcome Outcome, List<GameScore> Scores, LiveView? Live);

public record BattleView(
    int HomeWon, int AwayWon, bool NeedsDecider, bool LineupsPublished, List<LineView> Lines);

public record MatchView(
    int Id, MatchStage Stage, int? GroupNumber, int Round, int Position, string RoundName,
    SideView Home, SideView Away, bool IsBye, Side? Winner, MatchOutcome Outcome,
    List<GameScore> Scores, LiveView? Live, BattleView? Battle);

public record RowView(
    int EntryId, string Name, int Won, int Lost, int GameDifference, int PointDifference,
    bool NeedsLot, bool GoesThrough);

public record GroupView(int Number, string Name, bool IsComplete, bool NeedsLots, List<RowView> Rows);

/// <summary>A sign-up that is not approved, with the people on it.</summary>
public record SignUpView(
    int Id, string Code, SignUpState State, int? WaitlistPlace, DateTime SentAt, string? TeamName,
    List<PlayerRequest> Players);

/// <summary>IsOn is the organizer's switch. IsOpen also looks at the closing date and the draw.</summary>
public record SignUpSettingsView(
    bool IsOn, bool IsOpen, SignUpKind Kind, DateOnly? ClosesOn, int? Limit, int Taken);

public record DivisionView(
    int Id, string Name, Sport Sport, DivisionType Type, DrawType DrawType, PairingMode Pairing,
    ScoringView Scoring, int GroupCount, int AdvancePerGroup, BattleRulesView BattleRules,
    bool HidePlaces, DrawStatus DrawStatus, bool HasResults, int EntryCount,
    List<EntryView> Entries, List<PlayerView> WaitingPlayers, List<GroupView> Groups, List<MatchView> Matches,
    SignUpSettingsView SignUp, List<SignUpView> SignUps);

public static class DivisionViews
{
    public static ScoringView ToView(this ScoringRule r) =>
        new(r.Key, r.Sport, r.Label, r.BestOf, r.Points, r.Cap, r.IsSets, r.FinalSetIsTiebreak, r.IsRally);

    /// <summary>
    /// The whole division. The public version leaves out levels, unpaired players, sign-ups,
    /// a draw or line-ups that are not published, and places if the organizer hid them.
    /// </summary>
    public static DivisionView ToView(this Division division, bool isPublic = false)
    {
        PlayerView Player(Player p)
        {
            var hide = isPublic && division.HidePlaces;
            return new(p.Id, p.Name, hide ? null : p.Municipality, hide ? null : p.Province,
                hide ? null : p.Club, isPublic ? null : p.Level);
        }

        List<PlayerView> Players(params Player?[] players) =>
            players.OfType<Player>().Select(Player).ToList();

        var names = division.Entries.ToDictionary(e => e.Id, e => Names.Of(e, division.Type));
        var showDraw = !isPublic || division.DrawStatus == DrawStatus.Published;
        var matches = showDraw ? division.Matches.ToList() : [];
        var rounds = matches.Where(m => m.Stage == MatchStage.Knockout)
            .Select(m => m.Round).DefaultIfEmpty(0).Max();

        SideView Side(int? entryId, string? source, Match match, int feeder)
        {
            if (entryId is { } id)
                return new(id, names[id]);
            if (source is not null)
                return new(null, $"Group {source[0]}, place {source[1..]}");
            if (match.Round == 1)
                return new(null, "Bye");
            return new(null, $"Winner of {ShortRound(match.Round - 1, rounds)}{feeder + 1}");
        }

        MatchView Match(Match m)
        {
            var isBattle = division.Type == DivisionType.GroupBattle;
            var showLines = !isPublic || m.LineupsPublished;
            var score = isBattle ? Battles.Score(division, m) : null;

            return new(m.Id, m.Stage, m.GroupNumber, m.Round, m.Position,
                m.Stage == MatchStage.Group ? $"Round {m.Round}" : RoundName(m.Round, rounds),
                Side(m.HomeEntryId, m.HomeSource, m, m.Position * 2),
                Side(m.AwayEntryId, m.AwaySource, m, m.Position * 2 + 1),
                m.IsBye, m.WinnerSide, m.Outcome, ScoringRules.Parse(m.Scores), LiveView.Of(m.LiveScore, m.WinnerSide),
                score is null ? null : new(score.HomeWon, score.AwayWon, score.NeedsDecider, m.LineupsPublished,
                    showLines
                        ? m.Lines.OrderBy(l => l.Number).Select(l => new LineView(
                            l.Number, l.IsDoubles, l.IsDecider,
                            Players(l.HomePlayer1, l.HomePlayer2), Players(l.AwayPlayer1, l.AwayPlayer2),
                            l.WinnerSide, l.Outcome, ScoringRules.Parse(l.Scores),
                            LiveView.Of(l.LiveScore, l.WinnerSide))).ToList()
                        : []));
        }

        var hasKnockout = division.DrawType == DrawType.GroupsThenKnockout;
        var groups = showDraw
            ? Progress.Groups(division).Select(g => new GroupView(
                g.Number, division.DrawType == DrawType.RoundRobin ? "Standings" : g.Name,
                g.IsComplete, g.NeedsLots,
                g.Rows.Select((r, i) => new RowView(r.EntryId, names[r.EntryId], r.Won, r.Lost,
                    r.GameDifference, r.PointDifference, g.IsComplete && r.NeedsLot,
                    hasKnockout && i < division.AdvancePerGroup)).ToList())).ToList()
            : [];

        return new(division.Id, division.Name, division.Sport, division.Type, division.DrawType,
            division.Pairing, ScoringRules.Get(division.Scoring).ToView(),
            division.GroupCount, division.AdvancePerGroup,
            new(division.TeamMin, division.TeamMax, division.BattleDoubles, division.BattleSingles,
                division.MaxMatchesPerPlayer, division.AllowRepeatPairs, division.BattleTieBreak),
            division.HidePlaces, division.DrawStatus, matches.Any(Progress.HasResult), division.Entries.Count,
            division.Entries.OrderBy(e => e.Seed ?? int.MaxValue).ThenBy(e => e.Id)
                .Select(e => new EntryView(e.Id, names[e.Id], isPublic && !showDraw ? null : e.Seed, e.Lot,
                    e.Players.OrderBy(p => p.Id).Select(Player).ToList())).ToList(),
            isPublic ? [] : division.Players.Where(p => p.EntryId is null)
                .OrderBy(p => p.Id).Select(Player).ToList(),
            groups,
            matches.OrderBy(m => m.Stage).ThenBy(m => m.GroupNumber).ThenBy(m => m.Round)
                .ThenBy(m => m.Position).Select(Match).ToList(),
            new(division.SignUpOpen, SignUpRules.IsOpen(division), SignUpRules.Kind(division),
                division.SignUpClosesOn, division.SignUpLimit, SignUpRules.Taken(division)),
            isPublic ? [] : division.SignUps.Where(s => s.Status != SignUpStatus.Approved)
                .OrderBy(s => s.Id).Select(s =>
                {
                    var (state, place) = SignUpRules.State(division, s);
                    return new SignUpView(s.Id, s.Code, state, place, s.CreatedAt, s.TeamName, s.People());
                }).ToList());
    }

    internal static string PlaceOf(Match match, Division division) => match.Stage == MatchStage.Group
        ? $"{(division.DrawType == DrawType.RoundRobin ? "" : $"Group {(char)('A' + match.GroupNumber!.Value)}, ")}Round {match.Round}"
        : RoundName(match.Round, division.Matches.Where(m => m.Stage == MatchStage.Knockout).Max(m => m.Round));

    private static string RoundName(int round, int rounds) => (rounds - round) switch
    {
        0 => "Final",
        1 => "Semifinals",
        2 => "Quarterfinals",
        var left => $"Round of {1 << (left + 1)}",
    };

    private static string ShortRound(int round, int rounds) => (rounds - round) switch
    {
        1 => "SF ",
        2 => "QF ",
        var left => $"R{1 << (left + 1)} match ",
    };
}
