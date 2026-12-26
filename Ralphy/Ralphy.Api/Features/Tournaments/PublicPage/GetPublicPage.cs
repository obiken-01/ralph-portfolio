using Microsoft.EntityFrameworkCore;
using Ralphy.Api.Features.Tournaments.Logos;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Api.Data;

namespace Ralphy.Api.Features.Tournaments.PublicPage;

public record PublicTournament(
    string Name, string Slug, DateOnly StartDate, DateOnly EndDate, string Venue,
    DateTime? FinishedAt, string? Logo, List<LogoView> Logos, List<DivisionView> Divisions);

/// <summary>Everything the shared link shows, without anything still in draft.</summary>
public class GetPublicPage(AppDbContext db)
{
    public async Task<PublicTournament> HandleAsync(string slug, CancellationToken ct)
    {
        var tournament = await db.Tournaments.AsNoTracking().Include(t => t.Logos)
            .FirstOrDefaultAsync(t => t.Slug == slug, ct)
            ?? throw new KeyNotFoundException("Tournament not found");

        var divisions = await db.TournamentDivisions.AsNoTrackingWithIdentityResolution().WithDraw()
            .Where(d => d.TournamentId == tournament.Id).OrderBy(d => d.Id).ToListAsync(ct);

        var views = divisions.Select(d => d.ToView(isPublic: true)).ToList();
        // Only names the page shows anyway, so a club that is hidden does not come out here.
        var shown = views.SelectMany(d => d.Entries)
            .SelectMany(e => e.Players.Select(p => p.Club).Append(e.Name)).OfType<string>()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return new(tournament.Name, tournament.Slug, tournament.StartDate, tournament.EndDate, tournament.Venue,
            tournament.FinishedAt, tournament.OwnLogo(), tournament.Logos.Where(l => shown.Contains(l.Name)).ToViews(), views);
    }
}
