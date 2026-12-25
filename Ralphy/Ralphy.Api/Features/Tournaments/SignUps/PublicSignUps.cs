using Microsoft.EntityFrameworkCore;
using Ralphy.Api.Features.Tournaments.Logos;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Domain.Enums.Tournaments;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.SignUps;

/// <summary>A division on the form. Waiting counts the sign-ups that are not decided yet.</summary>
public record SignUpDivision(
    int Id, string Name, Sport Sport, DivisionType Type, PairingMode Pairing, SignUpKind Kind,
    bool IsOpen, DateOnly? ClosesOn, int? Limit, int Taken, int Waiting, int TeamMin, int TeamMax, bool HidePlaces);

public record SignUpPage(
    string Name, string Slug, DateOnly StartDate, DateOnly EndDate, string Venue, string? Logo,
    List<SignUpDivision> Divisions);

/// <summary>What the form needs. Divisions that never opened for sign-up are left out.</summary>
public class GetSignUpPage(AppDbContext db)
{
    public async Task<SignUpPage> HandleAsync(string slug, CancellationToken ct)
    {
        var tournament = await db.Tournaments.AsNoTracking().Include(t => t.Logos)
            .FirstOrDefaultAsync(t => t.Slug == slug, ct)
            ?? throw new KeyNotFoundException("Tournament not found");

        var divisions = await db.TournamentDivisions.AsNoTracking()
            .Where(d => d.TournamentId == tournament.Id && d.SignUpOpen)
            .Include(d => d.Players).Include(d => d.Entries).Include(d => d.SignUps).AsSplitQuery()
            .OrderBy(d => d.Id).ToListAsync(ct);

        return new(tournament.Name, tournament.Slug, tournament.StartDate, tournament.EndDate, tournament.Venue,
            tournament.OwnLogo(),
            divisions.Select(d => new SignUpDivision(
                d.Id, d.Name, d.Sport, d.Type, d.Pairing, SignUpRules.Kind(d), SignUpRules.IsOpen(d),
                d.SignUpClosesOn, d.SignUpLimit, SignUpRules.Taken(d),
                d.SignUps.Count(s => s.Status == SignUpStatus.Pending),
                d.TeamMin, d.TeamMax, d.HidePlaces)).ToList());
    }
}

public record SignUpStatusView(
    string TournamentName, string Slug, DateOnly StartDate, DateOnly EndDate, string Venue, string? Logo, string DivisionName,
    SignUpState State, int? WaitlistPlace, string? TeamName, List<string> Names);

/// <summary>The private page behind a sign-up's own link.</summary>
public class GetSignUpStatus(AppDbContext db)
{
    public async Task<SignUpStatusView> HandleAsync(string code, CancellationToken ct)
    {
        var division = await db.TournamentDivisions.AsNoTrackingWithIdentityResolution()
            .Include(d => d.Tournament).ThenInclude(t => t.Logos).Include(d => d.Players).Include(d => d.Entries).Include(d => d.SignUps)
            .AsSplitQuery()
            .FirstOrDefaultAsync(d => d.SignUps.Any(s => s.Code == code), ct)
            ?? throw new KeyNotFoundException("Sign-up not found");

        var signUp = division.SignUps.Single(s => s.Code == code);
        var (state, place) = SignUpRules.State(division, signUp);
        var t = division.Tournament;
        return new(t.Name, t.Slug, t.StartDate, t.EndDate, t.Venue, t.OwnLogo(), division.Name,
            state, place, signUp.TeamName, signUp.People().Select(p => p.Name).ToList());
    }
}
