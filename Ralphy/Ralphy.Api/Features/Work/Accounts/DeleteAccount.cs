using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Accounts;

public class DeleteAccount(AppDbContext db)
{
    public async Task HandleAsync(Guid publicId, CancellationToken ct)
    {
        db.WorkUsers.Remove(await db.AccountAsync(publicId, ct));
        await db.SaveChangesAsync(ct);
    }
}
