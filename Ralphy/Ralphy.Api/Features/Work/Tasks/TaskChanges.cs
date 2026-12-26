using Microsoft.EntityFrameworkCore;
using Ralphy.Domain.Entities.Work;
using Ralphy.Domain.Enums;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Tasks;

/// <summary>Changes that more than one handler makes, so that each has one meaning.</summary>
internal static class TaskChanges
{
    /// <summary>
    /// The one way a status changes, whether by the menu, a drag or the form. If
    /// one of them skipped the completion time, the task would look finished and be
    /// missing from the report.
    /// </summary>
    /// <param name="completedAt">
    /// When the work was really finished, for a change made offline: a task done on
    /// Monday and synced on Wednesday must report Monday. Null means now.
    /// </param>
    public static void ChangeStatus(this WorkItem task, WorkItemStatus status, DateTime? completedAt)
    {
        // Saving the same status again must not move the completion time.
        if (task.Status == status)
            return;

        task.Status = status;
        task.CompletedAt = CompletionTime(status, completedAt);
    }

    public static DateTime? CompletionTime(WorkItemStatus status, DateTime? completedAt) =>
        status == WorkItemStatus.Done ? ToUtc(completedAt ?? DateTime.UtcNow) : null;

    /// <summary>
    /// Postgres refuses a time without a zone, so that one is read as UTC. A local
    /// time is converted, because only relabelling it would shift it by hours.
    /// </summary>
    public static DateTime ToUtc(DateTime value) =>
        value.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(value, DateTimeKind.Utc)
            : value.ToUniversalTime();

    /// <summary>The end of a board column, as this person sees it.</summary>
    public static async Task<int> NextBoardOrderAsync(
        this AppDbContext db, int userId, WorkItemStatus status, int? projectId, CancellationToken ct)
    {
        var last = await db.WorkItems.VisibleTo(userId)
            .Where(w => w.Status == status && w.ProjectId == projectId)
            .MaxAsync(w => (int?)w.BoardOrder, ct);

        return (last ?? -1) + 1;
    }

    /// <summary>Makes the task's labels exactly these. Its current labels must be loaded.</summary>
    public static async Task SetLabelsAsync(
        this AppDbContext db, WorkItem task, List<int> labelIds, CancellationToken ct)
    {
        var wanted = labelIds.Distinct().ToList();
        var known = await db.Labels.Where(l => wanted.Contains(l.Id)).Select(l => l.Id).ToListAsync(ct);
        var unknown = wanted.Except(known).ToList();

        if (unknown.Count > 0)
            throw new KeyNotFoundException($"Unknown label id(s): {string.Join(", ", unknown)}");

        foreach (var old in task.WorkItemLabels.Where(wl => !wanted.Contains(wl.LabelId)).ToList())
            task.WorkItemLabels.Remove(old);

        foreach (var added in wanted.Except(task.WorkItemLabels.Select(wl => wl.LabelId)).ToList())
            task.WorkItemLabels.Add(new WorkItemLabel { LabelId = added });
    }
}
