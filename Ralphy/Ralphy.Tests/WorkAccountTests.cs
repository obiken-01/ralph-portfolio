using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Ralphy.Api.Entities;
using Ralphy.Api.Entities.Enums;
using System.Net;
using System.Text.Json;
using Xunit;

namespace Ralphy.Tests;

/// <summary>
/// Work accounts, sign-in and personal access tokens through the real API: who
/// gets in, for how long, and what stops working when an account is closed.
/// </summary>
public sealed class WorkAccountTests : IAsyncLifetime
{
    private const string Users = "/api/work/admin/users";
    private const string Auth = "/api/work/auth";
    private const string Tokens = "/api/work/tokens";

    private readonly WorkApi _api = new();
    private WorkPerson _admin = null!;
    private WorkPerson _olive = null!;

    public async Task InitializeAsync()
    {
        _admin = await _api.Admin();
        _olive = await _api.AddPerson("olive");
    }

    public Task DisposeAsync()
    {
        _api.Dispose();
        return Task.CompletedTask;
    }

    // ── accounts ─────────────────────────────────────────────────────

    [Fact]
    public async Task An_account_can_be_renamed_but_not_to_a_name_or_email_in_use()
    {
        var ben = await _api.AddPerson("ben");

        // Case does not make it another address.
        foreach (var (username, email, message) in new[]
        {
            ("ben2", "OLIVE@example.com", "Email is already in use"),
            ("OLIVE", "ben2@example.com", "Username is already in use"),
        })
        {
            foreach (var refused in new[]
            {
                await _admin.Post(Users, new { username, email, password = WorkApi.Password }),
                await _admin.Put($"{Users}/{ben.PublicId}", new { username, email }),
            })
            {
                refused.Status.Should().Be(HttpStatusCode.BadRequest);
                refused.Message.Should().Be(message);
            }
        }

        var renamed = await _admin.Put($"{Users}/{ben.PublicId}", new { username = "Ben", email = "b@example.com" });
        renamed.Status.Should().Be(HttpStatusCode.OK, "your own name is not taken by you");
        Text(renamed.Data, "username").Should().Be("Ben");
        Text(renamed.Data, "email").Should().Be("b@example.com");

        (await _admin.Get(Users)).Data.EnumerateArray().Select(u => Text(u, "username"))
            .Should().BeEquivalentTo("Ben", "olive", "worker");
    }

    [Fact]
    public async Task A_new_password_replaces_the_old_one()
    {
        await _admin.Post($"{Users}/{_olive.PublicId}/reset-password", new { newPassword = "An0ther!pass" });

        (await SignIn("olive", WorkApi.Password)).Status.Should().Be(HttpStatusCode.Unauthorized);
        (await SignIn("olive", "An0ther!pass")).Status.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_deactivated_account_is_shut_out_everywhere_until_it_is_activated()
    {
        var refreshToken = Text((await SignIn("olive")).Data, "refreshToken");
        var script = _api.Holding(await CreateToken());

        await _admin.Patch($"{Users}/{_olive.PublicId}/deactivate", new { });

        foreach (var refused in new[]
        {
            await SignIn("olive"),
            await _api.Holding().Post($"{Auth}/refresh", new { refreshToken }),
        })
        {
            refused.Status.Should().Be(HttpStatusCode.Unauthorized);
            refused.Message.Should().Be("Account is deactivated");
        }
        (await script.Get("/api/work/tasks")).Status.Should().Be(HttpStatusCode.Unauthorized);
        (await Directory()).Should().Equal("worker");

        await _admin.Patch($"{Users}/{_olive.PublicId}/activate", new { });

        (await SignIn("olive")).Status.Should().Be(HttpStatusCode.OK);
        (await script.Get("/api/work/tasks")).Status.Should().Be(HttpStatusCode.OK);
        (await Directory()).Should().Equal("olive", "worker");
    }

    [Fact]
    public async Task A_deleted_account_is_gone_for_good()
    {
        var refreshToken = Text((await SignIn("olive")).Data, "refreshToken");
        var script = _api.Holding(await CreateToken());

        (await _admin.Delete($"{Users}/{_olive.PublicId}")).Status.Should().Be(HttpStatusCode.OK);

        (await SignIn("olive")).Message.Should().Be("Invalid email or password");
        (await _api.Holding().Post($"{Auth}/refresh", new { refreshToken })).Status.Should().Be(HttpStatusCode.Unauthorized);
        (await script.Get("/api/work/tasks")).Status.Should().Be(HttpStatusCode.Unauthorized);

        var me = await _olive.Get($"{Auth}/me");
        me.Status.Should().Be(HttpStatusCode.Unauthorized);
        me.Message.Should().Be("User not found");
    }

    [Fact]
    public async Task An_unknown_account_is_not_found()
    {
        var unknown = $"{Users}/{Guid.NewGuid()}";

        foreach (var answer in new[]
        {
            await _admin.Put(unknown, new { username = "x", email = "x@example.com" }),
            await _admin.Post($"{unknown}/reset-password", new { newPassword = "An0ther!pass" }),
            await _admin.Patch($"{unknown}/activate", new { }),
            await _admin.Patch($"{unknown}/deactivate", new { }),
            await _admin.Delete(unknown),
        })
        {
            answer.Status.Should().Be(HttpStatusCode.NotFound);
            answer.Message.Should().Be("User not found");
        }
    }

    [Fact]
    public async Task The_directory_gives_names_and_ids_and_nothing_else()
    {
        var olive = (await _olive.Get("/api/work/users/directory")).Data.EnumerateArray()
            .Single(u => Text(u, "displayName") == "olive");

        Text(olive, "publicId").Should().Be(_olive.PublicId);
        olive.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("publicId", "displayName", "isActive");
    }

    // ── signing in ───────────────────────────────────────────────────

    [Theory]
    [InlineData("/api/work/auth")]
    [InlineData("/api/timekeeping/auth")]
    public async Task Signing_in_gives_a_token_that_works(string address)
    {
        var session = (await _api.Holding().Post($"{address}/login",
            new { email = "OLIVE@example.com", password = WorkApi.Password })).Data;

        Text(session.GetProperty("user"), "username").Should().Be("olive");
        session.GetProperty("expiresAt").GetDateTime().ToUniversalTime()
            .Should().BeCloseTo(DateTime.UtcNow.AddMinutes(15), TimeSpan.FromMinutes(1));

        var me = await _api.Holding(Text(session, "accessToken")!).Get($"{address}/me");
        Text(me.Data, "publicId").Should().Be(_olive.PublicId);
        Text(me.Data, "email").Should().Be("olive@example.com");
    }

    /// <summary>Studio checks this token itself, in another repository, so what is in it can't change here alone.</summary>
    [Fact]
    public async Task The_token_says_what_Studio_reads_from_it()
    {
        var parts = Text((await SignIn("olive")).Data, "accessToken")!.Split('.');
        var header = Decode(parts[0]);
        var claims = Decode(parts[1]);

        Text(header, "alg").Should().Be("HS256");
        Text(claims, "user_type").Should().Be("Work");
        Text(claims, "unique_name").Should().Be("olive");
        Text(claims, "email").Should().Be("olive@example.com");
        int.Parse(Text(claims, "sub")!).Should().BePositive();
        Text(claims, "iss").Should().NotBeNullOrEmpty();
        Text(claims, "aud").Should().NotBeNullOrEmpty();

        static JsonElement Decode(string part) => JsonSerializer.Deserialize<JsonElement>(
            Convert.FromBase64String(part.Replace('-', '+').Replace('_', '/').PadRight((part.Length + 3) / 4 * 4, '=')));
    }

    [Fact]
    public async Task A_wrong_password_and_an_unknown_email_get_the_same_answer()
    {
        foreach (var refused in new[] { await SignIn("olive", "wrong"), await SignIn("nobody") })
        {
            refused.Status.Should().Be(HttpStatusCode.Unauthorized);
            refused.Message.Should().Be("Invalid email or password");
        }

        var empty = await _api.Holding().Post($"{Auth}/login", new { email = "", password = "" });
        empty.Status.Should().Be(HttpStatusCode.BadRequest);
        empty.Message.Should().Be("Email and password are required");
    }

    // ── staying signed in ────────────────────────────────────────────

    [Fact]
    public async Task A_refresh_token_works_once_and_hands_over_to_the_next()
    {
        var first = Text((await SignIn("olive")).Data, "refreshToken");

        var next = (await Refresh(first)).Data;
        (await _api.Holding(Text(next, "accessToken")!).Get($"{Auth}/me")).Status.Should().Be(HttpStatusCode.OK);
        Text(next.GetProperty("user"), "username").Should().Be("olive");

        var again = await Refresh(first);
        again.Status.Should().Be(HttpStatusCode.Unauthorized);
        again.Message.Should().Be("Refresh token is expired or revoked");
        (await Refresh(Text(next, "refreshToken"))).Status.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Signing_out_ends_the_session()
    {
        var token = Text((await SignIn("olive")).Data, "refreshToken");

        (await Revoke(token)).Message.Should().Be("Token revoked successfully");

        (await Refresh(token)).Status.Should().Be(HttpStatusCode.Unauthorized);
        (await Revoke(token)).Message.Should().Be("Refresh token is already revoked");
    }

    [Fact]
    public async Task A_refresh_token_that_is_expired_unknown_or_not_from_Work_is_refused()
    {
        await _api.Seed(async db =>
        {
            var userId = (await db.WorkUsers.SingleAsync(u => u.Username == "olive")).Id;
            db.RefreshTokens.AddRange(
                new RefreshToken { Token = "expired", UserId = userId, UserType = UserType.Work, ExpiresAt = DateTime.UtcNow.AddDays(-1) },
                new RefreshToken { Token = "portfolio", UserId = userId, UserType = UserType.Ralphy, ExpiresAt = DateTime.UtcNow.AddDays(1) });
        });

        foreach (var (token, message) in new[]
        {
            ("expired", "Refresh token is expired or revoked"),
            ("portfolio", "Invalid refresh token"),
            ("never issued", "Invalid refresh token"),
        })
        {
            var refused = await Refresh(token);
            refused.Status.Should().Be(HttpStatusCode.Unauthorized);
            refused.Message.Should().Be(message);
            (await Revoke(token)).Status.Should().Be(HttpStatusCode.Unauthorized);
        }

        (await Refresh("")).Message.Should().Be("Refresh token is required");
        (await Revoke("")).Message.Should().Be("Refresh token is required");
    }

    /// <summary>
    /// The offline app signs people out on a 401 and tries again on a 500. A broken
    /// database must not end a session that is fine.
    /// </summary>
    [Fact]
    public async Task A_fault_on_the_server_does_not_look_like_a_dead_session()
    {
        var token = Text((await SignIn("olive")).Data, "refreshToken");
        await _api.Seed(db => db.Database.ExecuteSqlRawAsync("DROP TABLE \"RefreshTokens\""));

        (await Refresh(token)).Status.Should().Be(HttpStatusCode.InternalServerError);
    }

    // ── personal access tokens ───────────────────────────────────────

    [Fact]
    public async Task A_new_token_is_shown_once_and_stored_only_as_a_hash()
    {
        var created = (await _olive.Post(Tokens, new { name = "  Claude  ", scopes = new[] { " TASKS:READ ", "tasks:read", "" } })).Data;

        var secret = Text(created, "token")!;
        secret.Should().StartWith("rpat_").And.HaveLength(48);
        Text(created, "prefix").Should().Be(secret[..9]);
        Text(created, "name").Should().Be("Claude");
        Scopes(created).Should().Equal("tasks:read");
        created.GetProperty("isActive").GetBoolean().Should().BeTrue();

        var listed = (await _olive.Get(Tokens)).Data.EnumerateArray().Single();
        listed.TryGetProperty("token", out _).Should().BeFalse();
        listed.ToString().Should().NotContain(secret);

        await _api.Seed(async db =>
        {
            var stored = await db.PersonalAccessTokens.SingleAsync();
            JsonSerializer.Serialize(new { stored.Name, stored.TokenHash, stored.Prefix, stored.Scopes })
                .Should().NotContain(secret);
        });
    }

    [Fact]
    public async Task A_token_can_do_what_its_scopes_say_and_nothing_more()
    {
        await _olive.Post("/api/work/tasks", new { title = "Olive's" });
        var ben = await _api.AddPerson("ben");

        var readOnly = _api.Holding(await CreateToken());
        (await readOnly.Get("/api/work/tasks")).Data.GetProperty("totalCount").GetInt32().Should().Be(1);
        (await readOnly.Post("/api/work/tasks", new { title = "No" })).Status.Should().Be(HttpStatusCode.Forbidden);

        var writer = _api.Holding(await CreateToken("tasks:read", "tasks:write"));
        (await writer.Post("/api/work/tasks", new { title = "Yes" })).Status.Should().Be(HttpStatusCode.OK);

        // Or a token could hand itself more than it was given.
        (await writer.Post(Tokens, new { name = "More" })).Status.Should().Be(HttpStatusCode.Unauthorized);

        var bens = _api.Holding(await CreateToken(ben));
        (await bens.Get("/api/work/tasks")).Data.GetProperty("totalCount").GetInt32()
            .Should().Be(0, "a token sees what its owner sees");

        (await _olive.Get(Tokens)).Data.EnumerateArray()
            .Should().OnlyContain(t => t.GetProperty("lastUsedAt").ValueKind == JsonValueKind.String);
    }

    [Fact]
    public async Task A_token_stops_working_when_it_is_revoked_or_expires()
    {
        var revoked = _api.Holding(await CreateToken());
        var id = (await _olive.Get(Tokens)).Data.EnumerateArray().Single().GetProperty("id").GetInt32();

        var ben = await _api.AddPerson("ben");
        (await ben.Delete($"{Tokens}/{id}")).Status.Should().Be(HttpStatusCode.NotFound);
        (await ben.Get(Tokens)).Data.EnumerateArray().Should().BeEmpty();
        (await revoked.Get("/api/work/tasks")).Status.Should().Be(HttpStatusCode.OK);

        (await _olive.Delete($"{Tokens}/{id}")).Message.Should().Be("Token revoked");
        (await revoked.Get("/api/work/tasks")).Status.Should().Be(HttpStatusCode.Unauthorized);
        (await _olive.Delete($"{Tokens}/{id}")).Message.Should().Be("That token is already revoked.");

        var expired = _api.Holding(await CreateToken());
        await _api.Seed(async db =>
            (await db.PersonalAccessTokens.SingleAsync(t => t.RevokedAt == null)).ExpiresAt = DateTime.UtcNow.AddMinutes(-1));
        (await expired.Get("/api/work/tasks")).Status.Should().Be(HttpStatusCode.Unauthorized);
        (await _api.Holding("rpat_made-up").Get("/api/work/tasks")).Status.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_token_request_that_makes_no_sense_says_why()
    {
        foreach (var (body, message) in new (object, string)[]
        {
            (new { name = " " }, "A token needs a name so you can tell them apart later."),
            (new { name = "A", scopes = Array.Empty<string>() }, "A token needs at least one scope."),
            (new { name = "A", scopes = new[] { "tasks:read", "tasks:destroy" } }, "Unknown scope(s): tasks:destroy"),
            (new { name = "A", expiresAt = DateTime.UtcNow.AddDays(-1) }, "The expiry date is already in the past."),
        })
        {
            var refused = await _olive.Post(Tokens, body);
            refused.Status.Should().Be(HttpStatusCode.BadRequest);
            refused.Message.Should().Be(message);
        }

        // Writing has to be asked for.
        Scopes((await _olive.Post(Tokens, new { name = "Plain" })).Data).Should().Equal("tasks:read");
    }

    // --- helpers ---

    private Task<Answer> SignIn(string username, string password = WorkApi.Password) =>
        _api.Holding().Post($"{Auth}/login", new { email = $"{username}@example.com", password });

    private Task<Answer> Refresh(string? refreshToken) => _api.Holding().Post($"{Auth}/refresh", new { refreshToken });

    private Task<Answer> Revoke(string? refreshToken) => _api.Holding().Post($"{Auth}/revoke", new { refreshToken });

    private Task<string> CreateToken(params string[] scopes) => CreateToken(_olive, scopes);

    private static async Task<string> CreateToken(WorkPerson person, params string[] scopes)
    {
        var created = await person.Post(Tokens, new { name = "Script", scopes = scopes.Length > 0 ? scopes : ["tasks:read"] });
        return Text(created.Data, "token")!;
    }

    /// <summary>Read by the account the test API starts with.</summary>
    private async Task<List<string?>> Directory()
    {
        var worker = Text((await SignIn("worker")).Data, "accessToken")!;
        return (await _api.Holding(worker).Get("/api/work/users/directory")).Data.EnumerateArray()
            .Select(u => Text(u, "displayName")).ToList();
    }

    private static List<string?> Scopes(JsonElement token) =>
        token.GetProperty("scopes").EnumerateArray().Select(s => s.GetString()).ToList();

    private static string? Text(JsonElement item, string property) => item.GetProperty(property).GetString();
}
