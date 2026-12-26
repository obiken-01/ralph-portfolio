using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Ralphy.Api.Helpers;
using Ralphy.Application.Common;

namespace Ralphy.Api.Features.Work.Accomplishments;

/// <summary>What the caller did. There is no parameter for whose report to read, and there should never be one.</summary>
[ApiController]
[Route("api/work/accomplishments")]
[Authorize(Policy = "WorkRead")]
[EnableRateLimiting("work-api")]
public class AccomplishmentsController : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(
        [FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] string? tz,
        GetAccomplishments get, CancellationToken ct) =>
        Ok(ApiResponse<AccomplishmentReport>.Ok(await get.HandleAsync(User.GetWorkUserId(), from, to, tz, ct)));
}
