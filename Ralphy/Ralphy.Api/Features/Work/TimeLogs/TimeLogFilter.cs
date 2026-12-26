using Ralphy.Api.Features.Work.Tasks;
using Ralphy.Domain.Entities.Work;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.TimeLogs;

/// <summary>What the list and its export can be asked for. The export ignores the page.</summary>
public class TimeLogQuery
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }

    /// <summary>
    /// Where the person is, such as "Asia/Manila", which is also the default. From
    /// and To are days there, and the export prints times there.
    /// </summary>
    public string? Tz { get; set; }

    public string? Search { get; set; }

    /// <summary>A task's public id, for only the hours booked on it.</summary>
    public Guid? WorkItemId { get; set; }

    public string? SortBy { get; set; } = "loggedAt";
    public string? SortDir { get; set; } = "desc";
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

internal static class TimeLogFilter
{
    /// <summary>The caller's own logs that match, sorted.</summary>
    public static async Task<IQueryable<TimeLog>> MatchingTimeLogsAsync(
        this AppDbContext db, int userId, TimeLogQuery query, CancellationToken ct)
    {
        var logs = db.TimeLogs.OwnedBy(userId);
        var zone = WorkTimeZone.Resolve(query.Tz);

        if (query.WorkItemId is { } taskPublicId)
        {
            var taskId = await db.VisibleTaskIdAsync(userId, taskPublicId, ct);
            logs = logs.Where(t => t.WorkItemId == taskId);
        }

        if (query.From is { } from)
        {
            var start = WorkTimeZone.StartOfDayUtc(from, zone);
            logs = logs.Where(t => t.LoggedAt >= start);
        }

        if (query.To is { } to)
        {
            var end = WorkTimeZone.StartOfDayUtc(to.AddDays(1), zone);
            logs = logs.Where(t => t.LoggedAt < end);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.ToLower();
            logs = logs.Where(t => t.TaskDescription.ToLower().Contains(search));
        }

        var newestFirst = "desc".Equals(query.SortDir, StringComparison.OrdinalIgnoreCase);

        if ("createdAt".Equals(query.SortBy, StringComparison.OrdinalIgnoreCase))
            return newestFirst ? logs.OrderByDescending(t => t.CreatedAt) : logs.OrderBy(t => t.CreatedAt);

        return newestFirst ? logs.OrderByDescending(t => t.LoggedAt) : logs.OrderBy(t => t.LoggedAt);
    }
}
