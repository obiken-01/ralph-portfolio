using Microsoft.EntityFrameworkCore;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Api.Entities.Tournaments;
using Ralphy.Api.Data;
using System.Security.Cryptography;

namespace Ralphy.Api.Features.Tournaments.Scoring;

public record ScorerLink(string Code);

/// <summary>
/// The link a scorer opens. Asking again gives the same one, so a second phone goes on
/// where the first stopped.
/// </summary>
public class GetScorerLink(AppDbContext db)
{
    public async Task<ScorerLink> HandleAsync(int matchId, int line, int organizerId, CancellationToken ct)
    {
        var (division, _) = await db.OwnedMatchAsync(matchId, organizerId, ct);
        var about = ScoresheetMatch.Of(division, matchId, line);
        var number = about.Line?.Number ?? 0;

        var sheet = await db.TournamentScoresheets
            .FirstOrDefaultAsync(s => s.MatchId == matchId && s.LineNumber == number, ct);
        if (sheet is null)
        {
            await db.EnsureNotFinishedAsync(division, ct);
            sheet = new Scoresheet
            {
                MatchId = matchId, LineNumber = number, Players = about.PlayersKey,
                Code = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16)),
            };
            db.TournamentScoresheets.Add(sheet);
            await db.SaveChangesAsync(ct);
        }
        return new(sheet.Code);
    }
}

/// <summary>Makes the link stop working and throws the rallies away. A result stays.</summary>
public class RemoveScorerLink(AppDbContext db)
{
    public async Task<DivisionView> HandleAsync(int matchId, int line, int organizerId, CancellationToken ct)
    {
        var (division, match) = await db.OwnedMatchAsync(matchId, organizerId, ct);
        await db.EnsureNotFinishedAsync(division, ct); // before the rallies are gone
        await db.TournamentScoresheets.Where(s => s.MatchId == matchId && s.LineNumber == line)
            .ExecuteDeleteAsync(ct);

        match.LiveScore = line == 0 ? null : match.LiveScore;
        foreach (var one in match.Lines.Where(l => l.Number == line))
            one.LiveScore = null;
        return await db.SaveAsync(division, ct);
    }
}
