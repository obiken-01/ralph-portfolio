using FluentValidation;
using Ralphy.Api.Features.Tournaments.Setup;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Domain.Entities.Tournaments;
using Ralphy.Domain.Interfaces;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.Logos;

/// <summary>
/// Without a name the logo is the tournament's own. The preset is the key of one of the
/// site's ready-made logos; without one the logo is removed.
/// </summary>
public record ChooseLogoRequest(string? Name, string? Preset);

public class ChooseLogoRequestValidator : AbstractValidator<ChooseLogoRequest>
{
    public ChooseLogoRequestValidator()
    {
        RuleFor(x => x.Name).MaximumLength(100);
        RuleFor(x => x.Preset).Matches("^[a-z]+(-[a-z]+)*$").MaximumLength(40)
            .WithMessage("Choose one of the ready-made logos.");
    }
}

public class SaveLogo(AppDbContext db, ICloudinaryService cloudinary)
{
    public const long MaxBytes = 2 * 1024 * 1024;

    public async Task<TournamentView> ChooseAsync(
        int tournamentId, int organizerId, ChooseLogoRequest request, CancellationToken ct)
    {
        var tournament = await db.OwnedTournamentAsync(tournamentId, organizerId, ct);
        return await ReplaceAsync(tournament, request.Name, request.Preset, null, ct);
    }

    public async Task<TournamentView> UploadAsync(
        int tournamentId, int organizerId, string? name, IFormFile file, CancellationToken ct)
    {
        if (name?.Trim().Length > 100)
            throw new InvalidOperationException("That name is too long.");
        if (file.Length > MaxBytes)
            throw new InvalidOperationException("The picture is too large. Use one under 2 MB.");

        var tournament = await db.OwnedTournamentAsync(tournamentId, organizerId, ct);
        var upload = await cloudinary.UploadPhotoAsync(file, $"ralphy/tournaments/{tournamentId}");
        return await ReplaceAsync(tournament, name, upload.Url, upload.PublicId, ct);
    }

    private async Task<TournamentView> ReplaceAsync(
        Tournament tournament, string? name, string? value, string? publicId, CancellationToken ct)
    {
        name = name?.Trim() ?? "";
        var logo = tournament.Logos.FirstOrDefault(l => l.IsNamed(name));
        var oldPicture = logo?.PublicId;

        if (value is null)
        {
            if (logo is not null)
                tournament.Logos.Remove(logo);
        }
        else
        {
            if (logo is null)
                tournament.Logos.Add(logo = new TournamentLogo { Name = name });
            logo.Logo = value;
            logo.PublicId = publicId;
            logo.UpdatedAt = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(ct);
        // Last, so that a failed save never leaves a logo without its picture.
        if (oldPicture is not null)
            await cloudinary.DeleteMediaAsync(oldPicture);
        return tournament.ToView();
    }
}
