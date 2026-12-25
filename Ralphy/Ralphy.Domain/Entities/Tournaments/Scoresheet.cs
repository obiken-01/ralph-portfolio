namespace Ralphy.Domain.Entities.Tournaments;

/// <summary>
/// The rallies of one match as the scorer's phone recorded them, so that another phone
/// can open the same link and go on from there.
/// </summary>
public class Scoresheet : BaseEntity
{
    /// <summary>The private part of the scorer's link.</summary>
    public string Code { get; set; } = string.Empty;

    public int MatchId { get; set; }
    public Match Match { get; set; } = null!;

    /// <summary>The match inside a group battle, from 1. 0 for a match on its own.</summary>
    public int LineNumber { get; set; }

    /// <summary>Who the rallies are about. If the players change, the sheet starts again.</summary>
    public string Players { get; set; } = string.Empty;

    /// <summary>JSON written and read by the site. The API only keeps it.</summary>
    public string? Log { get; set; }

    /// <summary>Goes up with every save, so an outdated phone can't undo a newer one.</summary>
    public int Version { get; set; }
}
