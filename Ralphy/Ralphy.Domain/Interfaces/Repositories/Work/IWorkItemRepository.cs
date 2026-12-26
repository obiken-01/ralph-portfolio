using Ralphy.Domain.Entities.Work;

namespace Ralphy.Domain.Interfaces.Repositories.Work
{
    /// <summary>
    /// Only what TimeLogService still needs, to link hours to a task the caller can
    /// see; the task endpoints use the database directly
    /// (Ralphy.Api/Features/Work/Tasks). Goes away when time logs move too.
    /// </summary>
    public interface IWorkItemRepository
    {
        Task<WorkItem?> GetByPublicIdAsync(int userId, Guid publicId, CancellationToken ct = default);
    }
}
