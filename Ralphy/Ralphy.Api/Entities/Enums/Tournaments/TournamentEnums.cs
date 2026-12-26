namespace Ralphy.Api.Entities.Enums.Tournaments;

// Persisted as ints. Add members at the end; never renumber.

public enum Sport { Badminton, Tennis, TableTennis, Pickleball }

public enum DivisionType { Singles, Doubles, GroupBattle }

public enum DrawType { Knockout, RoundRobin, GroupsThenKnockout }

/// <summary>
/// How doubles pairs are made. For group battles: OwnPartner means whole teams enter,
/// SetByOrganizer means players enter alone and the organizer forms the teams.
/// </summary>
public enum PairingMode { OwnPartner, Random, SetByOrganizer }

public enum PlayerLevel { Novice, Beginner, Intermediate, Advanced }

public enum DrawStatus { None, Draft, Published }

/// <summary>Waiting for a place is not stored: it follows from the limit and the order.</summary>
public enum SignUpStatus { Pending, Approved, Declined }

public enum MatchStage { Group, Knockout }

public enum MatchOutcome { Played, Walkover, Retired }

public enum Side { Home, Away }

/// <summary>What settles a group battle when both teams win the same number of matches.</summary>
public enum BattleTieBreak { TotalPoints, DecidingMatch }
