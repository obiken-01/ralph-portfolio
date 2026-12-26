using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Ralphy.Api.Portfolio.Controllers;
using Ralphy.Api.Portfolio.DTOs.Auth;
using Ralphy.Api.Portfolio.Repositories;
using Ralphy.Api.Portfolio.Services;
using Ralphy.Api.Entities;
using Ralphy.Api.Entities.Enums;
using Ralphy.Api.Services;
using System.Reflection;
using Xunit;

namespace Ralphy.Tests;

/// <summary>
/// Guards who can reach the portfolio's admin side: which tokens it accepts, and
/// who can be given an account that mints one.
/// </summary>
public class AdminSurfaceTests
{
    private static readonly RegisterRequestDto Request = new()
    {
        Username = "newcomer",
        Email = "newcomer@example.com",
        Password = "Str0ng!pass",
        ConfirmPassword = "Str0ng!pass",
    };

    private static AuthService Auth(TestDb db)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:SecretKey"] = new string('k', 32),
                ["Jwt:Issuer"] = "tests",
                ["Jwt:Audience"] = "tests",
            })
            .Build();

        return new AuthService(
            ServiceFactory.UnitOfWork(db),
            new TokenService(configuration),
            new PasswordService(),
            ServiceFactory.Mapper);
    }

    [Fact]
    public async Task Registration_is_closed_once_an_account_exists()
    {
        using var db = new TestDb();
        var before = await db.Context.Users.CountAsync();

        await Auth(db).Invoking(a => a.RegisterAsync(Request))
            .Should().ThrowAsync<UnauthorizedAccessException>();

        (await db.Context.Users.CountAsync()).Should().Be(before);
    }

    [Fact]
    public async Task The_first_account_can_still_be_created_on_an_empty_database()
    {
        using var db = new TestDb();
        await db.Context.Posts.ExecuteDeleteAsync();
        await db.Context.Users.ExecuteDeleteAsync();
        db.SimulateNewRequest();

        var result = await Auth(db).RegisterAsync(Request);

        result.AccessToken.Should().NotBeNullOrEmpty();
        (await db.Context.Users.CountAsync()).Should().Be(1);
    }

    [Theory]
    [InlineData(UserType.Ralphy, true)]
    [InlineData(UserType.Work, false)]
    public async Task Only_an_admin_refresh_token_renews_an_admin_session(
        UserType owner, bool accepted)
    {
        using var db = new TestDb();
        db.Context.RefreshTokens.Add(new RefreshToken
        {
            Token = "stored",
            UserId = TestDb.OwnerId,
            UserType = owner,
            ExpiresAt = DateTime.UtcNow.AddDays(1),
        });
        await db.Context.SaveChangesAsync();
        db.SimulateNewRequest();

        var refresh = () => Auth(db).RefreshTokenAsync(new() { RefreshToken = "stored" });

        if (accepted)
            (await refresh()).User.Email.Should().Be("ralph@example.com");
        else
            await refresh.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public void Portfolio_endpoints_only_accept_an_admin_token()
    {
        // A bare [Authorize] also admits a Work user's token, because both account
        // types are signed with the same key.
        var controllers = typeof(PostsController).Assembly.GetTypes()
            .Where(t => t.Namespace == typeof(PostsController).Namespace
                     && typeof(ControllerBase).IsAssignableFrom(t))
            .ToList();

        var policies = controllers
            .SelectMany(c => c.GetCustomAttributes<AuthorizeAttribute>()
                .Concat(c.GetMethods().SelectMany(m => m.GetCustomAttributes<AuthorizeAttribute>()))
                .Select(a => (Controller: c.Name, a.Policy)))
            .ToList();

        policies.Should().NotBeEmpty();
        policies.Should().OnlyContain(p => p.Policy == "RalphyAdmin");
    }
}
