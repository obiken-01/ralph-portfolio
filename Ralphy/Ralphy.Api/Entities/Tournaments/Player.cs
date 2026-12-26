using Ralphy.Api.Entities.Enums.Tournaments;

namespace Ralphy.Api.Entities.Tournaments;

/// <summary>
/// A person in one division. No contact details are kept, by decision.
/// </summary>
public class Player : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Municipality { get; set; } = string.Empty;
    public string Province { get; set; } = string.Empty;
    public string? Club { get; set; }
    public PlayerLevel Level { get; set; }

    public int DivisionId { get; set; }
    public Division Division { get; set; } = null!;

    /// <summary>Null while a doubles player still waits for a partner.</summary>
    public int? EntryId { get; set; }
    public Entry? Entry { get; set; }

    /// <summary>Null for a player the organizer added.</summary>
    public int? SignUpId { get; set; }
    public SignUp? SignUp { get; set; }
}
