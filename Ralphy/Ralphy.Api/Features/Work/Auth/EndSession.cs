using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Auth;

public class EndSession(AppDbContext db, WorkSessions sessions)
{
    public async Task HandleAsync(SessionRequest request, CancellationToken ct)
    {
        var token = await sessions.FindAsync(request.RefreshToken, ct);

        if (!token.IsActive)
            throw new UnauthorizedAccessException("Refresh token is already revoked");

        token.RevokedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }
}
