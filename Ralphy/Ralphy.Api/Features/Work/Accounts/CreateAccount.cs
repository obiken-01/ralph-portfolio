using Ralphy.Api.Entities.Work;
using Ralphy.Api.Services;
using Ralphy.Api.Data;

namespace Ralphy.Api.Features.Work.Accounts;

public class CreateAccountRequest
{
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public class CreateAccount(AppDbContext db, IPasswordService passwords)
{
    public async Task<AccountView> HandleAsync(CreateAccountRequest request, CancellationToken ct)
    {
        await db.EnsureFreeAsync(request.Username, request.Email, exceptPublicId: null, ct);

        var user = new WorkUser
        {
            PublicId = Guid.NewGuid(),
            Username = request.Username,
            Email = request.Email,
            PasswordHash = passwords.HashPassword(request.Password),
            IsActive = true,
        };
        db.WorkUsers.Add(user);
        await db.SaveChangesAsync(ct);

        return user.ToView();
    }
}
