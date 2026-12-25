using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Ralphy.Api.Features.Tournaments.Organizers;
using Ralphy.Domain.Interfaces;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.Auth;

public record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty().WithMessage("Enter your current password.");
        RuleFor(x => x.NewPassword).OrganizerPassword();
    }
}

public class ChangePassword(AppDbContext db, IPasswordService passwords)
{
    public async Task HandleAsync(int organizerId, ChangePasswordRequest request, CancellationToken ct)
    {
        var organizer = await db.TournamentOrganizers.SingleAsync(o => o.Id == organizerId, ct);
        if (!passwords.VerifyPassword(request.CurrentPassword, organizer.PasswordHash))
            throw new InvalidOperationException("The current password is not right.");

        organizer.PasswordHash = passwords.HashPassword(request.NewPassword);
        organizer.UpdatedAt = DateTime.UtcNow;
        await db.EndAllSessionsAsync(organizerId, ct);
        await db.SaveChangesAsync(ct);
    }
}
