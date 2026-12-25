using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ralphy.Api.Features.Tournaments.Results;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Api.Filters;
using Ralphy.Api.Helpers;
using Ralphy.Application.Common;

namespace Ralphy.Api.Features.Tournaments.Scoring;

/// <summary>Keeping score rally by rally. A scorer needs only the link, not an account.</summary>
[ApiController]
[Route("api/tournaments")]
[Authorize(Policy = "Organizer")]
[ValidateDto]
public class ScoringController : ControllerBase
{
    [HttpPost("matches/{id:int}/scorer")]
    public async Task<IActionResult> GetLink(
        int id, GetScorerLink get, CancellationToken ct, [FromQuery] int line = 0) =>
        Ok(ApiResponse<ScorerLink>.Ok(await get.HandleAsync(id, line, User.GetOrganizerId(), ct)));

    [HttpDelete("matches/{id:int}/scorer")]
    public async Task<IActionResult> RemoveLink(
        int id, RemoveScorerLink remove, CancellationToken ct, [FromQuery] int line = 0) =>
        Ok(ApiResponse<DivisionView>.Ok(
            await remove.HandleAsync(id, line, User.GetOrganizerId(), ct), "Scoring link removed"));

    [HttpGet("public/scoresheets/{code}")]
    [AllowAnonymous]
    public async Task<IActionResult> Get(string code, GetScoresheet get, CancellationToken ct) =>
        Ok(ApiResponse<ScoresheetView>.Ok(await get.HandleAsync(code, ct)));

    [HttpPut("public/scoresheets/{code}")]
    [AllowAnonymous]
    public async Task<IActionResult> Save(
        string code, [FromBody] SaveScoresheetRequest request, SaveScoresheet save, CancellationToken ct) =>
        Ok(ApiResponse<ScoresheetSaved>.Ok(await save.HandleAsync(code, request, ct), "Saved"));

    [HttpPost("public/scoresheets/{code}/finish")]
    [AllowAnonymous]
    public async Task<IActionResult> Finish(
        string code, [FromBody] ResultRequest request, FinishMatch finish, CancellationToken ct) =>
        Ok(ApiResponse<ScoresheetView>.Ok(await finish.HandleAsync(code, request, ct), "Result saved"));
}
