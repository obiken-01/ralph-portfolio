using Microsoft.EntityFrameworkCore;
using Ralphy.Api.Features.Work.Labels;
using Ralphy.Domain.Entities.Work;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Tasks;

/// <summary>A task in the list and on the board.</summary>
public class TaskCard
{
    public Guid PublicId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Summary { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Priority { get; set; } = string.Empty;
    public DateOnly? StartDate { get; set; }
    public DateOnly? DueDate { get; set; }
    public int BoardOrder { get; set; }
    public Guid? ProjectPublicId { get; set; }
    public string? ProjectName { get; set; }
    public string? ProjectColorHex { get; set; }
    public Guid? AssigneePublicId { get; set; }
    public string? AssigneeDisplayName { get; set; }
    public List<LabelView> Labels { get; set; } = new();
}

public class TaskDetail : TaskCard
{
    public string? Description { get; set; }
    public DateTime? CompletedAt { get; set; }
    public Guid CreatedByPublicId { get; set; }
    public string CreatedByDisplayName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    /// <summary>The caller's own hours, never the whole team's.</summary>
    public decimal TotalHoursLogged { get; set; }

    public List<LoggedTime> TimeLogs { get; set; } = new();
}

public class LoggedTime
{
    public int Id { get; set; }
    public string TaskDescription { get; set; } = string.Empty;
    public decimal Duration { get; set; }
    public DateTime LoggedAt { get; set; }
}

internal static class TaskViews
{
    /// <summary>The tasks this person may see, with everything a card shows.</summary>
    public static IQueryable<WorkItem> Cards(this AppDbContext db, int userId) =>
        db.WorkItems.VisibleTo(userId)
            .Include(w => w.Project)
            .Include(w => w.Assignee)
            .Include(w => w.WorkItemLabels).ThenInclude(wl => wl.Label);

    /// <summary>
    /// The same, with what the detail page adds. The hours are filtered to the
    /// caller: being in a project shows you its tasks, not other people's hours.
    /// </summary>
    public static IQueryable<WorkItem> Details(this AppDbContext db, int userId) =>
        db.Cards(userId)
            .Include(w => w.CreatedBy)
            .Include(w => w.TimeLogs.Where(t => t.WorkUserId == userId));

    public static async Task<TaskCard> TaskCardAsync(
        this AppDbContext db, int userId, Guid publicId, CancellationToken ct) =>
        (await db.Cards(userId).FirstOrDefaultAsync(w => w.PublicId == publicId, ct)
            ?? throw TaskAccess.NotFound()).ToCard();

    public static async Task<TaskDetail> TaskDetailAsync(
        this AppDbContext db, int userId, Guid publicId, CancellationToken ct) =>
        (await db.Details(userId).FirstOrDefaultAsync(w => w.PublicId == publicId, ct)
            ?? throw TaskAccess.NotFound()).ToDetail();

    public static TaskCard ToCard(this WorkItem task) => Fill(new TaskCard(), task);

    public static TaskDetail ToDetail(this WorkItem task)
    {
        var detail = Fill(new TaskDetail(), task);

        detail.Description = task.Description;
        detail.CompletedAt = task.CompletedAt;
        detail.CreatedByPublicId = task.CreatedBy.PublicId;
        detail.CreatedByDisplayName = task.CreatedBy.Username;
        detail.CreatedAt = task.CreatedAt;
        detail.UpdatedAt = task.UpdatedAt;
        detail.TotalHoursLogged = task.TimeLogs.Sum(t => t.Duration);
        detail.TimeLogs = task.TimeLogs
            .OrderByDescending(t => t.LoggedAt)
            .Select(t => new LoggedTime
            {
                Id = t.Id,
                TaskDescription = t.TaskDescription,
                Duration = t.Duration,
                LoggedAt = t.LoggedAt,
            })
            .ToList();

        return detail;
    }

    private static T Fill<T>(T card, WorkItem task) where T : TaskCard
    {
        card.PublicId = task.PublicId;
        card.Title = task.Title;
        card.Summary = task.Summary;
        card.Status = task.Status.ToString();
        card.Priority = task.Priority.ToString();
        card.StartDate = task.StartDate;
        card.DueDate = task.DueDate;
        card.BoardOrder = task.BoardOrder;
        card.ProjectPublicId = task.Project?.PublicId;
        card.ProjectName = task.Project?.Name;
        card.ProjectColorHex = task.Project?.ColorHex;
        card.AssigneePublicId = task.Assignee?.PublicId;
        card.AssigneeDisplayName = task.Assignee?.Username;
        card.Labels = task.WorkItemLabels.Select(wl => wl.Label.ToView()).OrderBy(l => l.Name).ToList();
        return card;
    }
}
