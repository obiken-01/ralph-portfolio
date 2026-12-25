using FluentValidation;
using Ralphy.Api.Features.Tournaments.Rules;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Domain.Entities.Tournaments;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.Results;

public record LineupLine(List<int> HomePlayerIds, List<int> AwayPlayerIds);

/// <summary>
/// Every match of the battle in order: doubles first, then singles, and the deciding
/// match last once the battle needs one.
/// </summary>
public record SaveLineupsRequest(List<LineupLine> Lines, bool Publish);

public class SaveLineupsRequestValidator : AbstractValidator<SaveLineupsRequest>
{
    public SaveLineupsRequestValidator()
    {
        RuleFor(x => x.Lines).NotEmpty().WithMessage("Choose who plays each match.");
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.HomePlayerIds).NotNull();
            line.RuleFor(l => l.AwayPlayerIds).NotNull();
        });
    }
}

public class SaveLineups(AppDbContext db)
{
    public async Task<DivisionView> HandleAsync(
        int matchId, int organizerId, SaveLineupsRequest request, CancellationToken ct)
    {
        var (division, match) = await db.OwnedMatchAsync(matchId, organizerId, ct);
        if (division.Type != Domain.Enums.Tournaments.DivisionType.GroupBattle)
            throw new InvalidOperationException("Only group battles have line-ups.");
        ResultRules.EnsurePlayable(division, match);
        if (match.WinnerSide is not null && match.Lines.Count == 0)
            throw new InvalidOperationException("This battle was a walkover. Clear that result first.");

        var planned = Battles.PlannedLines(division);
        var needsDecider = Battles.Score(division, match).NeedsDecider;
        if (request.Lines.Count != planned && !(needsDecider && request.Lines.Count == planned + 1))
            throw new InvalidOperationException($"This battle has {planned} matches. Choose who plays each one.");

        var teams = new[]
        {
            (Ids: request.Lines.Select(l => l.HomePlayerIds).ToList(),
                Team: division.Entries.Single(e => e.Id == match.HomeEntryId)),
            (Ids: request.Lines.Select(l => l.AwayPlayerIds).ToList(),
                Team: division.Entries.Single(e => e.Id == match.AwayEntryId)),
        };
        foreach (var (ids, team) in teams)
            CheckTeam(division, team, ids, planned);

        for (var i = 0; i < request.Lines.Count; i++)
            Apply(match, i + 1, IsDoubles(division, i, planned), i >= planned, request.Lines[i]);

        match.LineupsPublished |= request.Publish;
        return await db.SaveAsync(division, ct);
    }

    private static bool IsDoubles(Division division, int index, int planned) =>
        index < planned ? index < division.BattleDoubles : division.BattleDoubles > 0;

    private static void CheckTeam(Division division, Entry team, List<List<int>> lines, int planned)
    {
        var names = team.Players.ToDictionary(p => p.Id, p => p.Name);

        for (var i = 0; i < lines.Count; i++)
        {
            var size = IsDoubles(division, i, planned) ? 2 : 1;
            if (lines[i].Count != size || lines[i].Distinct().Count() != size)
                throw new InvalidOperationException(
                    $"{team.TeamName}, match {i + 1}: choose {(size == 2 ? "two different players" : "one player")}.");
            if (lines[i].Any(id => !names.ContainsKey(id)))
                throw new InvalidOperationException($"{team.TeamName}, match {i + 1}: that player is not in the team.");
        }

        // The deciding match is extra, so it does not count towards these limits.
        var regular = lines.Take(planned).ToList();

        var busiest = regular.SelectMany(l => l).GroupBy(id => id).MaxBy(g => g.Count())!;
        if (busiest.Count() > division.MaxMatchesPerPlayer)
            throw new InvalidOperationException(
                $"{names[busiest.Key]} is in {busiest.Count()} matches. The limit is {division.MaxMatchesPerPlayer}.");

        var repeated = regular.Where(l => l.Count == 2)
            .GroupBy(l => (Math.Min(l[0], l[1]), Math.Max(l[0], l[1])))
            .FirstOrDefault(g => g.Count() > 1);
        if (repeated is not null && !division.AllowRepeatPairs)
            throw new InvalidOperationException(
                $"{names[repeated.Key.Item1]} and {names[repeated.Key.Item2]} are paired twice.");
    }

    private static void Apply(Match match, int number, bool doubles, bool decider, LineupLine chosen)
    {
        var line = match.Lines.FirstOrDefault(l => l.Number == number);
        if (line is null)
            match.Lines.Add(line = new BattleLine { Number = number });

        int?[] now = [line.HomePlayer1Id, line.HomePlayer2Id, line.AwayPlayer1Id, line.AwayPlayer2Id];
        int?[] next =
        [
            chosen.HomePlayerIds[0], doubles ? chosen.HomePlayerIds[1] : null,
            chosen.AwayPlayerIds[0], doubles ? chosen.AwayPlayerIds[1] : null,
        ];
        if (line.WinnerSide is not null && !now.SequenceEqual(next))
            throw new InvalidOperationException(
                $"Match {number} already has a result. Clear it before you change its players.");

        if (!now.SequenceEqual(next))
            line.LiveScore = null; // it was about other players

        line.IsDoubles = doubles;
        line.IsDecider = decider;
        (line.HomePlayer1Id, line.HomePlayer2Id, line.AwayPlayer1Id, line.AwayPlayer2Id) =
            (next[0], next[1], next[2], next[3]);
    }
}
