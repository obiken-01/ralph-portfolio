using Ralphy.Domain.Entities.Work;

namespace Ralphy.Api.Features.Work.Tokens;

/// <summary>Everything about a token except the token, which is not stored anywhere.</summary>
public class TokenView
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;

    /// <summary>The first few characters: enough to recognise it, far too few to use it.</summary>
    public string Prefix { get; set; } = string.Empty;

    public List<string> Scopes { get; set; } = new();
    public DateTime? ExpiresAt { get; set; }
    public DateTime? LastUsedAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}

internal static class TokenViews
{
    public static TokenView ToView(this PersonalAccessToken token) => token.Fill(new TokenView());

    public static T Fill<T>(this PersonalAccessToken token, T view) where T : TokenView
    {
        view.Id = token.Id;
        view.Name = token.Name;
        view.Prefix = token.Prefix;
        view.Scopes = token.Scopes.Split(',').ToList();
        view.ExpiresAt = token.ExpiresAt;
        view.LastUsedAt = token.LastUsedAt;
        view.RevokedAt = token.RevokedAt;
        view.IsActive = token.IsActive;
        view.CreatedAt = token.CreatedAt;
        return view;
    }
}
