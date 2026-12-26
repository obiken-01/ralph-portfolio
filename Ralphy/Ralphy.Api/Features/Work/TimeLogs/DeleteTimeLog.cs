using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.TimeLogs;

public class DeleteTimeLog(AppDbContext db)
{
    public async Task HandleAsync(int userId, int id, CancellationToken ct)
    {
        db.TimeLogs.Remove(await db.OwnTimeLogAsync(userId, id, ct));
        await db.SaveChangesAsync(ct);
    }
}
