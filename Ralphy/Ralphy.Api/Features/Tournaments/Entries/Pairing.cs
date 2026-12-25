using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Domain.Entities.Tournaments;
using Ralphy.Domain.Enums.Tournaments;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.Entries;

public record TwoPlayersRequest(int Player1Id, int Player2Id);

/// <summary>Draws every pair at random, replacing the pairs that are there.</summary>
public class DrawPairs(AppDbContext db)
{
    public async Task<DivisionView> HandleAsync(int divisionId, int organizerId, CancellationToken ct)
    {
        var division = await db.OwnedDivisionAsync(divisionId, organizerId, ct);
        Pairs.EnsurePairedHere(division);

        if (division.Players.Count < 2)
            throw new InvalidOperationException("Add the players first.");
        if (division.Players.Count % 2 == 1)
            throw new InvalidOperationException(
                $"There are {division.Players.Count} players, so one would have no partner. Add or remove one.");

        var players = division.Players.OrderBy(p => p.Id).ToArray();
        Random.Shared.Shuffle(players);

        division.Entries.Clear();
        for (var i = 0; i < players.Length; i += 2)
            Pairs.Join(division, players[i], players[i + 1]);

        return await db.SaveAsync(division, ct);
    }
}

/// <summary>Puts two waiting players together.</summary>
public class MakePair(AppDbContext db)
{
    public async Task<DivisionView> HandleAsync(
        int divisionId, int organizerId, TwoPlayersRequest request, CancellationToken ct)
    {
        var division = await db.OwnedDivisionAsync(divisionId, organizerId, ct);
        Pairs.EnsurePairedHere(division);
        var (one, two) = Pairs.Find(division, request);

        if (one.EntryId is not null || two.EntryId is not null)
            throw new InvalidOperationException("One of them already has a partner.");

        Pairs.Join(division, one, two);
        return await db.SaveAsync(division, ct);
    }
}

/// <summary>Lets two players change places between their pairs.</summary>
public class SwapPartners(AppDbContext db)
{
    public async Task<DivisionView> HandleAsync(
        int divisionId, int organizerId, TwoPlayersRequest request, CancellationToken ct)
    {
        var division = await db.OwnedDivisionAsync(divisionId, organizerId, ct);
        Pairs.EnsurePairedHere(division);
        var (one, two) = Pairs.Find(division, request);

        if (one.EntryId == two.EntryId)
            throw new InvalidOperationException("Choose players from two different pairs.");

        // One of them may be waiting without a partner; then the other one waits instead.
        (one.Entry, two.Entry) = (two.Entry, one.Entry);
        return await db.SaveAsync(division, ct);
    }
}

internal static class Pairs
{
    public static void EnsurePairedHere(Division division)
    {
        if (division.Type != DivisionType.Doubles || division.Pairing == PairingMode.OwnPartner)
            throw new InvalidOperationException("Players bring their own partner in this division.");
        division.EnsureNoDraw();
    }

    public static (Player, Player) Find(Division division, TwoPlayersRequest request)
    {
        if (request.Player1Id == request.Player2Id)
            throw new InvalidOperationException("Choose two different players.");

        Player Get(int id) => division.Players.FirstOrDefault(p => p.Id == id)
            ?? throw new KeyNotFoundException("Player not found");
        return (Get(request.Player1Id), Get(request.Player2Id));
    }

    public static void Join(Division division, Player one, Player two)
    {
        var entry = new Entry();
        division.Entries.Add(entry);
        one.Entry = entry;
        two.Entry = entry;
    }
}
