using Microsoft.EntityFrameworkCore;
using Ralphy.Api.Features.Work.Accounts;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Auth;

public class GetMe(AppDbContext db)
{
    /// <summary>401 rather than 404: a token whose account is gone is no longer a sign-in.</summary>
    public async Task<AccountView> HandleAsync(int userId, CancellationToken ct) =>
        (await db.WorkUsers.FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new UnauthorizedAccessException("User not found")).ToView();
}
