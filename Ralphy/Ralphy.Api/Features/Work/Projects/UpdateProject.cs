using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Projects;

public class UpdateProject(AppDbContext db)
{
    public async Task<ProjectDetail> HandleAsync(
        int userId, Guid publicId, UpdateProjectRequest request, CancellationToken ct)
    {
        var project = await db.ProjectToManageAsync(userId, publicId, ct);

        project.Name = request.Name.Trim();
        project.Description = request.Description;
        project.ColorHex = request.ColorHex;
        project.Status = request.Status;
        project.StartDate = request.StartDate;
        project.TargetEndDate = request.TargetEndDate;
        project.ActualEndDate = request.ActualEndDate;
        project.DisplayOrder = request.DisplayOrder;
        project.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);

        return await db.ProjectDetailAsync(userId, publicId, ct);
    }
}
