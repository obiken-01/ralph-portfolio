using Ralphy.Api.Entities.Enums.Tournaments;

namespace Ralphy.Api.Entities.Tournaments;

/// <summary>
/// A form sent from the public sign-up page: one player, a pair or a team. Its people
/// become players of the division only when the organizer approves it.
/// </summary>
public class SignUp : BaseEntity
{
    /// <summary>The private part of the link that shows its status.</summary>
    public string Code { get; set; } = string.Empty;

    public SignUpStatus Status { get; set; }

    /// <summary>Teams only.</summary>
    public string? TeamName { get; set; }

    /// <summary>The people as they were typed in, as JSON.</summary>
    public string People { get; set; } = "[]";

    public int DivisionId { get; set; }
    public Division Division { get; set; } = null!;

    /// <summary>Who came into the division through it.</summary>
    public ICollection<Player> Players { get; set; } = new List<Player>();
}
