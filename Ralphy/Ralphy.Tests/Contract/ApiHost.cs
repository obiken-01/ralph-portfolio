using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Moq;
using Ralphy.Domain.Interfaces;
using Ralphy.Domain.Models;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Tests.Contract;

/// <summary>
/// The real API, from routing to JSON, over a throwaway SQLite database. Only the
/// two paid outside services are faked, so nothing leaves the machine.
/// </summary>
public sealed class ApiHost : WebApplicationFactory<Program>
{
    public const string ShoppingListKey = "contract-tests";

    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    /// <summary>Every "METHOD route-template" a request has reached.</summary>
    public HashSet<string> Reached { get; } = [];

    public ApiHost()
    {
        _connection.Open();
        _connection.CreateFunction(
            "gen_random_uuid", () => Guid.NewGuid().ToString().ToUpperInvariant());
    }

    private static readonly Lock Starting = new();

    /// <summary>
    /// One host starts at a time. Program.cs keeps its startup logger in a static
    /// field, and two hosts starting together can both try to freeze the same one,
    /// which makes the second fail.
    /// </summary>
    protected override IHost CreateHost(IHostBuilder builder)
    {
        lock (Starting)
            return base.CreateHost(builder);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:SecretKey", new string('k', 32));
        builder.UseSetting("ShoppingList:ApiKey", ShoppingListKey);
        builder.UseSetting("Cloudinary:CloudName", "tests");
        builder.UseSetting("Cloudinary:ApiKey", "tests");
        builder.UseSetting("Cloudinary:ApiSecret", "tests");
        builder.UseSetting("Serilog:MinimumLevel:Default", "Fatal");

        builder.ConfigureServices(services =>
        {
            foreach (var descriptor in services
                .Where(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>)
                         || d.ServiceType.FullName!.Contains("IDbContextOptionsConfiguration"))
                .ToList())
            {
                services.Remove(descriptor);
            }

            services.AddDbContext<AppDbContext>(options => options
                .UseSqlite(_connection)
                .ReplaceService<IMigrator, CreateSchemaInstead>());

            services.RemoveAll<ICloudinaryService>();
            services.AddSingleton(Cloudinary());

            services.RemoveAll<IAnthropicService>();
            services.AddSingleton(Mock.Of<IAnthropicService>(a =>
                a.ParseShoppingListAsync(It.IsAny<IFormFile>()) == Task.FromResult(
                    """[{"name":"Rice","quantity":"2","unit":"kg","notes":"any"}]""")));

            services.AddSingleton<IStartupFilter>(new RecordRoutes(Reached));
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
            _connection.Dispose();
    }

    private static ICloudinaryService Cloudinary()
    {
        var upload = new CloudinaryUploadResult
        {
            Url = "https://res.cloudinary.com/demo/image/upload/new.jpg",
            PublicId = "new",
            Format = "jpg",
            Width = 4000,
            Height = 3000,
            ResourceType = "image",
        };

        var mock = new Mock<ICloudinaryService> { DefaultValue = DefaultValue.Empty };
        mock.Setup(c => c.UploadPhotoAsync(
            It.IsAny<IFormFile>(), It.IsAny<string>(), It.IsAny<string?>())).ReturnsAsync(upload);
        mock.Setup(c => c.UploadVideoAsync(
            It.IsAny<IFormFile>(), It.IsAny<string>(), It.IsAny<string?>())).ReturnsAsync(upload);
        mock.Setup(c => c.UploadCvAsync(It.IsAny<IFormFile>())).ReturnsAsync(upload);
        mock.Setup(c => c.UploadProfileImageAsync(It.IsAny<IFormFile>())).ReturnsAsync(upload);
        mock.Setup(c => c.UploadCoverImageAsync(It.IsAny<IFormFile>())).ReturnsAsync(upload);
        mock.Setup(c => c.DeleteMediaAsync(It.IsAny<string>(), It.IsAny<bool>())).ReturnsAsync(true);
        mock.Setup(c => c.GetDimensionsAsync(It.IsAny<string>(), It.IsAny<bool>()))
            .ReturnsAsync(new MediaDimensions { Width = 4000, Height = 3000 });
        return mock.Object;
    }

    /// <summary>
    /// The migrations are written for Postgres and cannot run on SQLite, so the
    /// startup migration builds the schema from the model instead.
    /// </summary>
    private sealed class CreateSchemaInstead(ICurrentDbContext current) : IMigrator
    {
        public void Migrate(string? targetMigration = null) =>
            current.Context.Database.EnsureCreated();

        public Task MigrateAsync(
            string? targetMigration = null, CancellationToken cancellationToken = default) =>
            current.Context.Database.EnsureCreatedAsync(cancellationToken);

        public string GenerateScript(
            string? fromMigration = null,
            string? toMigration = null,
            MigrationsSqlGenerationOptions options = MigrationsSqlGenerationOptions.Default) =>
            throw new NotSupportedException();

        public bool HasPendingModelChanges() => false;
    }

    private sealed class RecordRoutes(HashSet<string> reached) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, following) =>
            {
                await following();

                if (context.GetEndpoint() is RouteEndpoint endpoint)
                    reached.Add($"{context.Request.Method} {endpoint.RoutePattern.RawText}");
            });

            next(app);
        };
    }
}
