using Microsoft.AspNetCore.Mvc;
using Ralphy.Application.Common;

namespace Ralphy.Api.Features.Tournaments.PublicPage;

[ApiController]
[Route("api/tournaments/public")]
public class PublicPageController : ControllerBase
{
    [HttpGet("{slug}")]
    public async Task<IActionResult> Get(string slug, GetPublicPage get, CancellationToken ct) =>
        Ok(ApiResponse<PublicTournament>.Ok(await get.HandleAsync(slug, ct)));
}
