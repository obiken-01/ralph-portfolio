using Ralphy.Api.Features.Tournaments.Rules;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.Draws;

public record SwapPlacesRequest(int Entry1Id, int Entry2Id);

/// <summary>Lets two entries change places in the draw. Only before anything is played.</summary>
public class SwapPlaces(AppDbContext db)
{
    public async Task<DivisionView> HandleAsync(
        int divisionId, int organizerId, SwapPlacesRequest request, CancellationToken ct)
    {
        var division = await db.OwnedDivisionAsync(divisionId, organizerId, ct);
        DrawRules.EnsureDrawn(division);

        if (division.HasResults())
            throw new InvalidOperationException("The draw is locked, because matches have already been played.");
        if (request.Entry1Id == request.Entry2Id
            || !division.Entries.Any(e => e.Id == request.Entry1Id)
            || !division.Entries.Any(e => e.Id == request.Entry2Id))
            throw new InvalidOperationException("Choose two different entries of this division.");

        int? Swapped(int? id) => id == request.Entry1Id ? request.Entry2Id
            : id == request.Entry2Id ? request.Entry1Id : id;

        foreach (var match in division.Matches)
        {
            var (home, away) = (Swapped(match.HomeEntryId), Swapped(match.AwayEntryId));
            if (home == match.HomeEntryId && away == match.AwayEntryId)
                continue;

            Progress.Clear(match); // a line-up belongs to the team that left
            (match.HomeEntryId, match.AwayEntryId) = (home, away);
        }

        Progress.Refresh(division);
        return await db.SaveAsync(division, ct);
    }
}
