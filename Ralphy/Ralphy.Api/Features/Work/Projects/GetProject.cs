using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Projects;

public class GetProject(AppDbContext db)
{
    public Task<ProjectDetail> HandleAsync(int userId, Guid publicId, CancellationToken ct) =>
        db.ProjectDetailAsync(userId, publicId, ct);
}
