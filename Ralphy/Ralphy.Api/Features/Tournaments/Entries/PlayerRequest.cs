using FluentValidation;
using Ralphy.Api.Entities.Tournaments;
using Ralphy.Api.Entities.Enums.Tournaments;

namespace Ralphy.Api.Features.Tournaments.Entries;

public record PlayerRequest(
    string Name, string Municipality, string Province, string? Club, PlayerLevel Level)
{
    internal Player ToPlayer(Division division)
    {
        var player = new Player { Division = division };
        ApplyTo(player);
        return player;
    }

    internal void ApplyTo(Player player)
    {
        player.Name = string.Join(' ', Name.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        player.Municipality = Municipality.Trim();
        player.Province = Province.Trim();
        player.Club = string.IsNullOrWhiteSpace(Club) ? null : Club.Trim();
        player.Level = Level;
    }
}

public class PlayerRequestValidator : AbstractValidator<PlayerRequest>
{
    public PlayerRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Enter the player's name.").MaximumLength(100);
        RuleFor(x => x.Municipality).NotEmpty().WithMessage("Enter the municipality.").MaximumLength(100);
        RuleFor(x => x.Province).NotEmpty().WithMessage("Enter the province.").MaximumLength(100);
        RuleFor(x => x.Club).MaximumLength(100);
        RuleFor(x => x.Level).IsInEnum();
    }
}
