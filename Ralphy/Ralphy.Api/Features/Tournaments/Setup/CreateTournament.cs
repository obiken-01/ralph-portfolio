using Ralphy.Domain.Entities.Tournaments;
using Ralphy.Infrastructure.Data;
using System.Security.Cryptography;
using System.Text;

namespace Ralphy.Api.Features.Tournaments.Setup;

public class CreateTournament(AppDbContext db)
{
    public async Task<TournamentView> HandleAsync(
        int organizerId, SaveTournamentRequest request, CancellationToken ct)
    {
        var tournament = new Tournament
        {
            OrganizerId = organizerId,
            Name = request.Name.Trim(),
            Slug = MakeSlug(request.Name),
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            Venue = request.Venue.Trim(),
        };
        db.Tournaments.Add(tournament);
        await db.SaveChangesAsync(ct);
        return tournament.ToView();
    }

    /// <summary>
    /// "Mindoro Racket Open" becomes "mindoro-racket-open-k3f9x". The random end keeps
    /// two events of the same name apart.
    /// </summary>
    public static string MakeSlug(string name)
    {
        var text = new StringBuilder();
        foreach (var c in name.Normalize(NormalizationForm.FormD).ToLowerInvariant())
        {
            if (char.IsAsciiLetterOrDigit(c))
                text.Append(c);
            else if ((char.IsWhiteSpace(c) || char.IsPunctuation(c)) && text.Length > 0 && text[^1] != '-')
                text.Append('-');
        }

        var words = text.ToString().Trim('-');
        if (words.Length > 60) words = words[..60].Trim('-');
        var end = RandomNumberGenerator.GetString("abcdefghjkmnpqrstuvwxyz23456789", 5);
        return words.Length == 0 ? end : $"{words}-{end}";
    }
}
