using Microsoft.EntityFrameworkCore;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Labels;

public class ListLabels(AppDbContext db)
{
    public Task<List<LabelView>> HandleAsync(CancellationToken ct) =>
        db.Labels
            .OrderBy(l => l.Name)
            .Select(l => new LabelView { Id = l.Id, Name = l.Name, ColorHex = l.ColorHex })
            .ToListAsync(ct);
}
