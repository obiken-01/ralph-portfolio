using Microsoft.EntityFrameworkCore;
using Ralphy.Infrastructure.Data;
using System.Text;

namespace Ralphy.Api.Features.Work.TimeLogs;

public class ExportTimeLogs(AppDbContext db)
{
    /// <summary>A CSV of everything that matches, not just one page.</summary>
    public async Task<byte[]> HandleAsync(int userId, TimeLogQuery query, CancellationToken ct)
    {
        var logs = await (await db.MatchingTimeLogsAsync(userId, query, ct)).ToListAsync(ct);
        var zone = WorkTimeZone.Resolve(query.Tz);

        var csv = new StringBuilder();
        csv.AppendLine("LoggedAt,Duration (hrs),TaskDescription");

        foreach (var log in logs)
        {
            var loggedAt = WorkTimeZone.ToLocal(log.LoggedAt, zone).ToString("yyyy-MM-dd HH:mm");
            var description = log.TaskDescription.Replace("\"", "\"\"");
            csv.AppendLine($"\"{loggedAt}\",\"{log.Duration}\",\"{description}\"");
        }

        return Encoding.UTF8.GetBytes(csv.ToString());
    }
}
