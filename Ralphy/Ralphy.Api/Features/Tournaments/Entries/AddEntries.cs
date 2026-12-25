using FluentValidation;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Domain.Entities.Tournaments;
using Ralphy.Domain.Enums.Tournaments;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.Entries;

/// <summary>One player, a pair, or a team with its name.</summary>
public record NewEntry(string? TeamName, List<PlayerRequest> Players);

public record AddEntriesRequest(List<NewEntry> Entries);

public class AddEntriesRequestValidator : AbstractValidator<AddEntriesRequest>
{
    public AddEntriesRequestValidator()
    {
        RuleFor(x => x.Entries).NotEmpty().WithMessage("Add at least one player.")
            .Must(e => e is null || e.Count <= 200).WithMessage("Add at most 200 at a time.");
        RuleForEach(x => x.Entries).ChildRules(entry =>
        {
            entry.RuleFor(e => e.TeamName).MaximumLength(80);
            entry.RuleFor(e => e.Players).NotEmpty().WithMessage("Add the players.");
            entry.RuleForEach(e => e.Players).SetValidator(new PlayerRequestValidator());
        });
    }
}

/// <summary>
/// Adds one or many at once. Where the site or the organizer makes the pairs or teams, a
/// single player is added alone and waits.
/// </summary>
public class AddEntries(AppDbContext db)
{
    public async Task<DivisionView> HandleAsync(
        int divisionId, int organizerId, AddEntriesRequest request, CancellationToken ct)
    {
        var division = await db.OwnedDivisionAsync(divisionId, organizerId, ct);
        division.EnsureNoDraw();

        foreach (var entry in request.Entries)
        {
            AddTo(division, entry);
        }

        return await db.SaveAsync(division, ct);
    }

    /// <summary>Checks one entry and puts it in the division. Also used to approve a sign-up.</summary>
    internal static List<Player> AddTo(Division division, NewEntry entry)
    {
        Check(division, entry);
        var players = entry.Players.Select(p => p.ToPlayer(division)).ToList();
        players.ForEach(division.Players.Add);

        var waits = players.Count == 1
            && (division.Type == DivisionType.Doubles || EntersWithoutTeam(division, entry));
        if (!waits)
            division.Entries.Add(new Entry
            {
                TeamName = division.Type == DivisionType.GroupBattle ? entry.TeamName!.Trim() : null,
                Players = players,
            });

        return players;
    }

    private static bool EntersWithoutTeam(Division division, NewEntry entry) =>
        division.Type == DivisionType.GroupBattle && division.Pairing != PairingMode.OwnPartner
        && entry.Players.Count == 1 && string.IsNullOrWhiteSpace(entry.TeamName);

    internal static void Check(Division division, NewEntry entry)
    {
        var count = entry.Players.Count;
        switch (division.Type)
        {
            case DivisionType.Singles when count != 1:
                throw new InvalidOperationException("A singles entry has one player.");

            case DivisionType.Doubles when division.Pairing == PairingMode.OwnPartner && count != 2:
                throw new InvalidOperationException("Enter both players of the pair.");

            case DivisionType.Doubles when division.Pairing != PairingMode.OwnPartner && count != 1:
                throw new InvalidOperationException("Players enter this division one by one. Pairs are made later.");

            case DivisionType.GroupBattle when !EntersWithoutTeam(division, entry):
                if (string.IsNullOrWhiteSpace(entry.TeamName))
                    throw new InvalidOperationException("Give the team a name.");
                if (count < division.TeamMin || count > division.TeamMax)
                    throw new InvalidOperationException(
                        $"{entry.TeamName.Trim()} has {count} members. A team has {division.TeamMin} to {division.TeamMax}.");
                Teams.EnsureNameIsFree(division, entry.TeamName);
                break;
        }
    }
}
