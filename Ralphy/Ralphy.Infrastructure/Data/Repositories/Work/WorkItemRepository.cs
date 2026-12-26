using Microsoft.EntityFrameworkCore;
using Ralphy.Domain.Entities.Work;
using Ralphy.Domain.Interfaces.Repositories.Work;

namespace Ralphy.Infrastructure.Data.Repositories.Work
{
    public class WorkItemRepository : IWorkItemRepository
    {
        private readonly AppDbContext _db;

        public WorkItemRepository(AppDbContext db) => _db = db;

        public Task<WorkItem?> GetByPublicIdAsync(int userId, Guid publicId, CancellationToken ct = default) =>
            _db.WorkItems.VisibleTo(userId).FirstOrDefaultAsync(w => w.PublicId == publicId, ct);
    }
}
