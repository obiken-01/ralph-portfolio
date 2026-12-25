using Microsoft.EntityFrameworkCore;
using Ralphy.Domain.Entities.Tournaments;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.Logos;

/// <summary>The logo of one club or team.</summary>
public record LogoView(string Name, string Logo);

internal static class LogoRules
{
    public static bool IsNamed(this TournamentLogo logo, string name) =>
        string.Equals(logo.Name, name, StringComparison.OrdinalIgnoreCase);

    /// <summary>The tournament's own logo, if it has one.</summary>
    public static string? OwnLogo(this Tournament tournament) =>
        tournament.Logos.FirstOrDefault(l => l.Name.Length == 0)?.Logo;

    public static List<LogoView> ToViews(this IEnumerable<TournamentLogo> logos) =>
        logos.Where(l => l.Name.Length > 0).OrderBy(l => l.Name).Select(l => new LogoView(l.Name, l.Logo)).ToList();

    /// <summary>A renamed team keeps its logo, unless the old name is still a club's or another team's.</summary>
    public static async Task FollowTeamAsync(
        this AppDbContext db, int tournamentId, int entryId, string? from, string to, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(from) || from == to)
            return;

        var logos = await db.TournamentLogos.Where(l => l.TournamentId == tournamentId).ToListAsync(ct);
        var logo = logos.FirstOrDefault(l => l.IsNamed(from));
        if (logo is null || logos.Any(l => l != logo && l.IsNamed(to)))
            return;

        var old = from.ToLower();
        var isStillUsed =
            await db.TournamentPlayers.AnyAsync(
                p => p.Division.TournamentId == tournamentId && p.Club != null && p.Club.ToLower() == old, ct)
            || await db.TournamentEntries.AnyAsync(
                e => e.Id != entryId && e.Division.TournamentId == tournamentId
                    && e.TeamName != null && e.TeamName.ToLower() == old, ct);
        if (!isStillUsed)
            logo.Name = to;
    }
}
