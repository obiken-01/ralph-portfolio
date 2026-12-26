using Microsoft.EntityFrameworkCore;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Tokens;

public class ListTokens(AppDbContext db)
{
    public async Task<List<TokenView>> HandleAsync(int userId, CancellationToken ct) =>
        (await db.PersonalAccessTokens
            .Where(t => t.WorkUserId == userId)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(ct))
        .Select(t => t.ToView())
        .ToList();
}
