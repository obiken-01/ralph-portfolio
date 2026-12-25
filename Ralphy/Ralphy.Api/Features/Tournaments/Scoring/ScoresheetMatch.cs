using Microsoft.EntityFrameworkCore;
using Ralphy.Api.Features.Tournaments.Results;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Domain.Entities.Tournaments;
using Ralphy.Domain.Enums.Tournaments;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.Scoring;

/// <summary>What a scoresheet is about: a match, or one match inside a group battle.</summary>
internal sealed record ScoresheetMatch(Division Division, Match Match, BattleLine? Line)
{
    public Side? Winner => Line is null ? Match.WinnerSide : Line.WinnerSide;
    public MatchOutcome Outcome => Line?.Outcome ?? Match.Outcome;
    public string Scores => Line?.Scores ?? Match.Scores;

    public List<Player> Home => Line is null
        ? Entry(Match.HomeEntryId) : [.. new[] { Line.HomePlayer1, Line.HomePlayer2 }.OfType<Player>()];
    public List<Player> Away => Line is null
        ? Entry(Match.AwayEntryId) : [.. new[] { Line.AwayPlayer1, Line.AwayPlayer2 }.OfType<Player>()];

    public string PlayersKey => $"{string.Join(',', Home.Select(p => p.Id))}-{string.Join(',', Away.Select(p => p.Id))}";

    private List<Player> Entry(int? id) =>
        [.. Division.Entries.Single(e => e.Id == id).Players.OrderBy(p => p.Id)];

    public static ScoresheetMatch Of(Division division, int matchId, int line)
    {
        var match = division.Matches.Single(m => m.Id == matchId);
        ResultRules.EnsurePlayable(division, match);
        if (division.Type != DivisionType.GroupBattle)
            return new(division, match, null);
        if (!match.LineupsPublished)
            throw new InvalidOperationException("Publish the line-ups first.");
        return new(division, match, ResultRules.Line(match, line));
    }
}

internal static class Scoresheets
{
    /// <summary>A sheet with everything around it, found by the code in the scorer's link.</summary>
    public static async Task<(Scoresheet Sheet, ScoresheetMatch About)> ScoresheetAsync(
        this AppDbContext db, string code, CancellationToken ct)
    {
        var sheet = await db.TournamentScoresheets.Include(s => s.Match)
            .FirstOrDefaultAsync(s => s.Code == code, ct)
            ?? throw new KeyNotFoundException("This scoring link does not work any more. Ask the organizer for a new one.");

        var division = await db.TournamentDivisions.WithDraw().Include(d => d.Tournament).Include(d => d.SignUps)
            .FirstAsync(d => d.Id == sheet.Match.DivisionId, ct);
        return (sheet, ScoresheetMatch.Of(division, sheet.MatchId, sheet.LineNumber));
    }
}
