using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Projects;

public class RemoveMember(AppDbContext db)
{
    public async Task HandleAsync(int userId, Guid publicId, Guid memberPublicId, CancellationToken ct)
    {
        var project = await db.ProjectToManageAsync(userId, publicId, ct);
        var member = await db.MemberAsync(project, memberPublicId, ct);

        if (member.WorkUserId == project.OwnerUserId)
            throw new InvalidOperationException("The project owner cannot be removed.");

        db.ProjectMembers.Remove(member);
        await db.SaveChangesAsync(ct);
    }
}
