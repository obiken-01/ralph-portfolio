using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Ralphy.Application.Common;

namespace Ralphy.Api.Features.Work.Accounts;

/// <summary>For the pickers in the Work site, where people choose each other.</summary>
[ApiController]
[Route("api/work/users")]
[Authorize(Policy = "WorkRead")]
[EnableRateLimiting("work-api")]
public class DirectoryController : ControllerBase
{
    [HttpGet("directory")]
    public async Task<IActionResult> GetDirectory(ListDirectory list, CancellationToken ct) =>
        Ok(ApiResponse<List<DirectoryEntry>>.Ok(await list.HandleAsync(ct)));
}
