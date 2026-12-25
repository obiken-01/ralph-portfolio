using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Ralphy.Domain.Entities.Tournaments;
using Ralphy.Domain.Enums;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.Organizers;

internal static class OrganizerRules
{
    public static IRuleBuilderOptions<T, string> OrganizerPassword<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().WithMessage("Enter a password.")
            .MinimumLength(10).WithMessage("Use at least 10 characters.")
            .MaximumLength(72).WithMessage("Use at most 72 characters.");

    public static async Task<TournamentOrganizer> FindOrganizerAsync(
        this AppDbContext db, int id, CancellationToken ct) =>
        await db.TournamentOrganizers.FirstOrDefaultAsync(o => o.Id == id, ct)
        ?? throw new KeyNotFoundException("Organizer not found");

    /// <summary>Tracked rather than a bulk update, so it saves together with the change behind it.</summary>
    public static async Task EndAllSessionsAsync(this AppDbContext db, int organizerId, CancellationToken ct)
    {
        var active = await db.RefreshTokens
            .Where(t => t.UserId == organizerId && t.UserType == UserType.Organizer && t.RevokedAt == null)
            .ToListAsync(ct);
        foreach (var token in active)
            token.RevokedAt = DateTime.UtcNow;
    }
}
