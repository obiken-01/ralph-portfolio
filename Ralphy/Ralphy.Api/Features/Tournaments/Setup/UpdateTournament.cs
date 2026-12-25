using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.Setup;

public class UpdateTournament(AppDbContext db)
{
    public async Task<TournamentView> HandleAsync(
        int id, int organizerId, SaveTournamentRequest request, CancellationToken ct)
    {
        var tournament = await db.OwnedTournamentAsync(id, organizerId, ct);
        tournament.Name = request.Name.Trim();
        tournament.StartDate = request.StartDate;
        tournament.EndDate = request.EndDate;
        tournament.Venue = request.Venue.Trim();
        tournament.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return tournament.ToView();
    }
}
