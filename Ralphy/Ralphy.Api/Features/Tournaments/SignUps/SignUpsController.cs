using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Api.Filters;
using Ralphy.Api.Helpers;
using Ralphy.Application.Common;

namespace Ralphy.Api.Features.Tournaments.SignUps;

/// <summary>Online sign-up: the public form and its status link, and the organizer's side.</summary>
[ApiController]
[Route("api/tournaments")]
[Authorize(Policy = "Organizer")]
[ValidateDto]
public class SignUpsController : ControllerBase
{
    public const string RateLimit = "sign-ups";

    private IActionResult Division(DivisionView division, string message) =>
        Ok(ApiResponse<DivisionView>.Ok(division, message));

    [HttpGet("public/{slug}/sign-up")]
    [AllowAnonymous]
    public async Task<IActionResult> GetPage(string slug, GetSignUpPage get, CancellationToken ct) =>
        Ok(ApiResponse<SignUpPage>.Ok(await get.HandleAsync(slug, ct)));

    [HttpPost("public/{slug}/divisions/{id:int}/sign-ups")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimit)]
    public async Task<IActionResult> Send(
        string slug, int id, [FromBody] SendSignUpRequest request, SendSignUp send, CancellationToken ct) =>
        Ok(ApiResponse<SignUpSent>.Created(await send.HandleAsync(slug, id, request, ct), "Sign-up sent"));

    [HttpGet("public/sign-ups/{code}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetStatus(string code, GetSignUpStatus get, CancellationToken ct) =>
        Ok(ApiResponse<SignUpStatusView>.Ok(await get.HandleAsync(code, ct)));

    [HttpPut("divisions/{id:int}/sign-up")]
    public async Task<IActionResult> SaveSettings(
        int id, [FromBody] SignUpSettingsRequest request, SaveSignUpSettings save, CancellationToken ct) =>
        Division(await save.HandleAsync(id, User.GetOrganizerId(), request, ct), "Sign-up saved");

    [HttpPost("sign-ups/{id:int}/approve")]
    public async Task<IActionResult> Approve(
        int id, [FromQuery] bool force, ApproveSignUp approve, CancellationToken ct) =>
        Division(await approve.HandleAsync(id, User.GetOrganizerId(), force, ct), "Approved");

    [HttpPost("sign-ups/{id:int}/decline")]
    public async Task<IActionResult> Decline(int id, DeclineSignUp decline, CancellationToken ct) =>
        Division(await decline.HandleAsync(id, User.GetOrganizerId(), ct), "Declined");
}
