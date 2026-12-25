using Microsoft.EntityFrameworkCore;
using Ralphy.Api.Features.Tournaments.Entries;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Domain.Entities.Tournaments;
using Ralphy.Domain.Enums.Tournaments;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.SignUps;

/// <summary>
/// Turns a sign-up into players of the division. One that waits for a place, or was
/// declined before, can be approved too.
/// </summary>
public class ApproveSignUp(AppDbContext db)
{
    public async Task<DivisionView> HandleAsync(int id, int organizerId, bool force, CancellationToken ct)
    {
        var (division, signUp) = await db.OwnedSignUpAsync(id, organizerId, ct);
        division.EnsureNoDraw();
        if (signUp.Status == SignUpStatus.Approved)
            throw new InvalidOperationException("This sign-up is already approved.");
        OwnedDivisions.Confirm(SignUpRules.IsFull(division), force,
            $"This division is full: {SignUpRules.Taken(division)} of {division.SignUpLimit}. Approve one more?");

        foreach (var player in AddEntries.AddTo(division, new(signUp.TeamName, signUp.People())))
            signUp.Players.Add(player);

        signUp.Status = SignUpStatus.Approved;
        signUp.UpdatedAt = DateTime.UtcNow;
        return await db.SaveAsync(division, ct);
    }
}

public class DeclineSignUp(AppDbContext db)
{
    public async Task<DivisionView> HandleAsync(int id, int organizerId, CancellationToken ct)
    {
        var (division, signUp) = await db.OwnedSignUpAsync(id, organizerId, ct);
        if (signUp.Status != SignUpStatus.Pending)
            throw new InvalidOperationException("This sign-up is already decided. Remove the entry instead.");

        signUp.Status = SignUpStatus.Declined;
        signUp.UpdatedAt = DateTime.UtcNow;
        return await db.SaveAsync(division, ct);
    }
}

internal static class OwnedSignUps
{
    public static async Task<(Division Division, SignUp SignUp)> OwnedSignUpAsync(
        this AppDbContext db, int id, int organizerId, CancellationToken ct)
    {
        var divisionId = await db.TournamentSignUps.Where(s => s.Id == id)
            .Select(s => (int?)s.DivisionId).FirstOrDefaultAsync(ct)
            ?? throw new KeyNotFoundException("Sign-up not found");

        var division = await db.OwnedDivisionAsync(divisionId, organizerId, ct);
        return (division, division.SignUps.Single(s => s.Id == id));
    }
}
