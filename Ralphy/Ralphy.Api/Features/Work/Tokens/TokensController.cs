using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Ralphy.Api.Helpers;
using Ralphy.Application.Common;

namespace Ralphy.Api.Features.Work.Tokens;

/// <summary>
/// Personal access tokens, for scripts and assistants. Only someone who signed in
/// gets here ("WorkSession"): if a token could, a read-only one could make itself a
/// token that writes.
/// </summary>
[ApiController]
[Route("api/work/tokens")]
[Authorize(Policy = "WorkSession")]
[EnableRateLimiting("work-api")]
public class TokensController(ILogger<TokensController> logger) : ControllerBase
{
    private int UserId => User.GetWorkUserId();

    [HttpGet]
    public async Task<IActionResult> GetAll(ListTokens list, CancellationToken ct) =>
        Ok(ApiResponse<List<TokenView>>.Ok(await list.HandleAsync(UserId, ct)));

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateTokenRequest request, CreateToken create, CancellationToken ct)
    {
        var token = await create.HandleAsync(UserId, request, ct);

        // Never log the token itself.
        logger.LogInformation("Personal access token issued: {Name} ({Prefix})", token.Name, token.Prefix);
        return Ok(ApiResponse<CreatedToken>.Created(token, "Token created. Copy it now — it cannot be shown again."));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Revoke(int id, RevokeToken revoke, CancellationToken ct)
    {
        await revoke.HandleAsync(UserId, id, ct);
        logger.LogInformation("Personal access token revoked: {Id}", id);
        return Ok(ApiResponse.OkMessage("Token revoked"));
    }
}
