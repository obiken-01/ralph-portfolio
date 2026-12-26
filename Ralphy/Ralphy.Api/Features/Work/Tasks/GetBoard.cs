using Microsoft.EntityFrameworkCore;
using Ralphy.Domain.Enums;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Tasks;

/// <summary>
/// A column for every status, empty ones too, because the site draws the board from
/// this answer. A new status then needs no change there.
/// </summary>
public class Board
{
    public List<BoardColumn> Columns { get; set; } = new();
}

public class BoardColumn
{
    public string Status { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public int Count { get; set; }
    public List<TaskCard> Items { get; set; } = new();
}

public class GetBoard(AppDbContext db)
{
    public async Task<Board> HandleAsync(int userId, Guid? projectPublicId, string? assignee, CancellationToken ct)
    {
        var tasks = await db.Cards(userId).InProjectAsync(db, userId, projectPublicId, ct);
        tasks = await tasks.AssignedToAsync(db, userId, assignee, ct);

        var byStatus = (await tasks
                .Where(w => w.Status != WorkItemStatus.Cancelled)
                .OrderBy(w => w.BoardOrder)
                .ToListAsync(ct))
            .ToLookup(w => w.Status, w => w.ToCard());

        return new Board
        {
            Columns = Enum.GetValues<WorkItemStatus>()
                .Where(status => status != WorkItemStatus.Cancelled)
                .Select(status => new BoardColumn
                {
                    Status = status.ToString(),
                    DisplayName = status == WorkItemStatus.InProgress ? "In Progress" : status.ToString(),
                    Count = byStatus[status].Count(),
                    Items = byStatus[status].ToList(),
                })
                .ToList(),
        };
    }
}
