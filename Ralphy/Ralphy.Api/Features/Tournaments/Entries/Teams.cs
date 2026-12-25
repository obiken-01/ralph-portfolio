using FluentValidation;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Domain.Entities.Tournaments;
using Ralphy.Domain.Enums.Tournaments;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.Entries;

public record FormTeamRequest(string TeamName, List<int> PlayerIds);

public class FormTeamRequestValidator : AbstractValidator<FormTeamRequest>
{
    public FormTeamRequestValidator()
    {
        RuleFor(x => x.TeamName).NotEmpty().WithMessage("Give the team a name.").MaximumLength(80);
        RuleFor(x => x.PlayerIds).NotEmpty().WithMessage("Choose the members.");
    }
}

/// <summary>Makes a team from players who entered alone.</summary>
public class FormTeam(AppDbContext db)
{
    public async Task<DivisionView> HandleAsync(
        int divisionId, int organizerId, FormTeamRequest request, CancellationToken ct)
    {
        var division = await db.OwnedDivisionAsync(divisionId, organizerId, ct);
        division.EnsureNoDraw();
        if (division.Type != DivisionType.GroupBattle)
            throw new InvalidOperationException("Only group battles have teams.");
        Teams.EnsureNameIsFree(division, request.TeamName);

        var members = request.PlayerIds.Distinct().Select(id => Teams.Waiting(division, id)).ToList();
        if (members.Count < division.TeamMin || members.Count > division.TeamMax)
            throw new InvalidOperationException(
                $"You chose {members.Count}. A team has {division.TeamMin} to {division.TeamMax} members.");

        var team = new Entry { TeamName = request.TeamName.Trim() };
        division.Entries.Add(team);
        members.ForEach(p => p.Entry = team);
        return await db.SaveAsync(division, ct);
    }
}

/// <summary>Puts a player who entered alone into a team that is already there.</summary>
public class JoinTeam(AppDbContext db)
{
    public async Task<DivisionView> HandleAsync(
        int entryId, int playerId, int organizerId, CancellationToken ct)
    {
        var (division, team) = await db.OwnedEntryAsync(entryId, organizerId, ct);
        if (division.Type != DivisionType.GroupBattle)
            throw new InvalidOperationException("Only teams can get more members.");
        if (team.Players.Count >= division.TeamMax)
            throw new InvalidOperationException($"A team has at most {division.TeamMax} members.");

        Teams.Waiting(division, playerId).Entry = team;
        return await db.SaveAsync(division, ct);
    }
}

internal static class Teams
{
    public static void EnsureNameIsFree(Division division, string name, int? except = null)
    {
        if (division.Entries.Any(e => e.Id != except
            && string.Equals(e.TeamName, name.Trim(), StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"There is already a team called {name.Trim()}.");
    }

    public static Player Waiting(Division division, int playerId)
    {
        var player = division.Players.FirstOrDefault(p => p.Id == playerId)
            ?? throw new KeyNotFoundException("Player not found");
        return player.EntryId is null
            ? player
            : throw new InvalidOperationException($"{player.Name} is already in a team.");
    }
}
