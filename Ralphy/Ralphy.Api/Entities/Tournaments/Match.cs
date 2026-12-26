using Ralphy.Api.Entities.Enums.Tournaments;

namespace Ralphy.Api.Entities.Tournaments;

/// <summary>
/// One tie between two entries. In a knockout, the winner of round r, position p
/// goes to round r+1, position p/2: home if p is even, away if it is odd.
/// </summary>
public class Match : BaseEntity
{
    public MatchStage Stage { get; set; }

    /// <summary>From 0 (group A). Null in the knockout.</summary>
    public int? GroupNumber { get; set; }

    /// <summary>From 1.</summary>
    public int Round { get; set; }

    /// <summary>From 0, within the round.</summary>
    public int Position { get; set; }

    public int? HomeEntryId { get; set; }
    public Entry? HomeEntry { get; set; }
    public int? AwayEntryId { get; set; }
    public Entry? AwayEntry { get; set; }

    /// <summary>The group place that fills a side, such as "A1".</summary>
    public string? HomeSource { get; set; }
    public string? AwaySource { get; set; }

    /// <summary>A first-round match with one side: it is never played.</summary>
    public bool IsBye { get; set; }

    public Side? WinnerSide { get; set; }
    public MatchOutcome Outcome { get; set; }

    /// <summary>Home first: "15-11 13-15 15-9". Empty for a group battle.</summary>
    public string Scores { get; set; } = string.Empty;

    /// <summary>The score so far while someone keeps it: "11-7 4-3", in tennis "6-4 2-1|30-15".</summary>
    public string? LiveScore { get; set; }

    public bool LineupsPublished { get; set; }

    public int DivisionId { get; set; }
    public Division Division { get; set; } = null!;

    /// <summary>The matches inside a group battle.</summary>
    public ICollection<BattleLine> Lines { get; set; } = new List<BattleLine>();
}
