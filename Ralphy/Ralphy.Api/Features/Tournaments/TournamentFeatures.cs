using Ralphy.Api.Features.Tournaments.Auth;
using Ralphy.Api.Features.Tournaments.Draws;
using Ralphy.Api.Features.Tournaments.Entries;
using Ralphy.Api.Features.Tournaments.Logos;
using Ralphy.Api.Features.Tournaments.Organizers;
using Ralphy.Api.Features.Tournaments.PublicPage;
using Ralphy.Api.Features.Tournaments.Results;
using Ralphy.Api.Features.Tournaments.Scoring;
using Ralphy.Api.Features.Tournaments.Setup;
using Ralphy.Api.Features.Tournaments.SignUps;

namespace Ralphy.Api.Features.Tournaments;

internal static class TournamentFeatures
{
    public static void AddTournaments(this IServiceCollection services)
    {
        services.AddScoped<OrganizerSessions>();
        services.AddScoped<SignIn>();
        services.AddScoped<RefreshSession>();
        services.AddScoped<EndSession>();
        services.AddScoped<ChangePassword>();

        services.AddScoped<ListOrganizers>();
        services.AddScoped<AddOrganizer>();
        services.AddScoped<UpdateOrganizer>();

        services.AddScoped<ListTournaments>();
        services.AddScoped<CreateTournament>();
        services.AddScoped<UpdateTournament>();
        services.AddScoped<DeleteTournament>();
        services.AddScoped<FinishTournament>();
        services.AddScoped<ReopenTournament>();
        services.AddScoped<SaveLogo>();
        services.AddScoped<CreateDivision>();
        services.AddScoped<UpdateDivision>();
        services.AddScoped<DeleteDivision>();

        services.AddScoped<AddEntries>();
        services.AddScoped<UpdateEntry>();
        services.AddScoped<RemoveEntry>();
        services.AddScoped<AddTeamMember>();
        services.AddScoped<UpdatePlayer>();
        services.AddScoped<RemovePlayer>();
        services.AddScoped<DrawPairs>();
        services.AddScoped<MakePair>();
        services.AddScoped<SwapPartners>();
        services.AddScoped<FormTeam>();
        services.AddScoped<JoinTeam>();

        services.AddScoped<GetSignUpPage>();
        services.AddScoped<SendSignUp>();
        services.AddScoped<GetSignUpStatus>();
        services.AddScoped<SaveSignUpSettings>();
        services.AddScoped<ApproveSignUp>();
        services.AddScoped<DeclineSignUp>();

        services.AddScoped<MakeDraw>();
        services.AddScoped<RemoveDraw>();
        services.AddScoped<SwapPlaces>();
        services.AddScoped<PublishDraw>();
        services.AddScoped<SetLots>();

        services.AddScoped<SaveResult>();
        services.AddScoped<ClearResult>();
        services.AddScoped<SaveLineups>();
        services.AddScoped<SaveLineResult>();
        services.AddScoped<ClearLineResult>();

        services.AddScoped<GetScorerLink>();
        services.AddScoped<RemoveScorerLink>();
        services.AddScoped<GetScoresheet>();
        services.AddScoped<SaveScoresheet>();
        services.AddScoped<FinishMatch>();

        services.AddScoped<GetPublicPage>();
    }
}
