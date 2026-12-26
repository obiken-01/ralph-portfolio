using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Projects;

public class DeleteProject(AppDbContext db)
{
    public async Task HandleAsync(int userId, Guid publicId, CancellationToken ct)
    {
        var project = await db.VisibleProjectAsync(userId, publicId, ct);

        // Deletion is the owner's alone: an Admin member cannot destroy someone
        // else's project along with everyone's work in it.
        if (project.OwnerUserId != userId)
            throw new UnauthorizedAccessException("Only the project owner can delete it.");

        // Members and milestones go with it; its tasks stay and become standalone.
        db.Projects.Remove(project);
        await db.SaveChangesAsync(ct);
    }
}
