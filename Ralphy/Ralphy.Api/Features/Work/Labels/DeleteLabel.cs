using Microsoft.EntityFrameworkCore;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Labels;

public class DeleteLabel(AppDbContext db)
{
    public async Task HandleAsync(int id, CancellationToken ct)
    {
        var label = await db.Labels.FirstOrDefaultAsync(l => l.Id == id, ct)
            ?? throw new KeyNotFoundException("Label not found");

        // The WorkItemLabels join rows cascade: a label going away unlabels
        // the tasks that carried it, it does not delete them.
        db.Labels.Remove(label);
        await db.SaveChangesAsync(ct);
    }
}
