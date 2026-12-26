using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Accounts;

public class UpdateAccountRequest
{
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
}

public class UpdateAccount(AppDbContext db)
{
    public async Task<AccountView> HandleAsync(Guid publicId, UpdateAccountRequest request, CancellationToken ct)
    {
        var user = await db.AccountAsync(publicId, ct);
        await db.EnsureFreeAsync(request.Username, request.Email, exceptPublicId: publicId, ct);

        user.Username = request.Username;
        user.Email = request.Email;
        user.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        return user.ToView();
    }
}
