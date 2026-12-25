using Ralphy.Api.Features.Tournaments.Rules;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Domain.Entities.Tournaments;
using Ralphy.Domain.Enums.Tournaments;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.Results;

/// <summary>Enters or corrects a result. A whole group battle can only be a walkover here.</summary>
public class SaveResult(AppDbContext db)
{
    public async Task<DivisionView> HandleAsync(
        int matchId, int organizerId, ResultRequest request, bool force, CancellationToken ct)
    {
        var (division, match) = await db.OwnedMatchAsync(matchId, organizerId, ct);
        Apply(division, match, request, force);
        return await db.SaveAsync(division, ct);
    }

    /// <summary>Also used when a scorer finishes a match.</summary>
    internal static void Apply(Division division, Match match, ResultRequest request, bool force)
    {
        ResultRules.EnsurePlayable(division, match);

        if (division.Type == DivisionType.GroupBattle)
        {
            if (request.Outcome != MatchOutcome.Walkover)
                throw new InvalidOperationException("Enter the result of each match in the battle.");
            OwnedDivisions.Confirm(Progress.HasResult(match), force,
                "This replaces the results already entered for this battle.");
            Progress.Clear(match);
        }

        (match.WinnerSide, match.Scores) = request.Check(ScoringRules.Get(division.Scoring));
        match.Outcome = request.Outcome;

        ResultRules.CarryThrough(division, match, force);
    }
}

/// <summary>Takes a result back, as if the match had not been played.</summary>
public class ClearResult(AppDbContext db)
{
    public async Task<DivisionView> HandleAsync(
        int matchId, int organizerId, bool force, CancellationToken ct)
    {
        var (division, match) = await db.OwnedMatchAsync(matchId, organizerId, ct);
        ResultRules.EnsurePlayable(division, match);
        OwnedDivisions.Confirm(match.Lines.Any(l => l.WinnerSide is not null), force,
            "This removes the line-ups and results of the whole battle.");

        Progress.Clear(match);
        ResultRules.CarryThrough(division, match, force);
        return await db.SaveAsync(division, ct);
    }
}
