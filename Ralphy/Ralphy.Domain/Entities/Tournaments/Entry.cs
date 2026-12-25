namespace Ralphy.Domain.Entities.Tournaments;

/// <summary>What takes a place in the draw: one player, a pair or a team.</summary>
public class Entry : BaseEntity
{
    /// <summary>Group battles only. Other entries are named after their players.</summary>
    public string? TeamName { get; set; }

    /// <summary>1 is the strongest. Null means not seeded.</summary>
    public int? Seed { get; set; }

    /// <summary>The drawing of lots, when a group is still level after every tiebreak.</summary>
    public int? Lot { get; set; }

    public int DivisionId { get; set; }
    public Division Division { get; set; } = null!;

    public ICollection<Player> Players { get; set; } = new List<Player>();
}
