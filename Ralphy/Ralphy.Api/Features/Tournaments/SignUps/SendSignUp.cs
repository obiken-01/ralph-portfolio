using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Ralphy.Api.Features.Tournaments.Entries;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Domain.Entities.Tournaments;
using Ralphy.Domain.Enums.Tournaments;
using Ralphy.Infrastructure.Data;
using System.Security.Cryptography;

namespace Ralphy.Api.Features.Tournaments.SignUps;

public record SendSignUpRequest(string? TeamName, List<PlayerRequest> Players);

/// <summary>The code opens the private status link, and is shown only here.</summary>
public record SignUpSent(string Code);

public class SendSignUpRequestValidator : AbstractValidator<SendSignUpRequest>
{
    public SendSignUpRequestValidator()
    {
        RuleFor(x => x.TeamName).MaximumLength(80);
        RuleFor(x => x.Players).NotEmpty().WithMessage("Enter your details.");
        RuleForEach(x => x.Players).SetValidator(new PlayerRequestValidator());
    }
}

/// <summary>
/// Takes the public form. It does not touch the division, so any number of people can
/// sign up at the same moment, also while the organizer is working in it.
/// </summary>
public class SendSignUp(AppDbContext db)
{
    // Far above any real queue: it only keeps a flood of fake forms from filling the database.
    private const int MostPending = 300;

    public async Task<SignUpSent> HandleAsync(
        string slug, int divisionId, SendSignUpRequest request, CancellationToken ct)
    {
        var division = await db.TournamentDivisions.AsNoTracking()
            .Include(d => d.Players).Include(d => d.Entries).Include(d => d.SignUps).AsSplitQuery()
            .FirstOrDefaultAsync(d => d.Id == divisionId && d.Tournament.Slug == slug, ct)
            ?? throw new KeyNotFoundException("Division not found");

        if (!SignUpRules.IsOpen(division))
            throw new InvalidOperationException("Sign-up for this division is closed.");

        var pending = division.SignUps.Where(s => s.Status == SignUpStatus.Pending).ToList();
        if (pending.Count >= MostPending)
            throw new InvalidOperationException("Too many sign-ups are waiting. Ask the organizer.");

        var kind = SignUpRules.Kind(division);
        AddEntries.Check(division, new(request.TeamName, request.Players));
        if (kind != SignUpKind.Team && !string.IsNullOrWhiteSpace(request.TeamName))
            throw new InvalidOperationException("Players sign up for this division without a team.");
        if (kind == SignUpKind.Team && pending.Any(s => string.Equals(
            s.TeamName, request.TeamName!.Trim(), StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"There is already a team called {request.TeamName!.Trim()}.");

        EnsureEveryoneIsNew(division, pending, request.Players);

        var signUp = new SignUp
        {
            DivisionId = division.Id,
            Code = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16)),
            TeamName = kind == SignUpKind.Team ? request.TeamName!.Trim() : null,
        };
        signUp.SetPeople(request.Players);
        db.TournamentSignUps.Add(signUp);
        await db.SaveChangesAsync(ct);
        return new(signUp.Code);
    }

    private static void EnsureEveryoneIsNew(
        Division division, List<SignUp> pending, List<PlayerRequest> people)
    {
        var known = division.Players.Select(p => p.Name)
            .Concat(pending.SelectMany(s => s.People()).Select(p => p.Name))
            .Select(SignUpPeople.Key).ToHashSet();

        // Adding as we go also catches the same person twice on one form.
        foreach (var person in people)
            if (!known.Add(SignUpPeople.Key(person.Name)))
                throw new InvalidOperationException(
                    $"{person.Name.Trim()} is already signed up for this division. "
                    + "If this is someone else with the same name, add a middle name or initial.");
    }
}
