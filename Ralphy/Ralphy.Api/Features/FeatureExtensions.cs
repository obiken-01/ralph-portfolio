using FluentValidation;
using Ralphy.Api.Features.Tournaments;
using Ralphy.Api.Features.Work.Labels;

namespace Ralphy.Api.Features;

public static class FeatureExtensions
{
    /// <summary>
    /// Every handler is listed here by name. Features do not call each other's
    /// handlers; what two of them share goes in a plain class beside them.
    /// </summary>
    public static IServiceCollection AddFeatures(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(FeatureExtensions).Assembly);

        services.AddScoped<ListLabels>();
        services.AddScoped<CreateLabel>();
        services.AddScoped<UpdateLabel>();
        services.AddScoped<DeleteLabel>();

        services.AddTournaments();

        return services;
    }
}
