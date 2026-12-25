using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Domain.Enums.Tournaments;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.Entries;

/// <summary>
/// Removes an entry with its players. A pair made by the site or the organizer is
/// only split: its players stay and wait for a new partner.
/// </summary>
public class RemoveEntry(AppDbContext db)
{
    public async Task<DivisionView> HandleAsync(int id, int organizerId, CancellationToken ct)
    {
        var (division, entry) = await db.OwnedEntryAsync(id, organizerId, ct);
        division.EnsureNoDraw();

        var split = division.Type == DivisionType.Doubles && division.Pairing != PairingMode.OwnPartner;
        foreach (var player in entry.Players.ToList())
        {
            if (split)
                player.Entry = null;
            else
                division.Players.Remove(player);
        }
        division.Entries.Remove(entry);

        return await db.SaveAsync(division, ct);
    }
}
