using FluentValidation;

namespace Ralphy.Api.Features.Tournaments.Setup;

public record SaveTournamentRequest(string Name, DateOnly StartDate, DateOnly EndDate, string Venue);

public class SaveTournamentRequestValidator : AbstractValidator<SaveTournamentRequest>
{
    public SaveTournamentRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Give the tournament a name.").MaximumLength(120);
        RuleFor(x => x.Venue).NotEmpty().WithMessage("Enter the venue.").MaximumLength(200);
        RuleFor(x => x.StartDate).NotEmpty().WithMessage("Choose the date.");
        RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate)
            .WithMessage("The last day can't be before the first.");
    }
}
