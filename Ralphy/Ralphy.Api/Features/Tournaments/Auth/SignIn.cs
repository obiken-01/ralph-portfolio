using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Ralphy.Domain.Interfaces;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.Auth;

public record SignInRequest(string Email, string Password);

public class SignInRequestValidator : AbstractValidator<SignInRequest>
{
    public SignInRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().WithMessage("Enter your email.");
        RuleFor(x => x.Password).NotEmpty().WithMessage("Enter your password.");
    }
}

public class SignIn(AppDbContext db, IPasswordService passwords, OrganizerSessions sessions)
{
    public async Task<OrganizerSession> HandleAsync(SignInRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLower();
        var organizer = await db.TournamentOrganizers.FirstOrDefaultAsync(o => o.Email == email, ct);

        if (organizer is null || !passwords.VerifyPassword(request.Password, organizer.PasswordHash))
            throw new UnauthorizedAccessException("Invalid email or password");
        if (!organizer.IsActive)
            throw new UnauthorizedAccessException("Account is deactivated");

        var session = sessions.Start(organizer);
        await db.SaveChangesAsync(ct);
        return session;
    }
}
