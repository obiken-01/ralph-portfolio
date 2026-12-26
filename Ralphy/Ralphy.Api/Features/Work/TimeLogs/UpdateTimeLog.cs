using Ralphy.Api.Features.Work.Tasks;
using Ralphy.Domain.Exceptions;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.TimeLogs;

public class UpdateTimeLog(AppDbContext db)
{
    public async Task<TimeLogView> HandleAsync(
        int userId, int id, UpdateTimeLogRequest request, CancellationToken ct)
    {
        var log = await db.OwnTimeLogAsync(userId, id, ct);

        if (WorkConflicts.IsOutdated(request.ExpectedUpdatedAt, log.CreatedAt, log.UpdatedAt))
            throw new ConflictException("This time log was changed since you last saw it.", log.ToView());

        log.TaskDescription = request.TaskDescription;
        log.Duration = request.Duration;
        log.LoggedAt = WorkTimeZone.ToUtc(request.LoggedAt);
        log.WorkItemId = request.WorkItemId is { } task ? await db.VisibleTaskIdAsync(userId, task, ct) : null;
        log.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        return (await db.OwnTimeLogAsync(userId, id, ct)).ToView();
    }
}
