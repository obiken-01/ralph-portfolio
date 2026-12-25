using FluentValidation;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Domain.Enums.Tournaments;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.Entries;

public record UpdateEntryRequest(string? TeamName, int? Seed);

public class UpdateEntryRequestValidator : AbstractValidator<UpdateEntryRequest>
{
    public UpdateEntryRequestValidator()
    {
        RuleFor(x => x.TeamName).MaximumLength(80);
        RuleFor(x => x.Seed).InclusiveBetween(1, 128);
    }
}

public class UpdateEntry(AppDbContext db)
{
    public async Task<DivisionView> HandleAsync(
        int id, int organizerId, UpdateEntryRequest request, CancellationToken ct)
    {
        var (division, entry) = await db.OwnedEntryAsync(id, organizerId, ct);

        if (entry.Seed != request.Seed)
        {
            division.EnsureNoDraw();
            if (request.Seed is not null && division.Entries.Any(e => e.Id != id && e.Seed == request.Seed))
                throw new InvalidOperationException($"Seed {request.Seed} is already taken.");
            entry.Seed = request.Seed;
        }

        if (division.Type == DivisionType.GroupBattle)
        {
            var name = request.TeamName?.Trim();
            if (string.IsNullOrEmpty(name))
                throw new InvalidOperationException("Give the team a name.");
            if (division.Entries.Any(e => e.Id != id
                && string.Equals(e.TeamName, name, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException($"There is already a team called {name}.");
            entry.TeamName = name;
        }

        return await db.SaveAsync(division, ct);
    }
}
