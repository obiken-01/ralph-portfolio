using Microsoft.EntityFrameworkCore;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Auth;

public class RefreshSession(AppDbContext db, WorkSessions sessions)
{
    /// <summary>
    /// A refresh token works once. The offline app signs people out on a 401, so
    /// that is only for a session that is really over; a fault must stay a 500.
    /// </summary>
    public async Task<WorkSession> HandleAsync(SessionRequest request, CancellationToken ct)
    {
        var token = await sessions.FindAsync(request.RefreshToken, ct);

        if (!token.IsActive)
            throw new UnauthorizedAccessException("Refresh token is expired or revoked");

        var user = await db.WorkUsers.FirstOrDefaultAsync(u => u.Id == token.UserId, ct)
            ?? throw new UnauthorizedAccessException("User not found");

        if (!user.IsActive)
            throw new UnauthorizedAccessException("Account is deactivated");

        var session = sessions.Start(user);
        token.RevokedAt = DateTime.UtcNow;
        token.ReplacedByToken = session.RefreshToken;
        await db.SaveChangesAsync(ct);
        return session;
    }
}
