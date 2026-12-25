using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.Draws;

/// <summary>Goes back to the entries, so players can be added or removed.</summary>
public class RemoveDraw(AppDbContext db)
{
    public async Task<DivisionView> HandleAsync(
        int divisionId, int organizerId, bool force, CancellationToken ct)
    {
        var division = await db.OwnedDivisionAsync(divisionId, organizerId, ct);
        DrawRules.EnsureDrawn(division);
        DrawRules.ConfirmLosingResults(division, force);
        DrawRules.Clear(division);
        return await db.SaveAsync(division, ct);
    }
}
