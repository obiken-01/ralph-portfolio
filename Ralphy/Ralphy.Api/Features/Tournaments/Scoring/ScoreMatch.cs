using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Ralphy.Api.Features.Tournaments.Results;
using Ralphy.Api.Features.Tournaments.Rules;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Api.Entities.Tournaments;
using Ralphy.Api.Entities.Enums.Tournaments;
using Ralphy.Api.Common;
using Ralphy.Api.Data;
using System.Text.Json;

namespace Ralphy.Api.Features.Tournaments.Scoring;

public record ScorerPlayer(int Id, string Name);

public record ScorerSide(string Name, List<ScorerPlayer> Players);

public record ScorerResult(Side Winner, MatchOutcome Outcome, List<GameScore> Scores);

/// <summary>
/// Everything a scorer's phone needs. The log is null until the match starts. Locked while
/// the tournament is finished: the phone then stops sending.
/// </summary>
public record ScoresheetView(
    string TournamentName, string Slug, string DivisionName, string Place, ScoringView Scoring,
    ScorerSide Home, ScorerSide Away, int Version, JsonElement? Log, ScorerResult? Result, bool IsLocked);

public class GetScoresheet(AppDbContext db)
{
    public async Task<ScoresheetView> HandleAsync(string code, CancellationToken ct)
    {
        var (sheet, about) = await db.ScoresheetAsync(code, ct);
        return View(sheet, about);
    }

    internal static ScoresheetView View(Scoresheet sheet, ScoresheetMatch about)
    {
        var (division, match, line) = about;

        ScorerSide Side(int? entryId, List<Player> players) => new(
            Names.Of(division.Entries.Single(e => e.Id == entryId), division.Type),
            players.Select(p => new ScorerPlayer(p.Id, p.Name)).ToList());

        return new(division.Tournament.Name, division.Tournament.Slug, division.Name,
            DivisionViews.PlaceOf(match, division) + (line is null ? "" : $", match {line.Number}"),
            ScoringRules.Get(division.Scoring).ToView(),
            Side(match.HomeEntryId, about.Home), Side(match.AwayEntryId, about.Away),
            sheet.Version,
            sheet.Log is null || sheet.Players != about.PlayersKey
                ? null : JsonSerializer.Deserialize<JsonElement>(sheet.Log),
            about.Winner is { } winner
                ? new(winner, about.Outcome, ScoringRules.Parse(about.Scores)) : null,
            division.Tournament.FinishedAt is not null);
    }
}

/// <summary>Version is the one the phone last got. Points are tennis only, such as "30-15".</summary>
public record SaveScoresheetRequest(int Version, JsonElement Log, List<GameScore> Scores, string? Points);

public class SaveScoresheetRequestValidator : AbstractValidator<SaveScoresheetRequest>
{
    public SaveScoresheetRequestValidator()
    {
        RuleFor(x => x.Log).Must(log => log.ValueKind == JsonValueKind.Object)
            .WithMessage("The rallies are missing.");
        RuleFor(x => x.Scores).NotNull().Must(s => s is null || s.Count <= 7)
            .WithMessage("That is too many games.");
        RuleForEach(x => x.Scores).Must(g => g.Home is >= 0 and <= 199 && g.Away is >= 0 and <= 199)
            .WithMessage("That score is not possible.");
        RuleFor(x => x.Points).Matches("^[0-9A]{1,3}-[0-9A]{1,3}$").When(x => x.Points is not null);
    }
}

public record ScoresheetSaved(int Version);

/// <summary>
/// Saves the rallies after a tap. A phone that is behind gets a 409. It then loads the
/// sheet again and goes on from there.
/// </summary>
public class SaveScoresheet(AppDbContext db)
{
    // A long tennis match is about 300 points, far below this.
    private const int MostText = 100_000;

    public async Task<ScoresheetSaved> HandleAsync(string code, SaveScoresheetRequest request, CancellationToken ct)
    {
        var (sheet, about) = await db.ScoresheetAsync(code, ct);
        if (about.Winner is not null)
            throw new InvalidOperationException("This match already has a result. Only the organizer can change it.");

        about.Division.Tournament.EnsureNotFinished();

        var log = request.Log.GetRawText();
        if (log.Length > MostText)
            throw new InvalidOperationException("This match has too many rallies to save.");

        // One statement, so of two phones saving at once only one gets through.
        var saved = await db.TournamentScoresheets
            .Where(s => s.Id == sheet.Id && s.Version == request.Version)
            .ExecuteUpdateAsync(set => set
                .SetProperty(s => s.Log, log)
                .SetProperty(s => s.Players, about.PlayersKey)
                .SetProperty(s => s.Version, s => s.Version + 1)
                .SetProperty(s => s.UpdatedAt, DateTime.UtcNow), ct);
        if (saved == 0)
            throw new ConflictException("Someone else kept the score on another phone.");

        // Past the division on purpose: a rally must not get in the way of the organizer.
        var live = ScoringRules.Format(request.Scores) + (request.Points is null ? "" : $"|{request.Points}");
        if (about.Line is { } line)
            await db.Set<BattleLine>().Where(l => l.Id == line.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(l => l.LiveScore, live), ct);
        else
            await db.TournamentMatches.Where(m => m.Id == about.Match.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(m => m.LiveScore, live), ct);

        return new(request.Version + 1);
    }
}

/// <summary>Enters the result from the scorer's phone, by the same rules as the organizer.</summary>
public class FinishMatch(AppDbContext db)
{
    private const int Tries = 4;

    public async Task<ScoresheetView> HandleAsync(string code, ResultRequest request, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            var (sheet, about) = await db.ScoresheetAsync(code, ct);
            var (division, match, line) = about;

            if (about.Winner is { } winner)
            {
                // Sent twice because the first answer got lost on the way.
                var (same, scores) = request.Check(ScoringRules.Get(division.Scoring));
                if (winner == same && about.Scores == scores)
                    return GetScoresheet.View(sheet, about);
                throw new InvalidOperationException("This match already has a result. Only the organizer can change it.");
            }

            if (line is null)
                SaveResult.Apply(division, match, request, force: false);
            else
                SaveLineResult.Apply(division, match, line.Number, request, force: false);

            try
            {
                await db.SaveAsync(division, ct);
                return GetScoresheet.View(sheet, about);
            }
            catch (DbUpdateConcurrencyException) when (attempt < Tries)
            {
                // Another court finished at the same moment. Their result is in now.
                db.ChangeTracker.Clear();
            }
        }
    }
}
