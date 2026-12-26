using Ralphy.Api.Entities.Tournaments;
using Ralphy.Api.Entities.Enums.Tournaments;

namespace Ralphy.Api.Features.Tournaments.Shared;

/// <summary>What one sign-up is, which is also what the limit counts.</summary>
public enum SignUpKind { Player, Pair, Team }

/// <summary>What a sign-up's status link shows.</summary>
public enum SignUpState { Pending, Waitlisted, Approved, Declined }

public static class SignUpRules
{
    /// <summary>Teams are not drawn at random: anything but whole teams means the organizer forms them.</summary>
    public static PairingMode PairingFor(DivisionType type, PairingMode pairing) =>
        type == DivisionType.GroupBattle && pairing != PairingMode.OwnPartner
            ? PairingMode.SetByOrganizer
            : pairing;

    public static SignUpKind Kind(Division division) => division switch
    {
        { Type: DivisionType.Doubles, Pairing: PairingMode.OwnPartner } => SignUpKind.Pair,
        { Type: DivisionType.GroupBattle, Pairing: PairingMode.OwnPartner } => SignUpKind.Team,
        _ => SignUpKind.Player,
    };

    /// <summary>Places taken, including those of players the organizer added.</summary>
    public static int Taken(Division division) =>
        Kind(division) == SignUpKind.Player ? division.Players.Count : division.Entries.Count;

    public static bool IsFull(Division division) => Taken(division) >= division.SignUpLimit;

    /// <summary>The draw is made from the entries, so sign-up ends when it is made.</summary>
    public static bool IsOpen(Division division) =>
        division.SignUpOpen && division.DrawStatus == DrawStatus.None
        && !(division.SignUpClosesOn < TodayInThePhilippines);

    public static DateOnly TodayInThePhilippines =>
        DateOnly.FromDateTime(DateTime.UtcNow.AddHours(8));

    public static (SignUpState State, int? WaitlistPlace) State(Division division, SignUp signUp)
    {
        switch (signUp.Status)
        {
            case SignUpStatus.Declined:
                return (SignUpState.Declined, null);
            case SignUpStatus.Approved:
                // Approved, but the organizer has removed everyone since.
                return (signUp.Players.Count > 0 ? SignUpState.Approved : SignUpState.Declined, null);
        }

        // First come, first served: the sign-ups beyond the free places wait. When one
        // before them is declined or removed, they move up without anyone doing anything.
        var ahead = division.SignUps.Count(s => s.Status == SignUpStatus.Pending && s.Id < signUp.Id);
        var free = Math.Max(0, division.SignUpLimit - Taken(division) ?? int.MaxValue);
        return ahead < free ? (SignUpState.Pending, null) : (SignUpState.Waitlisted, ahead - free + 1);
    }
}
