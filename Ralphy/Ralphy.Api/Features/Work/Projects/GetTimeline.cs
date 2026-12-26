using Microsoft.EntityFrameworkCore;
using Ralphy.Domain.Entities.Work;
using Ralphy.Domain.Enums;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Projects;

/// <summary>The Gantt view.</summary>
public class GetTimeline(AppDbContext db)
{
    public async Task<ProjectTimeline> HandleAsync(int userId, Guid publicId, CancellationToken ct)
    {
        var project = await db.Projects.VisibleTo(userId)
            .Include(p => p.Milestones)
            .Include(p => p.WorkItems.Where(w => w.Status != WorkItemStatus.Cancelled))
                .ThenInclude(w => w.Assignee)
            .FirstOrDefaultAsync(p => p.PublicId == publicId, ct)
            ?? throw ProjectAccess.NotFound();

        // An item earns a bar only if it has at least one date. Defaulting the
        // undated to today produces a wall of zero-width bars stacked on the
        // same column, which is worse than showing nothing, so they go in
        // UndatedItems instead and the UI can still list them.
        var dated = project.WorkItems.Where(w => w.StartDate is not null || w.DueDate is not null).ToList();
        var undated = project.WorkItems.Except(dated);

        var milestoneDates = project.Milestones.Select(m => (DateOnly?)m.Date).ToList();
        var starts = dated.Select(w => w.StartDate ?? w.DueDate)
            .Append(project.StartDate).Concat(milestoneDates);
        var ends = dated.Select(w => w.DueDate ?? w.StartDate)
            .Append(project.TargetEndDate).Concat(milestoneDates);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        return new ProjectTimeline
        {
            PublicId = project.PublicId,
            Name = project.Name,
            RangeStart = starts.Min() ?? today,
            RangeEnd = ends.Max() ?? today,
            Items = dated.Select(w => Bar(w, project)).OrderBy(i => i.StartDate).ToList(),
            UndatedItems = undated.Select(w => Bar(w, project)).ToList(),
            Milestones = project.Milestones.ToViews(),
        };
    }

    private static TimelineItem Bar(WorkItem item, Project project) => new()
    {
        PublicId = item.PublicId,
        Title = item.Title,
        // A one-dated item gets a single-day bar rather than an open-ended one.
        StartDate = item.StartDate ?? item.DueDate,
        EndDate = item.DueDate ?? item.StartDate,
        Status = item.Status.ToString(),
        ColorHex = project.ColorHex,
        AssigneePublicId = item.Assignee?.PublicId,
        AssigneeDisplayName = item.Assignee?.Username,
        ProgressPercent = item.Status == WorkItemStatus.Done ? 100 : 0,
    };
}

public class ProjectTimeline
{
    public Guid PublicId { get; init; }
    public string Name { get; init; } = string.Empty;

    /// <summary>The earliest of the task starts, the milestones and the project's own start.</summary>
    public DateOnly RangeStart { get; init; }

    /// <summary>The latest of the task dues, the milestones and the project's own target.</summary>
    public DateOnly RangeEnd { get; init; }

    public List<TimelineItem> Items { get; init; } = [];

    /// <summary>Tasks with no dates at all, so the UI can still show that they exist.</summary>
    public List<TimelineItem> UndatedItems { get; init; } = [];

    public List<MilestoneView> Milestones { get; init; } = [];
}

public class TimelineItem
{
    public Guid PublicId { get; init; }
    public string Title { get; init; } = string.Empty;
    public DateOnly? StartDate { get; init; }
    public DateOnly? EndDate { get; init; }
    public string Status { get; init; } = string.Empty;
    public string? ColorHex { get; init; }
    public Guid? AssigneePublicId { get; init; }
    public string? AssigneeDisplayName { get; init; }

    /// <summary>0 or 100 by status for now; refine once sub-tasks exist.</summary>
    public int ProgressPercent { get; init; }
}
