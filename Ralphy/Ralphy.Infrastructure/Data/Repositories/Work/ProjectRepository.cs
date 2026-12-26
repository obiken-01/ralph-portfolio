using Microsoft.EntityFrameworkCore;
using Ralphy.Domain.Entities.Work;
using Ralphy.Domain.Enums;
using Ralphy.Domain.Interfaces.Repositories.Work;

namespace Ralphy.Infrastructure.Data.Repositories.Work
{
    public class ProjectRepository : IProjectRepository
    {
        private readonly AppDbContext _db;

        public ProjectRepository(AppDbContext db) => _db = db;

        public Task<Project?> GetByPublicIdAsync(int userId, Guid publicId, CancellationToken ct = default) =>
            _db.Projects.VisibleTo(userId).FirstOrDefaultAsync(p => p.PublicId == publicId, ct);

        /// <summary>
        /// Null means "not a member", which is the same answer as "no such
        /// project" as far as the caller is concerned — do not leak the difference.
        /// </summary>
        public async Task<ProjectRole?> GetRoleAsync(int userId, int projectId, CancellationToken ct = default)
        {
            var member = await _db.ProjectMembers
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.ProjectId == projectId && m.WorkUserId == userId, ct);

            return member?.Role;
        }
    }
}
