using Microsoft.EntityFrameworkCore;
using Ralphy.Domain.Entities.Work;
using Ralphy.Domain.Exceptions;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Tasks;

public class CreateTask(AppDbContext db)
{
    public async Task<TaskDetail> HandleAsync(int userId, CreateTaskRequest request, CancellationToken ct)
    {
        int? projectId = request.ProjectPublicId is { } projectPublicId
            ? await db.ProjectToWorkInAsync(userId, projectPublicId, ct)
            : null;

        // An app that lost the answer to its first try sends the task again.
        if (request.PublicId is { } sentBefore && await StoredAsync(userId, sentBefore, ct) is { } stored)
            return stored;

        var task = new WorkItem
        {
            PublicId = request.PublicId ?? Guid.NewGuid(),
            Title = request.Title.Trim(),
            Summary = request.Summary,
            Description = request.Description,
            Status = request.Status,
            CompletedAt = TaskChanges.CompletionTime(request.Status, request.CompletedAt),
            Priority = request.Priority,
            StartDate = request.StartDate,
            DueDate = request.DueDate,
            ProjectId = projectId,
            CreatedByUserId = userId,
            AssigneeUserId = await db.AssigneeAsync(request.AssigneePublicId, projectId, ct),
            BoardOrder = await db.NextBoardOrderAsync(userId, request.Status, projectId, ct),
        };
        await db.SetLabelsAsync(task, request.LabelIds, ct);
        db.WorkItems.Add(task);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DuplicateKeyException)
        {
            // Two tries arrived together and the other one won: answer with that
            // task. If we can't see it, the id is someone else's and this is a 409.
            if (await StoredAsync(userId, task.PublicId, ct) is { } winner)
                return winner;

            throw;
        }

        return await db.TaskDetailAsync(userId, task.PublicId, ct);
    }

    private async Task<TaskDetail?> StoredAsync(int userId, Guid publicId, CancellationToken ct) =>
        (await db.Details(userId).FirstOrDefaultAsync(w => w.PublicId == publicId, ct))?.ToDetail();
}
