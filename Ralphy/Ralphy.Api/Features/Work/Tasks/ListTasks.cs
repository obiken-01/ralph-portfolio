using Microsoft.EntityFrameworkCore;
using Ralphy.Application.Common;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Tasks;

public class ListTasks(AppDbContext db)
{
    public async Task<PagedResult<TaskCard>> HandleAsync(int userId, TaskQuery query, CancellationToken ct)
    {
        var page = Math.Max(query.Page, 1);
        var pageSize = query.PageSize is < 1 or > 200 ? 25 : query.PageSize;

        var tasks = await db.MatchingTasksAsync(userId, query, ct);
        var total = await tasks.CountAsync(ct);
        var items = await tasks.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        return new PagedResult<TaskCard>
        {
            Items = items.Select(w => w.ToCard()).ToList(),
            TotalCount = total,
            Page = page,
            PageSize = pageSize,
        };
    }
}
