using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Domain.Enums.Tournaments;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.Entries;

/// <summary>Corrects a player's details. Allowed at any time.</summary>
public class UpdatePlayer(AppDbContext db)
{
    public async Task<DivisionView> HandleAsync(
        int id, int organizerId, PlayerRequest request, CancellationToken ct)
    {
        var (division, player) = await db.OwnedPlayerAsync(id, organizerId, ct);
        request.ApplyTo(player);
        player.UpdatedAt = DateTime.UtcNow;
        return await db.SaveAsync(division, ct);
    }
}

/// <summary>Adds a member to a team. Allowed after the draw, for late arrivals.</summary>
public class AddTeamMember(AppDbContext db)
{
    public async Task<DivisionView> HandleAsync(
        int entryId, int organizerId, PlayerRequest request, CancellationToken ct)
    {
        var (division, entry) = await db.OwnedEntryAsync(entryId, organizerId, ct);
        if (division.Type != DivisionType.GroupBattle)
            throw new InvalidOperationException("Only teams can get more members.");
        if (entry.Players.Count >= division.TeamMax)
            throw new InvalidOperationException($"A team has at most {division.TeamMax} members.");

        var player = request.ToPlayer(division);
        division.Players.Add(player);
        entry.Players.Add(player);
        return await db.SaveAsync(division, ct);
    }
}

/// <summary>Removes a player without a partner, or a team member who is not in a line-up.</summary>
public class RemovePlayer(AppDbContext db)
{
    public async Task<DivisionView> HandleAsync(int id, int organizerId, CancellationToken ct)
    {
        var (division, player) = await db.OwnedPlayerAsync(id, organizerId, ct);

        if (player.EntryId is { } entryId)
        {
            if (division.Type != DivisionType.GroupBattle)
                throw new InvalidOperationException("Remove the entry this player is in.");
            if (division.Entries.Single(e => e.Id == entryId).Players.Count <= division.TeamMin)
                throw new InvalidOperationException($"A team keeps at least {division.TeamMin} members.");
            if (division.Matches.SelectMany(m => m.Lines).Any(l =>
                new[] { l.HomePlayer1Id, l.HomePlayer2Id, l.AwayPlayer1Id, l.AwayPlayer2Id }.Contains(id)))
                throw new InvalidOperationException("This player is in a line-up. Change the line-up first.");
        }

        division.Players.Remove(player);
        return await db.SaveAsync(division, ct);
    }
}
