using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Tasks;

public class AssignTaskRequest
{
    /// <summary>Null means nobody.</summary>
    public Guid? AssigneePublicId { get; set; }
}

public class AssignTask(AppDbContext db)
{
    public async Task<TaskCard> HandleAsync(
        int userId, Guid publicId, AssignTaskRequest request, CancellationToken ct)
    {
        var task = await db.TaskToChangeAsync(userId, publicId, ct);

        task.AssigneeUserId = await db.AssigneeAsync(request.AssigneePublicId, task.ProjectId, ct);
        task.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        return await db.TaskCardAsync(userId, publicId, ct);
    }
}
