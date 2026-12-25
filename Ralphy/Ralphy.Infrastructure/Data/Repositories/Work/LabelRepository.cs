using Microsoft.EntityFrameworkCore;
using Ralphy.Domain.Entities.Work;
using Ralphy.Domain.Interfaces.Repositories.Work;

namespace Ralphy.Infrastructure.Data.Repositories.Work
{
    /// <summary>
    /// Labels are workspace-wide, so there is no visibility predicate here — the
    /// absence is deliberate, not an oversight.
    /// </summary>
    public class LabelRepository : ILabelRepository
    {
        private readonly AppDbContext _db;

        public LabelRepository(AppDbContext db) => _db = db;

        public async Task<IReadOnlyList<Label>> GetAllAsync(CancellationToken ct = default)
            => await _db.Labels.OrderBy(l => l.Name).ToListAsync(ct);
    }
}
