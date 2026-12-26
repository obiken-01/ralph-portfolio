using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ralphy.Api.Features.Work.Accounts;
using Ralphy.Api.Helpers;
using Ralphy.Application.Common;

namespace Ralphy.Api.Features.Work.Auth;

[ApiController]
[Route("api/work/auth")]
// Deprecated alias from before the Work module. Remove it once nothing calls it.
[Route("api/timekeeping/auth")]
public class WorkAuthController(ILogger<WorkAuthController> logger) : ControllerBase
{
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] SignInRequest request, SignIn signIn, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(request.Email) || string.IsNullOrEmpty(request.Password))
            return BadRequest(ApiResponse<object>.Fail(400, "Email and password are required"));

        var session = await signIn.HandleAsync(request, ct);
        logger.LogInformation("Work user logged in: {PublicId}", session.User.PublicId);
        return Ok(ApiResponse<WorkSession>.Ok(session, "Login successful"));
    }

    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(
        [FromBody] SessionRequest request, RefreshSession refresh, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(request.RefreshToken))
            return BadRequest(ApiResponse<object>.Fail(400, "Refresh token is required"));

        return Ok(ApiResponse<WorkSession>.Ok(await refresh.HandleAsync(request, ct), "Token refreshed"));
    }

    [HttpPost("revoke")]
    public async Task<IActionResult> Revoke([FromBody] SessionRequest request, EndSession end, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(request.RefreshToken))
            return BadRequest(ApiResponse<object>.Fail(400, "Refresh token is required"));

        await end.HandleAsync(request, ct);
        return Ok(ApiResponse.OkMessage("Token revoked successfully"));
    }

    [Authorize(Policy = "WorkUser")]
    [HttpGet("me")]
    public async Task<IActionResult> Me(GetMe get, CancellationToken ct) =>
        Ok(ApiResponse<AccountView>.Ok(await get.HandleAsync(User.GetWorkUserId(), ct)));
}
