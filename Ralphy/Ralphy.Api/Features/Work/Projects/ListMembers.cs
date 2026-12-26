using Microsoft.EntityFrameworkCore;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Projects;

public class ListMembers(AppDbContext db)
{
    public async Task<List<MemberView>> HandleAsync(int userId, Guid publicId, CancellationToken ct)
    {
        var project = await db.VisibleProjectAsync(userId, publicId, ct);

        var members = await db.ProjectMembers
            .Include(m => m.User)
            .Where(m => m.ProjectId == project.Id)
            .OrderByDescending(m => m.Role)
            .ThenBy(m => m.User.Username)
            .ToListAsync(ct);

        return members.Select(m => m.ToView(project)).ToList();
    }
}
