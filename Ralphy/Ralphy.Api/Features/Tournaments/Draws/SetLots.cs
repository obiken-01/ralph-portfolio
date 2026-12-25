using FluentValidation;
using Ralphy.Api.Features.Tournaments.Rules;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.Draws;

/// <summary>The level entries, in the order the lots put them.</summary>
public record SetLotsRequest(List<int> EntryIds);

public class SetLotsRequestValidator : AbstractValidator<SetLotsRequest>
{
    public SetLotsRequestValidator() =>
        RuleFor(x => x.EntryIds).NotEmpty().WithMessage("Choose the order.");
}

/// <summary>Records a drawing of lots for entries that every other tiebreak left level.</summary>
public class SetLots(AppDbContext db)
{
    public async Task<DivisionView> HandleAsync(
        int divisionId, int organizerId, SetLotsRequest request, CancellationToken ct)
    {
        var division = await db.OwnedDivisionAsync(divisionId, organizerId, ct);
        var group = Progress.Groups(division)
            .FirstOrDefault(g => g.NeedsLots && g.Rows.Any(r => r.EntryId == request.EntryIds[0]))
            ?? throw new InvalidOperationException("This group does not need a drawing of lots.");

        // Two separate ties in one group are listed together; their relative order
        // is settled by the table, so lots only matter inside each tie.
        var level = group.Rows.Where(r => r.NeedsLot).Select(r => r.EntryId).ToHashSet();
        if (!level.SetEquals(request.EntryIds) || level.Count != request.EntryIds.Count)
            throw new InvalidOperationException("Put every level entry in order, once each.");

        for (var i = 0; i < request.EntryIds.Count; i++)
            division.Entries.Single(e => e.Id == request.EntryIds[i]).Lot = i + 1;

        Progress.Refresh(division);
        return await db.SaveAsync(division, ct);
    }
}
