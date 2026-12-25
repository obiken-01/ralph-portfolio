namespace Ralphy.Domain.Entities.Tournaments;

/// <summary>
/// The logo of a tournament, or of a club or team in it. Clubs are only text on their
/// players, so the name is what ties a logo to them.
/// </summary>
public class TournamentLogo : BaseEntity
{
    public int TournamentId { get; set; }
    public Tournament Tournament { get; set; } = null!;

    /// <summary>The club or team. Empty for the tournament's own logo.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The key of a ready-made logo the site draws itself, or the address of an uploaded picture.</summary>
    public string Logo { get; set; } = string.Empty;

    /// <summary>The uploaded picture in Cloudinary. Null for a ready-made logo.</summary>
    public string? PublicId { get; set; }
}
