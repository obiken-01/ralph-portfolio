using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Tasks;

public class GetTask(AppDbContext db)
{
    public Task<TaskDetail> HandleAsync(int userId, Guid publicId, CancellationToken ct) =>
        db.TaskDetailAsync(userId, publicId, ct);
}
