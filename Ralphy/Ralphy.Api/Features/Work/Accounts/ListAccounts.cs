using Microsoft.EntityFrameworkCore;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Accounts;

public class ListAccounts(AppDbContext db)
{
    public async Task<List<AccountView>> HandleAsync(CancellationToken ct) =>
        (await db.WorkUsers.OrderBy(u => u.Username).ToListAsync(ct)).Select(u => u.ToView()).ToList();
}
