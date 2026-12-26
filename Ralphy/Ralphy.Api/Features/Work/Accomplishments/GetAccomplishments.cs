using Microsoft.EntityFrameworkCore;
using Ralphy.Domain.Entities.Work;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Accomplishments;

/// <summary>Time logs per day, in the form the accomplishment report needs.</summary>
public class AccomplishmentReport
{
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public decimal TotalHours { get; set; }
    public List<AccomplishmentDay> Days { get; set; } = new();
}

public class AccomplishmentDay
{
    public DateOnly Date { get; set; }
    public string DayOfWeek { get; set; } = string.Empty;

    /// <summary>Marked rather than left out: whoever writes the report decides.</summary>
    public bool IsWeekend { get; set; }

    public decimal TotalHours { get; set; }
    public List<AccomplishmentEntry> Entries { get; set; } = new();
}

public class AccomplishmentEntry
{
    /// <summary>Null for hours that are not booked on a task.</summary>
    public Guid? WorkItemPublicId { get; set; }

    /// <summary>The task's title, or the log's own description without one.</summary>
    public string Title { get; set; } = string.Empty;

    public string? ProjectName { get; set; }
    public string? Status { get; set; }
    public decimal Hours { get; set; }
    public List<string> Descriptions { get; set; } = new();
}

public class GetAccomplishments(AppDbContext db)
{
    public async Task<AccomplishmentReport> HandleAsync(
        int userId, DateOnly from, DateOnly to, string? timeZone, CancellationToken ct)
    {
        if (to < from)
            throw new ArgumentException("The end of the range cannot precede its start.");

        var zone = WorkTimeZone.Resolve(timeZone);
        var start = WorkTimeZone.StartOfDayUtc(from, zone);
        var end = WorkTimeZone.StartOfDayUtc(to.AddDays(1), zone);

        var logs = await db.TimeLogs.OwnedBy(userId)
            .Include(t => t.WorkItem!.Project)
            .Where(t => t.LoggedAt >= start && t.LoggedAt < end)
            .OrderBy(t => t.LoggedAt)
            .ToListAsync(ct);

        // Grouped by the day where the person was: 7:30 in the morning in Manila
        // is still the day before in UTC.
        var days = logs
            .GroupBy(t => DateOnly.FromDateTime(WorkTimeZone.ToLocal(t.LoggedAt, zone)))
            .OrderBy(day => day.Key)
            .Select(ToDay)
            .ToList();

        return new AccomplishmentReport
        {
            From = from,
            To = to,
            TotalHours = days.Sum(d => d.TotalHours),
            Days = days,
        };
    }

    private static AccomplishmentDay ToDay(IGrouping<DateOnly, TimeLog> day) => new()
    {
        Date = day.Key,
        DayOfWeek = day.Key.DayOfWeek.ToString(),
        IsWeekend = day.Key.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday,
        TotalHours = day.Sum(t => t.Duration),

        // Several logs on one task are one accomplishment. A log without a task
        // stands alone.
        Entries = day
            .GroupBy(t => (t.WorkItemId, LogId: t.WorkItemId is null ? t.Id : 0))
            .Select(ToEntry)
            .OrderByDescending(e => e.Hours)
            .ThenBy(e => e.Title)
            .ToList(),
    };

    private static AccomplishmentEntry ToEntry(IEnumerable<TimeLog> logs)
    {
        var task = logs.First().WorkItem;

        return new AccomplishmentEntry
        {
            WorkItemPublicId = task?.PublicId,
            Title = task?.Title ?? logs.First().TaskDescription,
            ProjectName = task?.Project?.Name,
            Status = task?.Status.ToString(),
            Hours = logs.Sum(t => t.Duration),
            Descriptions = logs
                .Select(t => t.TaskDescription)
                .Where(description => !string.IsNullOrWhiteSpace(description))
                .Distinct()
                .ToList(),
        };
    }
}
