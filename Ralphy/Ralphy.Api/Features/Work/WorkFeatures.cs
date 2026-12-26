using Ralphy.Api.Features.Work.Labels;
using Ralphy.Api.Features.Work.Projects;

namespace Ralphy.Api.Features.Work;

internal static class WorkFeatures
{
    public static void AddWork(this IServiceCollection services)
    {
        services.AddScoped<ListLabels>();
        services.AddScoped<CreateLabel>();
        services.AddScoped<UpdateLabel>();
        services.AddScoped<DeleteLabel>();

        services.AddScoped<ListProjects>();
        services.AddScoped<GetProject>();
        services.AddScoped<GetTimeline>();
        services.AddScoped<CreateProject>();
        services.AddScoped<UpdateProject>();
        services.AddScoped<DeleteProject>();
        services.AddScoped<ListMembers>();
        services.AddScoped<AddMember>();
        services.AddScoped<ChangeMemberRole>();
        services.AddScoped<RemoveMember>();
    }
}
