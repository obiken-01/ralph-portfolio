using Microsoft.EntityFrameworkCore;
using Ralphy.Domain.Entities.Work;
using Ralphy.Domain.Enums;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Projects;

/// <summary>How the handlers in this slice reach a project: never without asking who is asking.</summary>
internal static class ProjectAccess
{
    /// <summary>
    /// The same answer for "not a member" and "no such project", so a guessed id
    /// does not reveal that the project exists.
    /// </summary>
    public static KeyNotFoundException NotFound() => new("Project not found");

    /// <summary>A project the caller may look at.</summary>
    public static async Task<Project> VisibleProjectAsync(
        this AppDbContext db, int userId, Guid publicId, CancellationToken ct) =>
        await db.Projects.VisibleTo(userId).FirstOrDefaultAsync(p => p.PublicId == publicId, ct)
            ?? throw NotFound();

    /// <summary>A project the caller may change, which takes the Admin role.</summary>
    public static async Task<Project> ProjectToManageAsync(
        this AppDbContext db, int userId, Guid publicId, CancellationToken ct)
    {
        var project = await db.VisibleProjectAsync(userId, publicId, ct);

        var isAdmin = await db.ProjectMembers.AnyAsync(
            m => m.ProjectId == project.Id && m.WorkUserId == userId && m.Role == ProjectRole.Admin, ct);

        return isAdmin
            ? project
            : throw new UnauthorizedAccessException("This action requires the Admin role on the project.");
    }

    public static async Task<ProjectMember> MemberAsync(
        this AppDbContext db, Project project, Guid memberPublicId, CancellationToken ct)
    {
        var user = await db.WorkUsers.FirstOrDefaultAsync(u => u.PublicId == memberPublicId, ct)
            ?? throw new KeyNotFoundException("User not found");

        return await db.ProjectMembers
            .Include(m => m.User)
            .FirstOrDefaultAsync(m => m.ProjectId == project.Id && m.WorkUserId == user.Id, ct)
            ?? throw new KeyNotFoundException("That person is not a member of this project.");
    }
}
