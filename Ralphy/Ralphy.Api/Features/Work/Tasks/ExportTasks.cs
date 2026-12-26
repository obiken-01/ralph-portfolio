using Microsoft.EntityFrameworkCore;
using Ralphy.Infrastructure.Data;
using System.Text;

namespace Ralphy.Api.Features.Work.Tasks;

public class ExportTasks(AppDbContext db)
{
    /// <summary>A CSV of everything that matches, not just one page.</summary>
    public async Task<byte[]> HandleAsync(int userId, TaskQuery query, CancellationToken ct)
    {
        var tasks = await (await db.MatchingTasksAsync(userId, query, ct)).ToListAsync(ct);

        var csv = new StringBuilder();
        csv.AppendLine("Title,Status,Priority,Project,Assignee,StartDate,DueDate,Labels");

        foreach (var task in tasks)
            csv.AppendLine(string.Join(",", new[]
            {
                task.Title,
                task.Status.ToString(),
                task.Priority.ToString(),
                task.Project?.Name,
                task.Assignee?.Username,
                task.StartDate?.ToString("yyyy-MM-dd"),
                task.DueDate?.ToString("yyyy-MM-dd"),
                string.Join("; ", task.WorkItemLabels.Select(wl => wl.Label.Name)),
            }.Select(Quoted)));

        return Encoding.UTF8.GetBytes(csv.ToString());
    }

    private static string Quoted(string? value) => $"\"{value?.Replace("\"", "\"\"")}\"";
}
