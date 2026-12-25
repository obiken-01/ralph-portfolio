using Microsoft.EntityFrameworkCore;
using Ralphy.Application.DTOs.Work.Labels;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Labels;

public class ListLabels(AppDbContext db)
{
    public Task<List<LabelDto>> HandleAsync(CancellationToken ct) =>
        db.Labels
            .OrderBy(l => l.Name)
            .Select(l => new LabelDto { Id = l.Id, Name = l.Name, ColorHex = l.ColorHex })
            .ToListAsync(ct);
}
