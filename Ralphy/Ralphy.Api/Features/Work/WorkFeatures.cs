using Ralphy.Api.Features.Work.Accomplishments;
using Ralphy.Api.Features.Work.Labels;
using Ralphy.Api.Features.Work.Projects;
using Ralphy.Api.Features.Work.Tasks;
using Ralphy.Api.Features.Work.TimeLogs;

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

        services.AddScoped<ListTasks>();
        services.AddScoped<GetBoard>();
        services.AddScoped<GetTask>();
        services.AddScoped<ExportTasks>();
        services.AddScoped<CreateTask>();
        services.AddScoped<UpdateTask>();
        services.AddScoped<MoveTask>();
        services.AddScoped<SetTaskStatus>();
        services.AddScoped<AssignTask>();
        services.AddScoped<DeleteTask>();

        services.AddScoped<ListTimeLogs>();
        services.AddScoped<ExportTimeLogs>();
        services.AddScoped<CreateTimeLog>();
        services.AddScoped<UpdateTimeLog>();
        services.AddScoped<DeleteTimeLog>();
        services.AddScoped<GetAccomplishments>();
    }
}
