using Microsoft.EntityFrameworkCore;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.Setup;

public class ListTournaments(AppDbContext db)
{
    public async Task<List<TournamentView>> HandleAsync(int organizerId, CancellationToken ct)
    {
        var tournaments = await db.Tournaments.AsNoTracking().Include(t => t.Divisions).Include(t => t.Logos)
            .Where(t => t.OrganizerId == organizerId)
            .OrderByDescending(t => t.StartDate).ThenByDescending(t => t.Id)
            .ToListAsync(ct);
        return tournaments.Select(t => t.ToView()).ToList();
    }
}
