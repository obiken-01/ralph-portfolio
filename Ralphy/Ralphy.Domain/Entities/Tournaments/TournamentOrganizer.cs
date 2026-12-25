namespace Ralphy.Domain.Entities.Tournaments;

/// <summary>
/// Someone allowed to run tournaments. A third identity space beside the blog's
/// User and the Work module's WorkUser: an organizer can open neither.
/// </summary>
public class TournamentOrganizer : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}
