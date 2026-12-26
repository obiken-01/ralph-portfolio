using Microsoft.EntityFrameworkCore;
using Ralphy.Api.Features.Tournaments.Rules;
using Ralphy.Api.Entities.Tournaments;
using Ralphy.Api.Entities.Enums.Tournaments;
using Ralphy.Api.Common;
using Ralphy.Api.Data;

namespace Ralphy.Api.Features.Tournaments.Shared;

/// <summary>
/// Every organizer action finds its data here, and only among the organizer's own
/// tournaments: someone else's id is "not found", exactly like one that never existed.
/// </summary>
internal static class OwnedDivisions
{
    public static async Task<Tournament> OwnedTournamentAsync(
        this AppDbContext db, int id, int organizerId, CancellationToken ct) =>
        await db.Tournaments.Include(t => t.Divisions).Include(t => t.Logos)
            .FirstOrDefaultAsync(t => t.Id == id && t.OrganizerId == organizerId, ct)
        ?? throw new KeyNotFoundException("Tournament not found");

    public static async Task<Division> OwnedDivisionAsync(
        this AppDbContext db, int id, int organizerId, CancellationToken ct) =>
        await db.TournamentDivisions.WithDraw().Include(d => d.SignUps)
            .FirstOrDefaultAsync(d => d.Id == id && d.Tournament.OrganizerId == organizerId, ct)
        ?? throw new KeyNotFoundException("Division not found");

    public static async Task<(Division Division, Entry Entry)> OwnedEntryAsync(
        this AppDbContext db, int id, int organizerId, CancellationToken ct)
    {
        var divisionId = await db.TournamentEntries.Where(e => e.Id == id)
            .Select(e => (int?)e.DivisionId).FirstOrDefaultAsync(ct)
            ?? throw new KeyNotFoundException("Entry not found");

        var division = await db.OwnedDivisionAsync(divisionId, organizerId, ct);
        return (division, division.Entries.Single(e => e.Id == id));
    }

    public static async Task<(Division Division, Player Player)> OwnedPlayerAsync(
        this AppDbContext db, int id, int organizerId, CancellationToken ct)
    {
        var divisionId = await db.TournamentPlayers.Where(p => p.Id == id)
            .Select(p => (int?)p.DivisionId).FirstOrDefaultAsync(ct)
            ?? throw new KeyNotFoundException("Player not found");

        var division = await db.OwnedDivisionAsync(divisionId, organizerId, ct);
        return (division, division.Players.Single(p => p.Id == id));
    }

    public static async Task<(Division Division, Match Match)> OwnedMatchAsync(
        this AppDbContext db, int id, int organizerId, CancellationToken ct)
    {
        var divisionId = await db.TournamentMatches.Where(m => m.Id == id)
            .Select(m => (int?)m.DivisionId).FirstOrDefaultAsync(ct)
            ?? throw new KeyNotFoundException("Match not found");

        var division = await db.OwnedDivisionAsync(divisionId, organizerId, ct);
        return (division, division.Matches.Single(m => m.Id == id));
    }

    public static IQueryable<Division> WithDraw(this IQueryable<Division> divisions) =>
        divisions
            .Include(d => d.Players)
            .Include(d => d.Entries).ThenInclude(e => e.Players)
            .Include(d => d.Matches).ThenInclude(m => m.Lines)
            .AsSplitQuery();

    /// <summary>
    /// Saves and marks the division as changed, so that of two people changing the
    /// same draw at once the second is told, instead of undoing the first. Every change
    /// to a division ends here, so this is also where a finished tournament refuses it.
    /// </summary>
    public static async Task<DivisionView> SaveAsync(
        this AppDbContext db, Division division, CancellationToken ct)
    {
        await db.EnsureNotFinishedAsync(division, ct);
        division.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return division.ToView();
    }

    public static async Task EnsureNotFinishedAsync(
        this AppDbContext db, Division division, CancellationToken ct) =>
        (await db.Tournaments.AsNoTracking().FirstAsync(t => t.Id == division.TournamentId, ct)).EnsureNotFinished();

    public static void EnsureNotFinished(this Tournament tournament)
    {
        if (tournament.FinishedAt is not null)
            throw new InvalidOperationException(
                "This tournament is finished, so its scores and draws are locked. The organizer can reopen it.");
    }

    public static void EnsureNoDraw(this Division division)
    {
        if (division.DrawStatus != DrawStatus.None)
            throw new InvalidOperationException("Remove the draw first. It was made from these entries.");
    }

    public static bool HasResults(this Division division) =>
        division.Matches.Any(Progress.HasResult);

    /// <summary>
    /// Refuses a change that would throw results away until the organizer confirms.
    /// The client recognises <c>needsConfirmation</c>, asks, and sends it again with force.
    /// </summary>
    public static void Confirm(bool isDestructive, bool force, string message)
    {
        if (isDestructive && !force)
            throw new ConflictException(message, new { NeedsConfirmation = true });
    }
}
