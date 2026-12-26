using Microsoft.EntityFrameworkCore;
using Ralphy.Api.Data;
using Ralphy.Api.Features.Tournaments.Shared;

namespace Ralphy.Api.Features.Tournaments.Setup;

/// <summary>Locks the scores and draws, and closes sign-up. The organizer can reopen it.</summary>
public class FinishTournament(AppDbContext db)
{
    public async Task<TournamentView> HandleAsync(int id, int organizerId, bool force, CancellationToken ct)
    {
        var tournament = await db.OwnedTournamentAsync(id, organizerId, ct);
        if (tournament.FinishedAt is not null)
            return tournament.ToView();

        var open = await db.TournamentMatches.CountAsync(
            m => m.Division.TournamentId == id && !m.IsBye && m.WinnerSide == null, ct);
        OwnedDivisions.Confirm(open > 0, force,
            $"{(open == 1 ? "1 match has" : $"{open} matches have")} no result yet. Finish the tournament anyway?");

        tournament.FinishedAt = DateTime.UtcNow;
        foreach (var division in tournament.Divisions)
            division.SignUpOpen = false;
        await db.SaveChangesAsync(ct);
        return tournament.ToView();
    }
}

public class ReopenTournament(AppDbContext db)
{
    public async Task<TournamentView> HandleAsync(int id, int organizerId, CancellationToken ct)
    {
        var tournament = await db.OwnedTournamentAsync(id, organizerId, ct);
        tournament.FinishedAt = null;
        await db.SaveChangesAsync(ct);
        return tournament.ToView();
    }
}
