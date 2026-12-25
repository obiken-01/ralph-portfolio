using Microsoft.EntityFrameworkCore;
using Ralphy.Api.Features.Tournaments.Auth;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.Organizers;

public class ListOrganizers(AppDbContext db)
{
    public Task<List<OrganizerView>> HandleAsync(CancellationToken ct) =>
        db.TournamentOrganizers.OrderBy(o => o.Name)
            .Select(o => new OrganizerView(o.Id, o.Name, o.Email, o.IsActive))
            .ToListAsync(ct);
}
