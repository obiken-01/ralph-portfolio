using Microsoft.EntityFrameworkCore;
using Ralphy.Api.Features.Work.Tasks;
using Ralphy.Domain.Entities.Work;
using Ralphy.Domain.Exceptions;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.TimeLogs;

public class CreateTimeLog(AppDbContext db)
{
    public async Task<TimeLogView> HandleAsync(int userId, CreateTimeLogRequest request, CancellationToken ct)
    {
        // A token outlives the account it was issued to by a few minutes.
        if (!await db.WorkUsers.AnyAsync(u => u.Id == userId, ct))
            throw new UnauthorizedAccessException("Unauthorized");

        // An app that lost the answer to its first try sends the log again.
        if (request.PublicId is { } sentBefore && await StoredAsync(userId, sentBefore, ct) is { } stored)
            return stored;

        var log = new TimeLog
        {
            PublicId = request.PublicId ?? Guid.NewGuid(),
            TaskDescription = request.TaskDescription,
            LoggedAt = WorkTimeZone.ToUtc(request.LoggedAt),
            Duration = request.Duration,
            WorkUserId = userId,
            WorkItemId = request.WorkItemId is { } task ? await db.VisibleTaskIdAsync(userId, task, ct) : null,
        };
        db.TimeLogs.Add(log);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DuplicateKeyException)
        {
            // Two tries arrived together and the other one won: answer with that
            // log. If it isn't ours, the id is someone else's and this is a 409.
            if (await StoredAsync(userId, log.PublicId, ct) is { } winner)
                return winner;

            throw;
        }

        return (await db.OwnTimeLogAsync(userId, log.Id, ct)).ToView();
    }

    private async Task<TimeLogView?> StoredAsync(int userId, Guid publicId, CancellationToken ct) =>
        (await db.TimeLogs.OwnedBy(userId)
            .Include(t => t.WorkItem)
            .FirstOrDefaultAsync(t => t.PublicId == publicId, ct))?.ToView();
}
