using Ralphy.Api.Entities.Enums.Tournaments;

namespace Ralphy.Api.Entities.Tournaments;

/// <summary>One competition inside a tournament, such as "Pickleball doubles, beginner".</summary>
public class Division : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public Sport Sport { get; set; }
    public DivisionType Type { get; set; }
    public DrawType DrawType { get; set; }
    public PairingMode Pairing { get; set; }

    /// <summary>Key of a rule in ScoringRules.</summary>
    public string Scoring { get; set; } = string.Empty;

    // Groups, then knockout
    public int GroupCount { get; set; } = 2;
    public int AdvancePerGroup { get; set; } = 2;

    // Group battles
    public int TeamMin { get; set; } = 5;
    public int TeamMax { get; set; } = 7;
    public int BattleDoubles { get; set; } = 3;
    public int BattleSingles { get; set; }
    public int MaxMatchesPerPlayer { get; set; } = 2;
    public bool AllowRepeatPairs { get; set; }
    public BattleTieBreak BattleTieBreak { get; set; }

    /// <summary>Keeps municipality, province and club off the public page.</summary>
    public bool HidePlaces { get; set; }

    // Online sign-up
    public bool SignUpOpen { get; set; }

    /// <summary>The last day to sign up, in the Philippines. Null means no closing date.</summary>
    public DateOnly? SignUpClosesOn { get; set; }

    /// <summary>
    /// How many players, pairs or teams there is room for, counted the way they sign up.
    /// Later ones wait. Null means no limit.
    /// </summary>
    public int? SignUpLimit { get; set; }

    public DrawStatus DrawStatus { get; set; }

    /// <summary>
    /// Concurrency token (PostgreSQL's xmin). Results of one division move other
    /// matches in it, so every change to its draw also touches this row, and the
    /// second of two simultaneous changes gets a 409.
    /// </summary>
    public uint RowVersion { get; set; }

    public int TournamentId { get; set; }
    public Tournament Tournament { get; set; } = null!;

    public ICollection<Entry> Entries { get; set; } = new List<Entry>();
    public ICollection<Player> Players { get; set; } = new List<Player>();
    public ICollection<SignUp> SignUps { get; set; } = new List<SignUp>();
    public ICollection<Match> Matches { get; set; } = new List<Match>();
}
