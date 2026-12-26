using Microsoft.EntityFrameworkCore;
using Ralphy.Application.Common;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.TimeLogs;

public class ListTimeLogs(AppDbContext db)
{
    public async Task<PagedResult<TimeLogView>> HandleAsync(int userId, TimeLogQuery query, CancellationToken ct)
    {
        var page = Math.Max(query.Page, 1);
        var pageSize = query.PageSize < 1 ? 20 : query.PageSize;

        var logs = await db.MatchingTimeLogsAsync(userId, query, ct);
        var total = await logs.CountAsync(ct);
        var items = await logs
            .Include(t => t.WorkItem)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return new PagedResult<TimeLogView>
        {
            Items = items.Select(t => t.ToView()).ToList(),
            TotalCount = total,
            Page = page,
            PageSize = pageSize,
        };
    }
}
