using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Ralphy.Api.Features.Tournaments.Auth;
using Ralphy.Domain.Entities.Tournaments;
using Ralphy.Domain.Interfaces;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.Organizers;

public record AddOrganizerRequest(string Name, string Email, string Password);

public class AddOrganizerRequestValidator : AbstractValidator<AddOrganizerRequest>
{
    public AddOrganizerRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Enter a name.").MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().WithMessage("Enter a valid email.").MaximumLength(255);
        RuleFor(x => x.Password).OrganizerPassword();
    }
}

public class AddOrganizer(AppDbContext db, IPasswordService passwords)
{
    public async Task<OrganizerView> HandleAsync(AddOrganizerRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLower();
        if (await db.TournamentOrganizers.AnyAsync(o => o.Email == email, ct))
            throw new InvalidOperationException("An organizer with that email already exists.");

        var organizer = new TournamentOrganizer
        {
            Name = request.Name.Trim(), Email = email,
            PasswordHash = passwords.HashPassword(request.Password),
        };
        db.TournamentOrganizers.Add(organizer);
        await db.SaveChangesAsync(ct);
        return organizer.ToView();
    }
}
