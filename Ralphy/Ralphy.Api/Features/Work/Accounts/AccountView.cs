using Ralphy.Domain.Entities.Work;

namespace Ralphy.Api.Features.Work.Accounts;

public class AccountView
{
    public Guid PublicId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}

internal static class AccountViews
{
    public static AccountView ToView(this WorkUser user) => new()
    {
        PublicId = user.PublicId,
        Username = user.Username,
        Email = user.Email,
        IsActive = user.IsActive,
        CreatedAt = user.CreatedAt,
    };
}
