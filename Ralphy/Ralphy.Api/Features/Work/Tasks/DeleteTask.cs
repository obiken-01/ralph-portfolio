using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Tasks;

public class DeleteTask(AppDbContext db)
{
    public async Task HandleAsync(int userId, Guid publicId, CancellationToken ct)
    {
        db.WorkItems.Remove(await db.TaskToChangeAsync(userId, publicId, ct));
        await db.SaveChangesAsync(ct);
    }
}
