using Microsoft.EntityFrameworkCore;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.PublicPage;

public record PublicTournament(
    string Name, string Slug, DateOnly StartDate, DateOnly EndDate, string Venue, List<DivisionView> Divisions);

/// <summary>Everything the shared link shows, without anything still in draft.</summary>
public class GetPublicPage(AppDbContext db)
{
    public async Task<PublicTournament> HandleAsync(string slug, CancellationToken ct)
    {
        var tournament = await db.Tournaments.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Slug == slug, ct)
            ?? throw new KeyNotFoundException("Tournament not found");

        var divisions = await db.TournamentDivisions.AsNoTrackingWithIdentityResolution().WithDraw()
            .Where(d => d.TournamentId == tournament.Id).OrderBy(d => d.Id).ToListAsync(ct);

        return new(tournament.Name, tournament.Slug, tournament.StartDate, tournament.EndDate,
            tournament.Venue, divisions.Select(d => d.ToView(isPublic: true)).ToList());
    }
}
