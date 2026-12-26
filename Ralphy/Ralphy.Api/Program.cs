using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using Ralphy.Api.Features;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Api.Features.Tournaments.SignUps;
using Ralphy.Api.Common;
using Ralphy.Api.Portfolio;
using Ralphy.Api.Data;
using Ralphy.Api.Services;
using Serilog;
using Ralphy.Api.Entities.Enums;
using Ralphy.Api.Entities.Enums.Tournaments;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .WriteTo.Seq("http://seq:5341")
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((context, services, configuration) =>
        configuration
            .ReadFrom.Configuration(context.Configuration)
            .ReadFrom.Services(services)
            .Enrich.FromLogContext());

    // Allow large file uploads (100MB for videos)
    builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(options =>
    {
        options.MultipartBodyLengthLimit = 100 * 1024 * 1024;
    });

    builder.WebHost.ConfigureKestrel(options =>
    {
        options.Limits.MaxRequestBodySize = 100 * 1024 * 1024;
    });

    // CORS
    var allowedOrigins = builder.Configuration
        .GetSection("Cors:AllowedOrigins")
        .Get<string[]>() ?? Array.Empty<string>();

    Log.Information("CORS allowed origins: {Origins}",
    string.Join(", ", allowedOrigins));

    builder.Services.AddCors(options =>
    {
        options.AddPolicy("RalphyPolicy", policy =>
        {
            policy
                .WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        });
    });

    // Rate Limiting
    builder.Services.AddRateLimiter(options =>
    {
        options.AddFixedWindowLimiter("shopping-list", limiterOptions =>
        {
            limiterOptions.PermitLimit = 10;
            limiterOptions.Window = TimeSpan.FromHours(1);
            limiterOptions.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
            limiterOptions.QueueLimit = 0;
        });

        // The Work module is interactive — dragging cards across a board issues
        // a request per drop — so it gets far more headroom than the
        // shopping-list OCR endpoint.
        //
        // A token bucket rather than a fixed window, because of offline sync. A
        // device offline all morning flushes its outbox in a few seconds; under a
        // fixed window that burst lands wherever the window happens to be and can
        // exhaust it, and the client sees 429 in precisely the situation sync
        // exists to handle. The bucket absorbs 100 at once and refills steadily,
        // so a flush costs burst capacity that comes straight back rather than a
        // quota that does not.
        options.AddTokenBucketLimiter("work-api", limiterOptions =>
        {
            limiterOptions.TokenLimit = 100;
            limiterOptions.TokensPerPeriod = 20;
            limiterOptions.ReplenishmentPeriod = TimeSpan.FromSeconds(1);
            limiterOptions.AutoReplenishment = true;
            limiterOptions.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
            limiterOptions.QueueLimit = 0;
        });

        // The tournament sign-up form is open to anyone. Counted per visitor; generous,
        // because a mobile network can put many people behind one address. Railway's edge
        // sets X-Real-IP itself, so a caller can't choose it.
        options.AddPolicy(SignUpsController.RateLimit, context =>
            RateLimitPartition.GetFixedWindowLimiter(
                context.Request.Headers["X-Real-IP"].FirstOrDefault()
                    ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new() { PermitLimit = 30, Window = TimeSpan.FromMinutes(10) }));

        options.RejectionStatusCode = 429;

        options.OnRejected = async (context, cancellationToken) =>
        {
            context.HttpContext.Response.ContentType = "application/json";

            // Derived from the lease rather than hardcoded: this handler is shared
            // by every policy, and the old copy told Work clients the limit was
            // "10 per hour" because that is the shopping-list number.
            var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var window)
                ? $" Try again in {Math.Ceiling(window.TotalSeconds)} seconds."
                : string.Empty;

            await context.HttpContext.Response.WriteAsJsonAsync(
                ApiResponse<string>.Fail(429, $"Too many requests.{retryAfter}"),
                cancellationToken);
        };
    });

    builder.Services.AddControllers()
        .AddJsonOptions(options =>
        {
            // The Work module speaks enum NAMES on the wire — its DTOs emit
            // "Active" and "InProgress", so they have to be accepted back too.
            // Without this the API hands you a value it then refuses.
            //
            // Registered per type rather than globally on purpose: a blanket
            // JsonStringEnumConverter would also flip PostStatus, MediaType and
            // SkillCategory, which Ralphy.Web currently reads as integers.
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<ProjectStatus>());
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<ProjectRole>());
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<WorkItemStatus>());
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<WorkItemPriority>());

            // The tournament endpoints are all new, so all their enums are names.
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<Sport>());
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<DivisionType>());
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<DrawType>());
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<PairingMode>());
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<PlayerLevel>());
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<DrawStatus>());
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<MatchStage>());
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<MatchOutcome>());
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<Side>());
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<BattleTieBreak>());
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<SignUpKind>());
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<SignUpState>());
        })
        .ConfigureApiBehaviorOptions(options =>
        {
            options.InvalidModelStateResponseFactory = context =>
            {
                var errors = context.ModelState
                    .Where(e => e.Value?.Errors.Count > 0)
                    .SelectMany(entry => entry.Value!.Errors.Select(error =>
                        new ApiError(
                            // A body-binding failure keys off the JSON path —
                            // "$.duration" — which is not a field name the client
                            // can match against its form.
                            entry.Key.StartsWith("$.") ? entry.Key[2..] : entry.Key,
                            // A type mismatch has no ErrorMessage, only the
                            // exception behind it. Saying nothing at all is how
                            // this response became unactionable in the first place.
                            string.IsNullOrEmpty(error.ErrorMessage)
                                ? "The value could not be read."
                                : error.ErrorMessage)))
                    .ToList();

                // Same envelope as every other failure. This factory used to emit
                // a bare anonymous object with no `success`, so a client parsing
                // the standard shape fell through to a generic message on exactly
                // the requests that needed the detail most.
                return new BadRequestObjectResult(
                    ApiResponse<object>.Fail(400, "Validation failed", errors));
            };
        });

    builder.Services.AddEndpointsApiExplorer();

    builder.Services.AddSwaggerGen(c =>
    {
        c.SwaggerDoc("v1", new OpenApiInfo
        {
            Title = "Ralphy API",
            Version = "v1",
            Description = "Personal Travel Blog API for Ralphy"
        });

        c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
        {
            Name = "Authorization",
            Type = SecuritySchemeType.Http,
            Scheme = "Bearer",
            BearerFormat = "JWT",
            In = ParameterLocation.Header,
            Description = "Enter your JWT token. Example: eyJhbGci..."
        });

        c.AddSecurityRequirement(document => new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = []
        });
    });

    // Services: database, sign-in, outside services. Portfolio: features not in slices yet.
    builder.Services.AddServices(builder.Configuration);
    builder.Services.AddPortfolio();
    builder.Services.AddFeatures();

    var app = builder.Build();

    // Auto migrate on startup with retry logic
    using (var scope = app.Services.CreateScope())
    {
        var logger = scope.ServiceProvider
            .GetRequiredService<ILogger<Program>>();

        var retries = 5;
        var delay = TimeSpan.FromSeconds(5);

        for (int i = 1; i <= retries; i++)
        {
            try
            {
                logger.LogInformation(
                    "Attempting database migration (attempt {Attempt} of {MaxRetries})",
                    i, retries);

                var db = scope.ServiceProvider
                    .GetRequiredService<AppDbContext>();

                db.Database.Migrate();

                logger.LogInformation(
                    "Database migration completed successfully");
                break;
            }
            catch (Exception ex)
            {
                if (i == retries)
                {
                    logger.LogCritical(ex,
                        "Database migration failed after {MaxRetries} attempts. Shutting down.",
                        retries);
                    throw;
                }

                logger.LogWarning(ex,
                    "Database migration attempt {Attempt} failed. " +
                    "Retrying in {Delay} seconds...",
                    i, delay.TotalSeconds);

                Thread.Sleep(delay);
            }
        }
    }

    app.UseMiddleware<Ralphy.Api.Middleware.ExceptionMiddleware>();

    app.UseSerilogRequestLogging(options =>
    {
        options.MessageTemplate =
            "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000}ms";
    });

    if (app.Environment.IsDevelopment())
    {
        app.UseSwagger();
        app.UseSwaggerUI(c =>
        {
            c.SwaggerEndpoint("/swagger/v1/swagger.json", "Ralphy API v1");
            c.RoutePrefix = "swagger";
        });
    }

    if (app.Environment.IsDevelopment())
    {
        app.UseHttpsRedirection();
    }

    // Handle OPTIONS preflight requests explicitly
    app.Use(async (context, next) =>
    {
        if (context.Request.Method == "OPTIONS")
        {
            context.Response.Headers.Append("Access-Control-Allow-Origin",
                context.Request.Headers["Origin"].ToString());
            context.Response.Headers.Append("Access-Control-Allow-Methods",
                "GET, POST, PUT, DELETE, PATCH, OPTIONS");
            context.Response.Headers.Append("Access-Control-Allow-Headers",
                "Content-Type, Authorization, X-Api-Key");
            context.Response.Headers.Append("Access-Control-Allow-Credentials",
                "true");
            context.Response.Headers.Append("Cache-Control", "no-store, no-cache");
            context.Response.StatusCode = 200;
            await context.Response.CompleteAsync();
            return;
        }
        await next();
    });

    app.UseCors("RalphyPolicy");

    app.UseRateLimiter();
    app.UseAuthentication();
    app.UseAuthorization();
    app.MapControllers();

    Log.Information("Ralphy API is starting...");

    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application failed to start");
}
finally
{
    Log.CloseAndFlush();
}

// Named so the contract tests can host the real application.
public partial class Program { }
