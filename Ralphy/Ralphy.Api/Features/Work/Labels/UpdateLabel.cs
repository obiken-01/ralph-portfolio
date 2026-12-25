using Microsoft.EntityFrameworkCore;
using Ralphy.Application.DTOs.Work.Labels;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Labels;

public class UpdateLabel(AppDbContext db)
{
    public async Task<LabelDto> HandleAsync(int id, SaveLabelRequest request, CancellationToken ct)
    {
        var label = await db.Labels.FirstOrDefaultAsync(l => l.Id == id, ct)
            ?? throw new KeyNotFoundException("Label not found");

        var name = request.StoredName;
        await db.Labels.EnsureNameIsFreeAsync(name, exceptId: id, ct);

        label.Name = name;
        label.ColorHex = request.ColorHex;
        label.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        return label.ToDto();
    }
}
