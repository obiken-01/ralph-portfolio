using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Ralphy.Api.Filters;
using Ralphy.Api.Helpers;
using Ralphy.Application.Common;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Tournaments.Auth;

[ApiController]
[Route("api/tournaments/auth")]
[ValidateDto]
public class TournamentAuthController : ControllerBase
{
    [HttpPost("login")]
    public async Task<IActionResult> Login(
        [FromBody] SignInRequest request, SignIn signIn, CancellationToken ct) =>
        Ok(ApiResponse<OrganizerSession>.Ok(await signIn.HandleAsync(request, ct), "Signed in"));

    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(
        [FromBody] SessionTokenRequest request, RefreshSession refresh, CancellationToken ct) =>
        Ok(ApiResponse<OrganizerSession>.Ok(await refresh.HandleAsync(request, ct), "Session renewed"));

    [HttpPost("revoke")]
    public async Task<IActionResult> Revoke(
        [FromBody] SessionTokenRequest request, EndSession end, CancellationToken ct)
    {
        await end.HandleAsync(request, ct);
        return Ok(ApiResponse.OkMessage("Signed out"));
    }

    [Authorize(Policy = "Organizer")]
    [HttpGet("me")]
    public async Task<IActionResult> Me([FromServices] AppDbContext db, CancellationToken ct)
    {
        var id = User.GetOrganizerId();
        var organizer = await db.TournamentOrganizers.FirstOrDefaultAsync(o => o.Id == id, ct)
            ?? throw new UnauthorizedAccessException("Account not found");
        return Ok(ApiResponse<OrganizerView>.Ok(organizer.ToView()));
    }

    [Authorize(Policy = "Organizer")]
    [HttpPut("password")]
    public async Task<IActionResult> Password(
        [FromBody] ChangePasswordRequest request, ChangePassword change, CancellationToken ct)
    {
        await change.HandleAsync(User.GetOrganizerId(), request, ct);
        return Ok(ApiResponse.OkMessage("Password changed. Sign in again."));
    }
}
