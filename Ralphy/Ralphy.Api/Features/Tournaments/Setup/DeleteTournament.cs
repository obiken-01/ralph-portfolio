using Microsoft.EntityFrameworkCore;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Domain.Interfaces;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.Setup;

public class DeleteTournament(AppDbContext db, ICloudinaryService cloudinary)
{
    public async Task HandleAsync(int id, int organizerId, bool force, CancellationToken ct)
    {
        var tournament = await db.OwnedTournamentAsync(id, organizerId, ct);
        var hasEntries = await db.TournamentPlayers.AnyAsync(p => p.Division.TournamentId == id, ct)
            || await db.TournamentSignUps.AnyAsync(s => s.Division.TournamentId == id, ct);
        OwnedDivisions.Confirm(hasEntries, force,
            "This deletes the tournament with all its players, sign-ups, draws and results.");

        var pictures = tournament.Logos.Select(l => l.PublicId).OfType<string>().ToList();
        db.Tournaments.Remove(tournament);
        await db.SaveChangesAsync(ct);
        await cloudinary.DeleteManyAsync(pictures);
    }
}
