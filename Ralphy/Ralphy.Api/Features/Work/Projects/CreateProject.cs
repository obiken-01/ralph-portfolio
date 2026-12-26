using Ralphy.Domain.Entities.Work;
using Ralphy.Domain.Enums;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Projects;

public class CreateProject(AppDbContext db)
{
    public async Task<ProjectDetail> HandleAsync(
        int userId, CreateProjectRequest request, CancellationToken ct)
    {
        var project = new Project
        {
            Name = request.Name.Trim(),
            Description = request.Description,
            ColorHex = request.ColorHex,
            Status = request.Status,
            StartDate = request.StartDate,
            TargetEndDate = request.TargetEndDate,
            OwnerUserId = userId,

            // The creator's membership row is not optional and not deferred: a
            // project with no members is invisible to everyone, its owner included.
            Members = [new ProjectMember { WorkUserId = userId, Role = ProjectRole.Admin }],
        };

        db.Projects.Add(project);
        await db.SaveChangesAsync(ct);

        return await db.ProjectDetailAsync(userId, project.PublicId, ct);
    }
}
