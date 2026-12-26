using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Api.Entities.Enums.Tournaments;
using Ralphy.Api.Data;

namespace Ralphy.Api.Features.Tournaments.Draws;

/// <summary>Shows the draw on the public page and opens it for results.</summary>
public class PublishDraw(AppDbContext db)
{
    public async Task<DivisionView> HandleAsync(int divisionId, int organizerId, CancellationToken ct)
    {
        var division = await db.OwnedDivisionAsync(divisionId, organizerId, ct);
        DrawRules.EnsureDrawn(division);
        division.DrawStatus = DrawStatus.Published;
        return await db.SaveAsync(division, ct);
    }
}
