using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Api.Entities.Tournaments;
using Ralphy.Api.Entities.Enums.Tournaments;

namespace Ralphy.Api.Features.Tournaments.Draws;

internal static class DrawRules
{
    public static void ConfirmLosingResults(Division division, bool force) =>
        OwnedDivisions.Confirm(division.HasResults(), force,
            "Matches have already been played. This removes all their results.");

    public static void Clear(Division division)
    {
        division.Matches.Clear();
        division.DrawStatus = DrawStatus.None;
        foreach (var entry in division.Entries)
            entry.Lot = null;
    }

    public static void EnsureDrawn(Division division)
    {
        if (division.DrawStatus == DrawStatus.None)
            throw new InvalidOperationException("Make the draw first.");
    }
}
