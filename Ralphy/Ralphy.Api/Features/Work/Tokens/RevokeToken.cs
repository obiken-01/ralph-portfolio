using Microsoft.EntityFrameworkCore;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Tokens;

public class RevokeToken(AppDbContext db)
{
    public async Task HandleAsync(int userId, int id, CancellationToken ct)
    {
        var token = await db.PersonalAccessTokens.FirstOrDefaultAsync(t => t.Id == id && t.WorkUserId == userId, ct)
            ?? throw new KeyNotFoundException("Token not found");

        if (token.RevokedAt is not null)
            throw new InvalidOperationException("That token is already revoked.");

        token.RevokedAt = DateTime.UtcNow;
        token.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }
}
