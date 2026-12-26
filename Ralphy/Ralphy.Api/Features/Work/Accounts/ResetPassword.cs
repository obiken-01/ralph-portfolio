using Ralphy.Domain.Interfaces;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Accounts;

public class ResetPasswordRequest
{
    public string NewPassword { get; set; } = string.Empty;
}

public class ResetPassword(AppDbContext db, IPasswordService passwords)
{
    public async Task HandleAsync(Guid publicId, ResetPasswordRequest request, CancellationToken ct)
    {
        var user = await db.AccountAsync(publicId, ct);

        user.PasswordHash = passwords.HashPassword(request.NewPassword);
        user.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }
}
