using Microsoft.EntityFrameworkCore;
using Ralphy.Domain.Entities.Work;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.TimeLogs;

internal static class TimeLogAccess
{
    /// <summary>One of the caller's own logs, with its task. Someone else's does not exist for them.</summary>
    public static async Task<TimeLog> OwnTimeLogAsync(
        this AppDbContext db, int userId, int id, CancellationToken ct) =>
        await db.TimeLogs.OwnedBy(userId).Include(t => t.WorkItem).FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new KeyNotFoundException("Time log not found");
}
