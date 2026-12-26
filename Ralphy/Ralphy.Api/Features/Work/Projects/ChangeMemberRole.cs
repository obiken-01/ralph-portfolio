using Ralphy.Domain.Enums;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Projects;

public class ChangeMemberRoleRequest
{
    public ProjectRole Role { get; set; }
}

public class ChangeMemberRole(AppDbContext db)
{
    public async Task<MemberView> HandleAsync(
        int userId, Guid publicId, Guid memberPublicId, ChangeMemberRoleRequest request, CancellationToken ct)
    {
        var project = await db.ProjectToManageAsync(userId, publicId, ct);
        var member = await db.MemberAsync(project, memberPublicId, ct);

        // Demoting the owner would let an Admin lock them out of their own
        // project; the owner's Admin row is fixed.
        if (member.WorkUserId == project.OwnerUserId && request.Role != ProjectRole.Admin)
            throw new InvalidOperationException("The project owner must remain an Admin.");

        member.Role = request.Role;
        member.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        return member.ToView(project);
    }
}
