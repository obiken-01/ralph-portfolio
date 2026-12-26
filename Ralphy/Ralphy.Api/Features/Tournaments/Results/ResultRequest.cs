using FluentValidation;
using Ralphy.Api.Features.Tournaments.Rules;
using Ralphy.Api.Entities.Enums.Tournaments;

namespace Ralphy.Api.Features.Tournaments.Results;

/// <summary>
/// Played: the scores decide the winner. Walkover and Retired: the winner is
/// given, and a retirement keeps the score reached.
/// </summary>
public record ResultRequest(MatchOutcome Outcome, List<GameScore>? Scores, Side? Winner)
{
    internal (Side Winner, string Scores) Check(ScoringRule rule)
    {
        var games = Scores ?? [];
        switch (Outcome)
        {
            case MatchOutcome.Played:
                return (ScoringRules.Winner(rule, games), ScoringRules.Format(games));

            case MatchOutcome.Retired:
                ScoringRules.CheckRetired(rule, games);
                return (Winner!.Value, ScoringRules.Format(games));

            default:
                return (Winner!.Value, string.Empty);
        }
    }
}

public class ResultRequestValidator : AbstractValidator<ResultRequest>
{
    public ResultRequestValidator()
    {
        RuleFor(x => x.Outcome).IsInEnum();
        RuleFor(x => x.Winner).NotNull().When(x => x.Outcome != MatchOutcome.Played)
            .WithMessage("Choose who won.");
        RuleFor(x => x.Winner).IsInEnum();
    }
}
