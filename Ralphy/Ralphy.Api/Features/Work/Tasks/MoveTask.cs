using Microsoft.EntityFrameworkCore;
using Ralphy.Domain.Entities.Work;
using Ralphy.Domain.Enums;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Tasks;

public class MoveTaskRequest
{
    public WorkItemStatus Status { get; set; }

    /// <summary>The place in the column, counted from 0.</summary>
    public int NewIndex { get; set; }

    /// <summary>When it was really finished, for a drag made offline. Read only when the status is Done.</summary>
    public DateTime? CompletedAt { get; set; }

    /// <summary>Another project to move to. Left out, the card stays in its project.</summary>
    public Guid? ProjectPublicId { get; set; }

    /// <summary>Takes the card out of its project. Ignored when ProjectPublicId is given.</summary>
    public bool ClearProject { get; set; }
}

public class MoveTask(AppDbContext db)
{
    public async Task<TaskCard> HandleAsync(
        int userId, Guid publicId, MoveTaskRequest request, CancellationToken ct)
    {
        var task = await db.TaskToChangeAsync(userId, publicId, ct);

        task.ProjectId = await db.TargetProjectAsync(
            userId, task, request.ProjectPublicId, request.ClearProject, ct);
        task.ChangeStatus(request.Status, request.CompletedAt);
        task.UpdatedAt = DateTime.UtcNow;
        await PlaceInColumnAsync(userId, task, request.NewIndex, ct);

        // If someone else moved one of these cards first, this throws and the
        // client gets a 409, on which the board reloads.
        await db.SaveChangesAsync(ct);

        return await db.TaskCardAsync(userId, publicId, ct);
    }

    /// <summary>
    /// Puts the card in and numbers the whole column again. VisibleTo matters even
    /// here: tasks without a project all share "no project", so without it this
    /// would renumber everyone's private column.
    /// </summary>
    private async Task PlaceInColumnAsync(int userId, WorkItem task, int index, CancellationToken ct)
    {
        var column = await db.WorkItems.VisibleTo(userId)
            .Where(w => w.Status == task.Status && w.ProjectId == task.ProjectId && w.Id != task.Id)
            .OrderBy(w => w.BoardOrder)
            .ToListAsync(ct);

        column.Insert(Math.Clamp(index, 0, column.Count), task);

        for (var i = 0; i < column.Count; i++)
            column[i].BoardOrder = i;
    }
}
