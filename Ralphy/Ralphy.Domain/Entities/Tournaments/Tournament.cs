namespace Ralphy.Domain.Entities.Tournaments;

public class Tournament : BaseEntity
{
    public string Name { get; set; } = string.Empty;

    /// <summary>The public address. Set once, so a shared link never breaks.</summary>
    public string Slug { get; set; } = string.Empty;

    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string Venue { get; set; } = string.Empty;

    public int OrganizerId { get; set; }
    public TournamentOrganizer Organizer { get; set; } = null!;

    public ICollection<TournamentLogo> Logos { get; set; } = new List<TournamentLogo>();
    public ICollection<Division> Divisions { get; set; } = new List<Division>();
}
