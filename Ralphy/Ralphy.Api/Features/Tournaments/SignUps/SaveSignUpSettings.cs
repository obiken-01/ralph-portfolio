using FluentValidation;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.SignUps;

public record SignUpSettingsRequest(bool IsOpen, DateOnly? ClosesOn, int? Limit);

public class SignUpSettingsRequestValidator : AbstractValidator<SignUpSettingsRequest>
{
    public SignUpSettingsRequestValidator() =>
        RuleFor(x => x.Limit).InclusiveBetween(1, 500).WithMessage("Choose a limit from 1 to 500.");
}

/// <summary>Opens or closes sign-up for one division.</summary>
public class SaveSignUpSettings(AppDbContext db)
{
    public async Task<DivisionView> HandleAsync(
        int divisionId, int organizerId, SignUpSettingsRequest request, CancellationToken ct)
    {
        var division = await db.OwnedDivisionAsync(divisionId, organizerId, ct);
        if (request.IsOpen)
        {
            division.EnsureNoDraw();
            if (request.ClosesOn < SignUpRules.TodayInThePhilippines)
                throw new InvalidOperationException("The closing date is in the past.");
        }

        division.SignUpOpen = request.IsOpen;
        division.SignUpClosesOn = request.ClosesOn;
        division.SignUpLimit = request.Limit;
        return await db.SaveAsync(division, ct);
    }
}
