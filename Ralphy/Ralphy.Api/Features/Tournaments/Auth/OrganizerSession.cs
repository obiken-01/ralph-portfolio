using Ralphy.Domain.Entities;
using Ralphy.Domain.Entities.Tournaments;
using Ralphy.Domain.Enums;
using Ralphy.Domain.Interfaces;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.Auth;

public record OrganizerView(int Id, string Name, string Email, bool IsActive);

public record OrganizerSession(
    string AccessToken, string RefreshToken, DateTime ExpiresAt, OrganizerView Organizer);

/// <summary>Issues the token pair; shared by signing in and refreshing.</summary>
public class OrganizerSessions(AppDbContext db, ITokenService tokens)
{
    public OrganizerSession Start(TournamentOrganizer organizer)
    {
        var refresh = new RefreshToken
        {
            Token = tokens.GenerateRefreshToken(),
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            UserId = organizer.Id,
            UserType = UserType.Organizer,
        };
        db.RefreshTokens.Add(refresh);

        return new(
            tokens.GenerateAccessToken(organizer.Id, organizer.Email, organizer.Name, UserType.Organizer),
            refresh.Token, DateTime.UtcNow.AddMinutes(15), organizer.ToView());
    }
}

internal static class OrganizerViews
{
    public static OrganizerView ToView(this TournamentOrganizer o) => new(o.Id, o.Name, o.Email, o.IsActive);
}
