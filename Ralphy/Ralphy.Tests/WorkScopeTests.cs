using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Ralphy.Domain.Constants;
using Ralphy.Domain.Enums;
using Ralphy.Infrastructure.Services;
using System.Security.Claims;
using Xunit;

namespace Ralphy.Tests;

/// <summary>
/// The rule behind a token's scopes, on its own. WorkAccountTests has the tokens
/// themselves, through the real API.
/// </summary>
public class WorkScopeTests
{
    private static async Task<bool> AllowsAsync(string requiredScope, params string[] granted)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, "1"),
            new(AppClaimTypes.UserType, nameof(UserType.Work)),
        };
        claims.AddRange(granted.Select(s => new Claim(AppClaimTypes.Scope, s)));

        var requirement = new WorkScopeRequirement(requiredScope);
        var context = new AuthorizationHandlerContext(
            new[] { requirement },
            new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")),
            resource: null);

        await new WorkScopeHandler().HandleAsync(context);
        return context.HasSucceeded;
    }

    [Fact]
    public async Task A_read_only_token_cannot_write()
    {
        (await AllowsAsync("tasks:write", "tasks:read")).Should().BeFalse();
        (await AllowsAsync("tasks:read", "tasks:read")).Should().BeTrue();
    }

    [Fact]
    public async Task A_read_write_token_can_do_both()
    {
        (await AllowsAsync("tasks:read", "tasks:read", "tasks:write"))
            .Should().BeTrue();
        (await AllowsAsync("tasks:write", "tasks:read", "tasks:write"))
            .Should().BeTrue();
    }

    [Fact]
    public async Task A_browser_session_is_unrestricted()
    {
        // A login JWT carries no scope claims. The holder can already do anything
        // the UI offers, so an empty scope set means "not a PAT", not "no rights".
        (await AllowsAsync("tasks:write")).Should().BeTrue();
        (await AllowsAsync("tasks:read")).Should().BeTrue();
    }
}
