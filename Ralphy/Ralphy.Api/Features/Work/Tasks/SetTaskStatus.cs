using Ralphy.Domain.Enums;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Tasks;

public class SetTaskStatusRequest
{
    public WorkItemStatus Status { get; set; }

    /// <summary>When it was really finished, for a change made offline. Read only when the status is Done.</summary>
    public DateTime? CompletedAt { get; set; }
}

public class SetTaskStatus(AppDbContext db)
{
    /// <summary>The status menu. Unlike a drag it names no place, so the card goes last in its column.</summary>
    public async Task<TaskCard> HandleAsync(
        int userId, Guid publicId, SetTaskStatusRequest request, CancellationToken ct)
    {
        var task = await db.TaskToChangeAsync(userId, publicId, ct);

        task.ChangeStatus(request.Status, request.CompletedAt);
        task.BoardOrder = await db.NextBoardOrderAsync(userId, request.Status, task.ProjectId, ct);
        task.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        return await db.TaskCardAsync(userId, publicId, ct);
    }
}
