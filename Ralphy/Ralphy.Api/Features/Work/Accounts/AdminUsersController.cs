using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ralphy.Application.Common;

namespace Ralphy.Api.Features.Work.Accounts;

/// <summary>For the owner of the portfolio, who manages the Work accounts from its admin pages.</summary>
[ApiController]
[Route("api/work/admin/users")]
// Deprecated alias from before the Work module. Remove it once nothing calls it.
[Route("api/timekeeping/admin/users")]
[Authorize(Policy = "RalphyAdmin")]
public class AdminUsersController(ILogger<AdminUsersController> logger) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(ListAccounts list, CancellationToken ct) =>
        Ok(ApiResponse<List<AccountView>>.Ok(await list.HandleAsync(ct)));

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateAccountRequest request, CreateAccount create, CancellationToken ct)
    {
        var account = await create.HandleAsync(request, ct);
        logger.LogInformation("Work user created: {PublicId}", account.PublicId);
        return Ok(ApiResponse<AccountView>.Ok(account, "User created successfully"));
    }

    [HttpPut("{publicId}")]
    public async Task<IActionResult> Update(
        Guid publicId, [FromBody] UpdateAccountRequest request, UpdateAccount update, CancellationToken ct)
    {
        var account = await update.HandleAsync(publicId, request, ct);
        logger.LogInformation("Work user updated: {PublicId}", publicId);
        return Ok(ApiResponse<AccountView>.Ok(account, "User updated successfully"));
    }

    [HttpPost("{publicId}/reset-password")]
    public async Task<IActionResult> ResetPassword(
        Guid publicId, [FromBody] ResetPasswordRequest request, ResetPassword reset, CancellationToken ct)
    {
        await reset.HandleAsync(publicId, request, ct);
        logger.LogInformation("Work user password reset: {PublicId}", publicId);
        return Ok(ApiResponse.OkMessage("Password reset successfully"));
    }

    [HttpPatch("{publicId}/activate")]
    public async Task<IActionResult> Activate(Guid publicId, SetAccountActive set, CancellationToken ct)
    {
        await set.HandleAsync(publicId, true, ct);
        logger.LogInformation("Work user activated: {PublicId}", publicId);
        return Ok(ApiResponse.OkMessage("User activated successfully"));
    }

    [HttpPatch("{publicId}/deactivate")]
    public async Task<IActionResult> Deactivate(Guid publicId, SetAccountActive set, CancellationToken ct)
    {
        await set.HandleAsync(publicId, false, ct);
        logger.LogInformation("Work user deactivated: {PublicId}", publicId);
        return Ok(ApiResponse.OkMessage("User deactivated successfully"));
    }

    [HttpDelete("{publicId}")]
    public async Task<IActionResult> Delete(Guid publicId, DeleteAccount delete, CancellationToken ct)
    {
        await delete.HandleAsync(publicId, ct);
        logger.LogInformation("Work user deleted: {PublicId}", publicId);
        return Ok(ApiResponse.OkMessage("User deleted successfully"));
    }
}
