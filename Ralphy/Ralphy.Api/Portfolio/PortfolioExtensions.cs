using Microsoft.Extensions.DependencyInjection;
using Ralphy.Api.Portfolio.Mappings;
using Ralphy.Api.Portfolio.Services;
using Ralphy.Api.Portfolio.Services.Interfaces;

namespace Ralphy.Api.Portfolio
{
    public static class PortfolioExtensions
    {
        public static IServiceCollection AddPortfolio(
            this IServiceCollection services)
        {
            // AutoMapper
            services.AddAutoMapper(cfg => { }, typeof(MappingProfile));

            // Services
            services.AddScoped<IAuthService, AuthService>();
            services.AddScoped<IPostService, PostService>();
            services.AddScoped<ITagService, TagService>();
            services.AddScoped<ILocationService, LocationService>();
            services.AddScoped<ICommentService, CommentService>();
            services.AddScoped<IPhotoService, PhotoService>();
            services.AddScoped<IVideoService, VideoService>();
            services.AddScoped<IAboutService, AboutService>();
            services.AddScoped<IContactService, ContactService>();
            services.AddScoped<IShoppingListService, ShoppingListService>();

            return services;
        }
    }
}