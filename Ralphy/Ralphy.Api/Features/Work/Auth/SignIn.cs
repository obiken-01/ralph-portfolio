using Microsoft.EntityFrameworkCore;
using Ralphy.Domain.Interfaces;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Auth;

public class SignInRequest
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public class SignIn(AppDbContext db, IPasswordService passwords, WorkSessions sessions)
{
    public async Task<WorkSession> HandleAsync(SignInRequest request, CancellationToken ct)
    {
        var user = await db.WorkUsers.FirstOrDefaultAsync(u => u.Email.ToLower() == request.Email.ToLower(), ct)
            ?? throw new UnauthorizedAccessException("Invalid email or password");

        if (!user.IsActive)
            throw new UnauthorizedAccessException("Account is deactivated");

        if (!passwords.VerifyPassword(request.Password, user.PasswordHash))
            throw new UnauthorizedAccessException("Invalid email or password");

        var session = sessions.Start(user);
        await db.SaveChangesAsync(ct);
        return session;
    }
}
