using Microsoft.EntityFrameworkCore;
using Ralphy.Domain.Entities;
using Ralphy.Domain.Enums;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.Auth;

public record SessionTokenRequest(string RefreshToken);

public class RefreshSession(AppDbContext db, OrganizerSessions sessions)
{
    public async Task<OrganizerSession> HandleAsync(SessionTokenRequest request, CancellationToken ct)
    {
        var token = await db.FindOrganizerTokenAsync(request.RefreshToken, ct);
        var organizer = await db.TournamentOrganizers
            .FirstOrDefaultAsync(o => o.Id == token.UserId && o.IsActive, ct)
            ?? throw new UnauthorizedAccessException("Account is deactivated");

        var session = sessions.Start(organizer);
        token.RevokedAt = DateTime.UtcNow;
        token.ReplacedByToken = session.RefreshToken;
        await db.SaveChangesAsync(ct);
        return session;
    }
}

public class EndSession(AppDbContext db)
{
    public async Task HandleAsync(SessionTokenRequest request, CancellationToken ct)
    {
        var token = await db.FindOrganizerTokenAsync(request.RefreshToken, ct);
        token.RevokedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }
}

internal static class OrganizerTokens
{
    public static async Task<RefreshToken> FindOrganizerTokenAsync(
        this AppDbContext db, string value, CancellationToken ct)
    {
        var token = await db.RefreshTokens
            .FirstOrDefaultAsync(t => t.Token == value && t.UserType == UserType.Organizer, ct);

        return token is { IsActive: true }
            ? token
            : throw new UnauthorizedAccessException("Your session has ended. Sign in again.");
    }
}
