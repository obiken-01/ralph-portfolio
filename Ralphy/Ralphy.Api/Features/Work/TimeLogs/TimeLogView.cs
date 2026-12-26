using Ralphy.Domain.Entities.Work;

namespace Ralphy.Api.Features.Work.TimeLogs;

public class TimeLogView
{
    public int Id { get; set; }
    public Guid PublicId { get; set; }
    public string TaskDescription { get; set; } = string.Empty;
    public DateTime LoggedAt { get; set; }
    public DateTime CreatedAt { get; set; }

    /// <summary>Null until the first edit. An app sends it back as ExpectedUpdatedAt.</summary>
    public DateTime? UpdatedAt { get; set; }

    public decimal Duration { get; set; }

    /// <summary>The task's public id, or null when the hours are not booked on one.</summary>
    public Guid? WorkItemId { get; set; }

    public string? WorkItemTitle { get; set; }
}

internal static class TimeLogViews
{
    /// <summary>The log's task must be loaded.</summary>
    public static TimeLogView ToView(this TimeLog log) => new()
    {
        Id = log.Id,
        PublicId = log.PublicId,
        TaskDescription = log.TaskDescription,
        LoggedAt = log.LoggedAt,
        CreatedAt = log.CreatedAt,
        UpdatedAt = log.UpdatedAt,
        Duration = log.Duration,
        WorkItemId = log.WorkItem?.PublicId,
        WorkItemTitle = log.WorkItem?.Title,
    };
}
