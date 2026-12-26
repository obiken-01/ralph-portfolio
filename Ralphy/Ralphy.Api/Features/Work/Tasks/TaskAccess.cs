using Microsoft.EntityFrameworkCore;
using Ralphy.Api.Features.Work.Projects;
using Ralphy.Domain.Entities.Work;
using Ralphy.Domain.Enums;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Tasks;

/// <summary>How the handlers in this slice reach a task, and who may do what with it.</summary>
internal static class TaskAccess
{
    /// <summary>
    /// The same answer for "not yours to see" and "no such task", so a guessed id
    /// does not reveal that the task exists.
    /// </summary>
    public static KeyNotFoundException NotFound() => new("Work item not found");

    /// <summary>
    /// A task the caller may change. Seeing it is not enough: a Viewer sees a
    /// project's tasks and must not be able to change them. A task without a
    /// project needs no second check, because only its creator can see it.
    /// </summary>
    public static async Task<WorkItem> TaskToChangeAsync(
        this AppDbContext db, int userId, Guid publicId, CancellationToken ct)
    {
        var task = await db.WorkItems.VisibleTo(userId).FirstOrDefaultAsync(w => w.PublicId == publicId, ct)
            ?? throw NotFound();

        if (task.ProjectId is { } projectId)
            await db.EnsureCanWorkInAsync(userId, projectId, ct);

        return task;
    }

    /// <summary>For booking hours: any task the caller can see, so hours can't land on a stranger's.</summary>
    public static async Task<int> VisibleTaskIdAsync(
        this AppDbContext db, int userId, Guid publicId, CancellationToken ct) =>
        await db.WorkItems.VisibleTo(userId)
            .Where(w => w.PublicId == publicId)
            .Select(w => (int?)w.Id)
            .FirstOrDefaultAsync(ct) ?? throw NotFound();

    /// <summary>The project a task is about to be put in.</summary>
    public static async Task<int> ProjectToWorkInAsync(
        this AppDbContext db, int userId, Guid projectPublicId, CancellationToken ct)
    {
        var project = await db.VisibleProjectAsync(userId, projectPublicId, ct);
        await db.EnsureCanWorkInAsync(userId, project.Id, ct);
        return project.Id;
    }

    /// <summary>
    /// Where an edit or a drag leaves the task: a project id moves it there,
    /// clearProject takes it out, and silence keeps it where it is. Silence must
    /// not mean "take it out", or a client that leaves the field away makes the
    /// task vanish from its board.
    /// </summary>
    public static async Task<int?> TargetProjectAsync(
        this AppDbContext db, int userId, WorkItem task, Guid? projectPublicId, bool clearProject, CancellationToken ct)
    {
        // Seeing the source proves nothing about the destination, so it is checked too.
        if (projectPublicId is { } destination)
            return await db.ProjectToWorkInAsync(userId, destination, ct);

        if (!clearProject)
            return task.ProjectId;

        // Without a project the task is private to its creator, so anyone else
        // doing this would hide it from the whole project.
        if (task.ProjectId is not null && task.CreatedByUserId != userId)
            throw new UnauthorizedAccessException("Only the creator can detach this task from its project.");

        return null;
    }

    /// <summary>Someone outside the project could not see the task, so would never learn they had it.</summary>
    public static async Task<int?> AssigneeAsync(
        this AppDbContext db, Guid? assigneePublicId, int? projectId, CancellationToken ct)
    {
        if (assigneePublicId is null)
            return null;

        var assigneeId = await db.UserIdAsync(assigneePublicId.Value, ct);

        if (projectId is not null
            && !await db.ProjectMembers.AnyAsync(m => m.ProjectId == projectId && m.WorkUserId == assigneeId, ct))
            throw new InvalidOperationException("That person is not a member of this project.");

        return assigneeId;
    }

    public static async Task<int> UserIdAsync(this AppDbContext db, Guid publicId, CancellationToken ct) =>
        await db.WorkUsers.Where(u => u.PublicId == publicId).Select(u => (int?)u.Id).FirstOrDefaultAsync(ct)
            ?? throw new KeyNotFoundException("Assignee not found");

    private static async Task EnsureCanWorkInAsync(
        this AppDbContext db, int userId, int projectId, CancellationToken ct)
    {
        if (!await db.ProjectMembers.AnyAsync(
            m => m.ProjectId == projectId && m.WorkUserId == userId && m.Role >= ProjectRole.Member, ct))
            throw new UnauthorizedAccessException("This action requires the Member role on the project.");
    }
}
