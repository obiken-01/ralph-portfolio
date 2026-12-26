using Ralphy.Domain.Entities.Work;
using Ralphy.Domain.Enums;

namespace Ralphy.Domain.Interfaces.Repositories.Work
{
    /// <summary>
    /// Only what WorkItemService still needs; the project endpoints use the database
    /// directly (Ralphy.Api/Features/Work/Projects). Goes away when tasks move too.
    /// </summary>
    public interface IProjectRepository
    {
        Task<Project?> GetByPublicIdAsync(int userId, Guid publicId, CancellationToken ct = default);

        /// <summary>Null when the user is not a member, which is also "not visible".</summary>
        Task<ProjectRole?> GetRoleAsync(int userId, int projectId, CancellationToken ct = default);
    }
}
