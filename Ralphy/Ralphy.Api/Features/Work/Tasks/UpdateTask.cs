using Ralphy.Domain.Exceptions;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Tasks;

public class UpdateTask(AppDbContext db)
{
    public async Task<TaskDetail> HandleAsync(
        int userId, Guid publicId, UpdateTaskRequest request, CancellationToken ct)
    {
        var task = await db.TaskToChangeAsync(userId, publicId, ct);

        // Loads the labels that are about to change, and is the answer if we refuse.
        var current = await db.TaskDetailAsync(userId, publicId, ct);
        EnsureNotOutdated(current, request.ExpectedUpdatedAt);

        var projectId = await db.TargetProjectAsync(
            userId, task, request.ProjectPublicId, request.ClearProject, ct);

        task.Title = request.Title.Trim();
        task.Summary = request.Summary;
        task.Description = request.Description;
        task.Priority = request.Priority;
        task.StartDate = request.StartDate;
        task.DueDate = request.DueDate;
        task.ProjectId = projectId;
        task.AssigneeUserId = await db.AssigneeAsync(request.AssigneePublicId, projectId, ct);
        task.UpdatedAt = DateTime.UtcNow;
        task.ChangeStatus(request.Status, request.CompletedAt);
        await db.SetLabelsAsync(task, request.LabelIds, ct);

        await db.SaveChangesAsync(ct);

        return await db.TaskDetailAsync(userId, publicId, ct);
    }

    /// <summary>Refuses an edit made offline against a copy that has changed since.</summary>
    private static void EnsureNotOutdated(TaskDetail current, DateTime? expectedUpdatedAt)
    {
        if (expectedUpdatedAt is null)
            return;

        // UpdatedAt is empty until the first edit, so the creation time stands in.
        // The second of slack is because Postgres and .NET round times differently.
        if ((current.UpdatedAt ?? current.CreatedAt) > TaskChanges.ToUtc(expectedUpdatedAt.Value).AddSeconds(1))
            throw new ConflictException("This task was changed since you last saw it.", current);
    }
}
