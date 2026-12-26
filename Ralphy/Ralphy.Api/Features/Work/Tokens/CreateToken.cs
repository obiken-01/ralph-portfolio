using Ralphy.Domain.Entities.Work;
using Ralphy.Infrastructure.Data;
using Ralphy.Infrastructure.Services;

namespace Ralphy.Api.Features.Work.Tokens;

public class CreateTokenRequest
{
    public string Name { get; set; } = string.Empty;

    /// <summary>Read-only unless asked otherwise, so that write access is a decision.</summary>
    public List<string>? Scopes { get; set; } = new() { "tasks:read" };

    public DateTime? ExpiresAt { get; set; }
}

public class CreatedToken : TokenView
{
    /// <summary>Shown this one time. Whoever loses it needs a new token.</summary>
    public string Token { get; set; } = string.Empty;
}

public class CreateToken(AppDbContext db)
{
    private static readonly string[] KnownScopes = ["tasks:read", "tasks:write"];

    public async Task<CreatedToken> HandleAsync(int userId, CreateTokenRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new ArgumentException("A token needs a name so you can tell them apart later.");

        var scopes = (request.Scopes ?? [])
            .Select(s => s.Trim().ToLowerInvariant())
            .Where(s => s != "")
            .Distinct()
            .ToList();

        if (scopes.Count == 0)
            throw new ArgumentException("A token needs at least one scope.");

        var unknown = scopes.Except(KnownScopes).ToList();
        if (unknown.Count > 0)
            throw new ArgumentException($"Unknown scope(s): {string.Join(", ", unknown)}");

        if (request.ExpiresAt <= DateTime.UtcNow)
            throw new ArgumentException("The expiry date is already in the past.");

        var secret = PatSecret.Generate();
        var token = new PersonalAccessToken
        {
            Name = request.Name.Trim(),
            TokenHash = PatSecret.Hash(secret),
            Prefix = secret[..(PatSecret.Prefix.Length + 4)],
            Scopes = string.Join(",", scopes),
            ExpiresAt = request.ExpiresAt,
            WorkUserId = userId,
        };
        db.PersonalAccessTokens.Add(token);
        await db.SaveChangesAsync(ct);

        return token.Fill(new CreatedToken { Token = secret });
    }
}
