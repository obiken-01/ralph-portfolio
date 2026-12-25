using Ralphy.Api.Features.Tournaments.Rules;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Domain.Entities.Tournaments;
using Ralphy.Domain.Enums.Tournaments;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.Results;

/// <summary>Enters or corrects one match inside a group battle.</summary>
public class SaveLineResult(AppDbContext db)
{
    public async Task<DivisionView> HandleAsync(
        int matchId, int number, int organizerId, ResultRequest request, bool force, CancellationToken ct)
    {
        var (division, match) = await db.OwnedMatchAsync(matchId, organizerId, ct);
        Apply(division, match, number, request, force);
        return await db.SaveAsync(division, ct);
    }

    /// <summary>Also used when a scorer finishes a match.</summary>
    internal static void Apply(Division division, Match match, int number, ResultRequest request, bool force)
    {
        ResultRules.EnsurePlayable(division, match);
        var line = ResultRules.Line(match, number);
        if (!match.LineupsPublished)
            throw new InvalidOperationException("Publish the line-ups before you enter results.");

        (line.WinnerSide, line.Scores) = request.Check(ScoringRules.Get(division.Scoring));
        line.Outcome = request.Outcome;

        ResultRules.ScoreBattle(division, match);
        ResultRules.CarryThrough(division, match, force);
    }
}

public class ClearLineResult(AppDbContext db)
{
    public async Task<DivisionView> HandleAsync(
        int matchId, int number, int organizerId, bool force, CancellationToken ct)
    {
        var (division, match) = await db.OwnedMatchAsync(matchId, organizerId, ct);
        ResultRules.EnsurePlayable(division, match);
        var line = ResultRules.Line(match, number);

        line.WinnerSide = null;
        line.Outcome = MatchOutcome.Played;
        line.Scores = string.Empty;
        line.LiveScore = null;

        ResultRules.ScoreBattle(division, match);
        ResultRules.CarryThrough(division, match, force);
        return await db.SaveAsync(division, ct);
    }
}
