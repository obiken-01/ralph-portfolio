using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Accounts;

public class SetAccountActive(AppDbContext db)
{
    public async Task HandleAsync(Guid publicId, bool isActive, CancellationToken ct)
    {
        var user = await db.AccountAsync(publicId, ct);

        user.IsActive = isActive;
        user.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }
}
