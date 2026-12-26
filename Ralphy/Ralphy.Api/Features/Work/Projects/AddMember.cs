using Microsoft.EntityFrameworkCore;
using Ralphy.Domain.Entities.Work;
using Ralphy.Domain.Enums;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Projects;

public class AddMemberRequest
{
    public Guid UserPublicId { get; set; }
    public ProjectRole Role { get; set; } = ProjectRole.Member;
}

public class AddMember(AppDbContext db)
{
    public async Task<MemberView> HandleAsync(
        int userId, Guid publicId, AddMemberRequest request, CancellationToken ct)
    {
        var project = await db.ProjectToManageAsync(userId, publicId, ct);

        var user = await db.WorkUsers.FirstOrDefaultAsync(u => u.PublicId == request.UserPublicId, ct)
            ?? throw new KeyNotFoundException("User not found");

        if (await db.ProjectMembers.AnyAsync(m => m.ProjectId == project.Id && m.WorkUserId == user.Id, ct))
            throw new InvalidOperationException("That person is already a member.");

        var member = new ProjectMember { ProjectId = project.Id, User = user, Role = request.Role };
        db.ProjectMembers.Add(member);
        await db.SaveChangesAsync(ct);

        return member.ToView(project);
    }
}
