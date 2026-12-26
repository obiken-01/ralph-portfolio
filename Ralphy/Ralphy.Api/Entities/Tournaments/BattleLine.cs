using Ralphy.Api.Entities.Enums.Tournaments;

namespace Ralphy.Api.Entities.Tournaments;

/// <summary>One match inside a group battle, with the players each team sends.</summary>
public class BattleLine : BaseEntity
{
    /// <summary>From 1.</summary>
    public int Number { get; set; }
    public bool IsDoubles { get; set; }

    /// <summary>The extra match that settles a level battle.</summary>
    public bool IsDecider { get; set; }

    public int? HomePlayer1Id { get; set; }
    public Player? HomePlayer1 { get; set; }
    public int? HomePlayer2Id { get; set; }
    public Player? HomePlayer2 { get; set; }
    public int? AwayPlayer1Id { get; set; }
    public Player? AwayPlayer1 { get; set; }
    public int? AwayPlayer2Id { get; set; }
    public Player? AwayPlayer2 { get; set; }

    public Side? WinnerSide { get; set; }
    public MatchOutcome Outcome { get; set; }
    public string Scores { get; set; } = string.Empty;

    /// <inheritdoc cref="Match.LiveScore"/>
    public string? LiveScore { get; set; }

    public int MatchId { get; set; }
    public Match Match { get; set; } = null!;
}
