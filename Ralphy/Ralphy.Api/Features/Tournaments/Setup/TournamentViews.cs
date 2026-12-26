using Ralphy.Api.Features.Tournaments.Logos;
using Ralphy.Api.Entities.Tournaments;
using Ralphy.Api.Entities.Enums.Tournaments;

namespace Ralphy.Api.Features.Tournaments.Setup;

public record DivisionSummary(int Id, string Name, Sport Sport, DivisionType Type, DrawStatus DrawStatus);

public record TournamentView(
    int Id, string Name, string Slug, DateOnly StartDate, DateOnly EndDate, string Venue,
    DateTime? FinishedAt, string? Logo, List<LogoView> Logos, List<DivisionSummary> Divisions);

internal static class TournamentViews
{
    public static TournamentView ToView(this Tournament t) =>
        new(t.Id, t.Name, t.Slug, t.StartDate, t.EndDate, t.Venue,
            t.FinishedAt, t.OwnLogo(), t.Logos.ToViews(),
            t.Divisions.OrderBy(d => d.Id)
                .Select(d => new DivisionSummary(d.Id, d.Name, d.Sport, d.Type, d.DrawStatus)).ToList());
}
