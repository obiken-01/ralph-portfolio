using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Api.Entities.Tournaments;
using Ralphy.Api.Entities.Enums.Tournaments;
using Ralphy.Api.Data;

namespace Ralphy.Api.Features.Tournaments.Setup;

public class CreateDivision(AppDbContext db)
{
    public async Task<DivisionView> HandleAsync(
        int tournamentId, int organizerId, SaveDivisionRequest request, CancellationToken ct)
    {
        var tournament = await db.OwnedTournamentAsync(tournamentId, organizerId, ct);
        tournament.EnsureNotFinished();
        var division = new Division();
        request.ApplyTo(division);
        tournament.Divisions.Add(division);
        await db.SaveChangesAsync(ct);
        return division.ToView();
    }
}

public class UpdateDivision(AppDbContext db)
{
    public async Task<DivisionView> HandleAsync(
        int id, int organizerId, SaveDivisionRequest request, CancellationToken ct)
    {
        var division = await db.OwnedDivisionAsync(id, organizerId, ct);

        // What the players signed up as decides what they are entered as.
        var hasPending = division.SignUps.Any(s => s.Status == SignUpStatus.Pending);
        if ((division.Players.Count > 0 || hasPending)
            && (division.Type != request.Type
                || (division.Type != DivisionType.Singles
                    && SignUpRules.PairingFor(division.Type, division.Pairing)
                        != SignUpRules.PairingFor(request.Type, request.Pairing))))
            throw new InvalidOperationException(
                "Remove the players and decide the sign-ups first. They were made for the current type and pairing.");

        // The draw was built from these.
        if (division.DrawStatus != DrawStatus.None
            && (division.DrawType != request.DrawType || division.Sport != request.Sport
                || (request.DrawType == DrawType.GroupsThenKnockout
                    && (division.GroupCount != request.GroupCount
                        || division.AdvancePerGroup != request.AdvancePerGroup))))
            throw new InvalidOperationException("Remove the draw first. It was made with these settings.");

        // Line-ups were checked against the battle rules, so those lock with the first one.
        var hasLineups = division.Matches.Any(m => m.Lines.Count > 0);
        if ((division.HasResults() && division.Scoring != request.Scoring)
            || ((division.HasResults() || hasLineups) && BattleRulesChange(division, request)))
            throw new InvalidOperationException("The rules are locked, because matches have already started.");

        if (request.Type == DivisionType.GroupBattle
            && division.Entries.Any(e => e.Players.Count < request.TeamMin || e.Players.Count > request.TeamMax))
            throw new InvalidOperationException("A team already entered does not fit this team size.");

        request.ApplyTo(division);
        return await db.SaveAsync(division, ct);
    }

    private static bool BattleRulesChange(Division division, SaveDivisionRequest request) =>
        division.Type == DivisionType.GroupBattle
        && (division.BattleDoubles != request.BattleDoubles
            || division.BattleSingles != request.BattleSingles
            || division.MaxMatchesPerPlayer != request.MaxMatchesPerPlayer
            || division.AllowRepeatPairs != request.AllowRepeatPairs
            || division.BattleTieBreak != request.BattleTieBreak);
}

public class DeleteDivision(AppDbContext db)
{
    public async Task HandleAsync(int id, int organizerId, bool force, CancellationToken ct)
    {
        var division = await db.OwnedDivisionAsync(id, organizerId, ct);
        await db.EnsureNotFinishedAsync(division, ct);
        OwnedDivisions.Confirm(division.Players.Count + division.SignUps.Count > 0, force,
            "This deletes the division with all its players and sign-ups, its draw and its results.");

        db.TournamentDivisions.Remove(division);
        await db.SaveChangesAsync(ct);
    }
}
