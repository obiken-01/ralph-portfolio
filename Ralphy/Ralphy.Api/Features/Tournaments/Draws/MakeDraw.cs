using Ralphy.Api.Features.Tournaments.Rules;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Domain.Enums.Tournaments;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.Draws;

/// <summary>Makes the draw, or a new one in its place. It stays a draft until published.</summary>
public class MakeDraw(AppDbContext db)
{
    public async Task<DivisionView> HandleAsync(
        int divisionId, int organizerId, bool force, CancellationToken ct)
    {
        var division = await db.OwnedDivisionAsync(divisionId, organizerId, ct);
        DrawRules.ConfirmLosingResults(division, force);

        if (division.Players.Any(p => p.EntryId is null))
            throw new InvalidOperationException(division.Type == DivisionType.GroupBattle
                ? "Some players have no team yet. Put them in a team or remove them."
                : "Some players have no partner yet. Make the pairs first.");

        // Made first: if the entries do not fit, the old draw stays.
        var matches = DrawMaker.Make(division, Random.Shared);

        DrawRules.Clear(division);
        matches.ForEach(division.Matches.Add);
        division.DrawStatus = DrawStatus.Draft;
        Progress.Refresh(division);
        return await db.SaveAsync(division, ct);
    }
}
