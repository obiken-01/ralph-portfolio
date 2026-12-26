using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Moq;
using Ralphy.Api.Middleware;
using Ralphy.Domain.Exceptions;
using System.Text.Json;
using Xunit;

namespace Ralphy.Tests;

/// <summary>
/// An offline client has to tell "the network is unreachable" apart from "the
/// session is genuinely over". It does that from the refresh endpoint's status
/// code, so the two failure modes must never share one.
///
/// These check the middleware that picks the status code. The refresh endpoint
/// itself is in WorkAccountTests.
/// </summary>
public class OfflineAuthContractTests
{
    // ── the middleware that turns those into status codes ────────────

    private static async Task<(int Status, JsonElement Body)> Run(Exception thrown)
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        var middleware = new ExceptionMiddleware(
            _ => throw thrown,
            Mock.Of<Microsoft.Extensions.Logging.ILogger<ExceptionMiddleware>>());

        await middleware.InvokeAsync(context);

        context.Response.Body.Seek(0, SeekOrigin.Begin);
        var json = await new StreamReader(context.Response.Body).ReadToEndAsync();

        return (context.Response.StatusCode, JsonDocument.Parse(json).RootElement);
    }

    [Fact]
    public async Task A_dead_session_is_401()
    {
        var (status, _) = await Run(new UnauthorizedAccessException("Invalid refresh token"));
        status.Should().Be(401);
    }

    [Fact]
    public async Task An_unexpected_fault_is_500_not_401()
    {
        var (status, _) = await Run(new TimeoutException("connection pool exhausted"));

        // The distinction the whole offline auth story rests on.
        status.Should().Be(500);
    }

    [Fact]
    public async Task A_missing_record_is_404()
    {
        var (status, _) = await Run(new KeyNotFoundException("Work item not found"));

        // The outbox discards a 404 rather than retrying it forever, so this must
        // not fall through to the 500 arm.
        status.Should().Be(404);
    }

    [Fact]
    public async Task A_stale_edit_is_409_carrying_the_current_state()
    {
        var (status, body) = await Run(new ConflictException(
            "This task was changed since you last saw it.",
            new { Title = "server version" }));

        status.Should().Be(409);
        body.GetProperty("data").GetProperty("title").GetString()
            .Should().Be("server version");
    }

    [Fact]
    public async Task A_taken_identifier_is_409_not_500()
    {
        var (status, _) = await Run(new DuplicateKeyException(
            "duplicate", new InvalidOperationException()));

        // Reaching the middleware means the services could not resolve it as a
        // replay, so the GUID belongs to another account. A collision, not a
        // server error.
        status.Should().Be(409);
    }

    [Fact]
    public async Task A_conflict_without_a_payload_still_serialises()
    {
        var (status, body) = await Run(new ConflictException("no payload"));

        status.Should().Be(409);
        body.GetProperty("data").ValueKind.Should().Be(JsonValueKind.Null);
    }
}
