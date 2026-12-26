using Microsoft.EntityFrameworkCore;
using Ralphy.Api.Features.Work.Accounts;
using Ralphy.Domain.Entities;
using Ralphy.Domain.Entities.Work;
using Ralphy.Domain.Enums;
using Ralphy.Domain.Interfaces;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Auth;

/// <summary>
/// A short-lived access token, sent with every request, and a refresh token that
/// gets the next pair. The site and Studio both work with the access token.
/// </summary>
public class WorkSession
{
    public string AccessToken { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public AccountView User { get; set; } = null!;
}

public class SessionRequest
{
    public string RefreshToken { get; set; } = string.Empty;
}

/// <summary>Starting and finding sessions, for signing in, refreshing and signing out.</summary>
public class WorkSessions(AppDbContext db, ITokenService tokens)
{
    /// <summary>Saving is up to the caller, so that ending an old session goes in the same step.</summary>
    public WorkSession Start(WorkUser user)
    {
        var refresh = new RefreshToken
        {
            Token = tokens.GenerateRefreshToken(),
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            UserId = user.Id,
            UserType = UserType.Work,
        };
        db.RefreshTokens.Add(refresh);

        return new WorkSession
        {
            AccessToken = tokens.GenerateAccessToken(user.Id, user.Email, user.Username, UserType.Work),
            RefreshToken = refresh.Token,
            ExpiresAt = DateTime.UtcNow.AddMinutes(15),
            User = user.ToView(),
        };
    }

    /// <summary>
    /// The three kinds of account share this table and their ids overlap, so without
    /// the check on the type, one could be exchanged for another.
    /// </summary>
    public async Task<RefreshToken> FindAsync(string refreshToken, CancellationToken ct) =>
        await db.RefreshTokens.FirstOrDefaultAsync(t => t.Token == refreshToken && t.UserType == UserType.Work, ct)
            ?? throw new UnauthorizedAccessException("Invalid refresh token");
}
