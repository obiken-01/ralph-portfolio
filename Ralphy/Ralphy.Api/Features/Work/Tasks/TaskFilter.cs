using Microsoft.EntityFrameworkCore;
using Ralphy.Api.Features.Work.Projects;
using Ralphy.Domain.Entities.Work;
using Ralphy.Domain.Enums;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Tasks;

/// <summary>What the list and its export can be asked for. The export ignores the page.</summary>
public class TaskQuery
{
    public Guid? ProjectPublicId { get; set; }
    public WorkItemStatus? Status { get; set; }
    public WorkItemPriority? Priority { get; set; }
    public int? LabelId { get; set; }

    /// <summary>"me", "unassigned", or a user's public id.</summary>
    public string? Assignee { get; set; }

    // Dates without a time, because Postgres refuses a time without a zone.
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public string? SortBy { get; set; } = "createdAt";
    public string? SortDir { get; set; } = "desc";
}

internal static class TaskFilter
{
    /// <summary>The tasks that match, sorted, starting from what this person may see.</summary>
    public static async Task<IQueryable<WorkItem>> MatchingTasksAsync(
        this AppDbContext db, int userId, TaskQuery query, CancellationToken ct)
    {
        var tasks = await db.Cards(userId).InProjectAsync(db, userId, query.ProjectPublicId, ct);
        tasks = await tasks.AssignedToAsync(db, userId, query.Assignee, ct);

        if (query.Status is not null) tasks = tasks.Where(w => w.Status == query.Status);
        if (query.Priority is not null) tasks = tasks.Where(w => w.Priority == query.Priority);
        if (query.LabelId is not null) tasks = tasks.Where(w => w.WorkItemLabels.Any(l => l.LabelId == query.LabelId));
        if (query.From is { } from) tasks = tasks.Where(w => w.DueDate >= from || w.StartDate >= from);
        if (query.To is { } to) tasks = tasks.Where(w => w.StartDate <= to || w.DueDate <= to);
        if (!string.IsNullOrWhiteSpace(query.Search)) tasks = tasks.Containing(db, query.Search.Trim());

        return (query.SortBy, query.SortDir) switch
        {
            ("dueDate", "asc") => tasks.OrderBy(w => w.DueDate),
            ("dueDate", _) => tasks.OrderByDescending(w => w.DueDate),
            ("priority", "asc") => tasks.OrderBy(w => w.Priority),
            ("priority", _) => tasks.OrderByDescending(w => w.Priority),
            ("title", "asc") => tasks.OrderBy(w => w.Title),
            ("title", _) => tasks.OrderByDescending(w => w.Title),
            _ => tasks.OrderByDescending(w => w.CreatedAt),
        };
    }

    public static async Task<IQueryable<WorkItem>> InProjectAsync(
        this IQueryable<WorkItem> tasks, AppDbContext db, int userId, Guid? projectPublicId, CancellationToken ct)
    {
        if (projectPublicId is null)
            return tasks;

        var project = await db.VisibleProjectAsync(userId, projectPublicId.Value, ct);
        return tasks.Where(w => w.ProjectId == project.Id);
    }

    /// <param name="assignee">"me", "unassigned", or a user's public id. Empty means everyone.</param>
    public static async Task<IQueryable<WorkItem>> AssignedToAsync(
        this IQueryable<WorkItem> tasks, AppDbContext db, int userId, string? assignee, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(assignee))
            return tasks;

        if (assignee.Equals("me", StringComparison.OrdinalIgnoreCase))
            return tasks.Where(w => w.AssigneeUserId == userId);

        if (assignee.Equals("unassigned", StringComparison.OrdinalIgnoreCase))
            return tasks.Where(w => w.AssigneeUserId == null);

        if (!Guid.TryParse(assignee, out var publicId))
            throw new ArgumentException("Assignee must be \"me\", \"unassigned\", or a user id.");

        var assigneeId = await db.UserIdAsync(publicId, ct);
        return tasks.Where(w => w.AssigneeUserId == assigneeId);
    }

    /// <summary>ILike is Npgsql-only; SQLite (the test provider) needs the fallback.</summary>
    private static IQueryable<WorkItem> Containing(this IQueryable<WorkItem> tasks, AppDbContext db, string search)
    {
        if (db.Database.IsNpgsql())
        {
            var term = $"%{search}%";
            return tasks.Where(w => EF.Functions.ILike(w.Title, term)
                                 || EF.Functions.ILike(w.Summary ?? "", term));
        }

        var lower = search.ToLower();
        return tasks.Where(w => w.Title.ToLower().Contains(lower)
                             || (w.Summary ?? "").ToLower().Contains(lower));
    }
}
