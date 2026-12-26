using FluentValidation;
using Ralphy.Api.Features.Tournaments.Rules;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Api.Entities.Tournaments;
using Ralphy.Api.Entities.Enums.Tournaments;

namespace Ralphy.Api.Features.Tournaments.Setup;

/// <summary>
/// The body of both create and update. Settings that do not apply to the chosen
/// type or draw may be left out and keep their defaults.
/// </summary>
public class SaveDivisionRequest
{
    public string Name { get; set; } = string.Empty;
    public Sport Sport { get; set; }
    public DivisionType Type { get; set; } = DivisionType.Doubles;
    public DrawType DrawType { get; set; }
    public PairingMode Pairing { get; set; }
    public string Scoring { get; set; } = string.Empty;
    public int GroupCount { get; set; } = 2;
    public int AdvancePerGroup { get; set; } = 2;
    public int TeamMin { get; set; } = 5;
    public int TeamMax { get; set; } = 7;
    public int BattleDoubles { get; set; } = 3;
    public int BattleSingles { get; set; }
    public int MaxMatchesPerPlayer { get; set; } = 2;
    public bool AllowRepeatPairs { get; set; }
    public BattleTieBreak BattleTieBreak { get; set; }
    public bool HidePlaces { get; set; }

    internal void ApplyTo(Division division)
    {
        division.Name = Name.Trim();
        division.Sport = Sport;
        division.Type = Type;
        division.DrawType = DrawType;
        division.Pairing = SignUpRules.PairingFor(Type, Pairing);
        division.Scoring = Scoring;
        division.GroupCount = GroupCount;
        division.AdvancePerGroup = AdvancePerGroup;
        division.TeamMin = TeamMin;
        division.TeamMax = TeamMax;
        division.BattleDoubles = BattleDoubles;
        division.BattleSingles = BattleSingles;
        division.MaxMatchesPerPlayer = MaxMatchesPerPlayer;
        division.AllowRepeatPairs = AllowRepeatPairs;
        division.BattleTieBreak = BattleTieBreak;
        division.HidePlaces = HidePlaces;
    }
}

public class SaveDivisionRequestValidator : AbstractValidator<SaveDivisionRequest>
{
    public SaveDivisionRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Give the division a name.").MaximumLength(120);
        RuleFor(x => x.Sport).IsInEnum();
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.DrawType).IsInEnum();
        RuleFor(x => x.Pairing).IsInEnum();
        RuleFor(x => x.BattleTieBreak).IsInEnum();
        RuleFor(x => x.Scoring).Must((x, key) => ScoringRules.Find(key)?.Sport == x.Sport)
            .WithMessage("Choose one of the scoring rules for this sport.");
        RuleFor(x => x.GroupCount).InclusiveBetween(2, 16);
        RuleFor(x => x.AdvancePerGroup).InclusiveBetween(1, 4);

        RuleFor(x => x.TeamMin).InclusiveBetween(2, 20);
        RuleFor(x => x.TeamMax).InclusiveBetween(2, 20);
        RuleFor(x => x.TeamMax).GreaterThanOrEqualTo(x => x.TeamMin)
            .WithMessage("The largest team can't be smaller than the smallest.");
        RuleFor(x => x.BattleDoubles).InclusiveBetween(0, 10);
        RuleFor(x => x.BattleSingles).InclusiveBetween(0, 10);
        RuleFor(x => x.MaxMatchesPerPlayer).InclusiveBetween(1, 10);

        When(x => x.Type == DivisionType.GroupBattle, () =>
        {
            RuleFor(x => x.BattleDoubles).Must((x, doubles) => doubles + x.BattleSingles >= 1)
                .WithMessage("A group battle needs at least one match.");
            RuleFor(x => x.TeamMin)
                .Must((x, min) => min * x.MaxMatchesPerPlayer >= x.BattleDoubles * 2 + x.BattleSingles)
                .WithMessage("The smallest team can't fill every match. "
                    + "Raise the team size or the matches per player.");
        });
    }
}
