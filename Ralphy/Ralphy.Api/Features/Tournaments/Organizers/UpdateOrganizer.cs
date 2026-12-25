using FluentValidation;
using Ralphy.Api.Features.Tournaments.Auth;
using Ralphy.Domain.Interfaces;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.Organizers;

/// <summary>A null password keeps the current one.</summary>
public record UpdateOrganizerRequest(string Name, bool IsActive, string? NewPassword);

public class UpdateOrganizerRequestValidator : AbstractValidator<UpdateOrganizerRequest>
{
    public UpdateOrganizerRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Enter a name.").MaximumLength(100);
        RuleFor(x => x.NewPassword!).OrganizerPassword().When(x => x.NewPassword is not null);
    }
}

public class UpdateOrganizer(AppDbContext db, IPasswordService passwords)
{
    public async Task<OrganizerView> HandleAsync(int id, UpdateOrganizerRequest request, CancellationToken ct)
    {
        var organizer = await db.FindOrganizerAsync(id, ct);
        organizer.Name = request.Name.Trim();
        organizer.IsActive = request.IsActive;
        organizer.UpdatedAt = DateTime.UtcNow;

        if (request.NewPassword is not null)
            organizer.PasswordHash = passwords.HashPassword(request.NewPassword);
        if (request.NewPassword is not null || !request.IsActive)
            await db.EndAllSessionsAsync(id, ct);

        await db.SaveChangesAsync(ct);
        return organizer.ToView();
    }
}
