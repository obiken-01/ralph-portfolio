using Ralphy.Api.Entities.Work;
using Ralphy.Api.Data;

namespace Ralphy.Api.Features.Work.Labels;

public class CreateLabel(AppDbContext db)
{
    public async Task<LabelView> HandleAsync(SaveLabelRequest request, CancellationToken ct)
    {
        var name = request.StoredName;
        await db.Labels.EnsureNameIsFreeAsync(name, exceptId: null, ct);

        var label = new Label { Name = name, ColorHex = request.ColorHex };
        db.Labels.Add(label);
        await db.SaveChangesAsync(ct);

        return label.ToView();
    }
}
