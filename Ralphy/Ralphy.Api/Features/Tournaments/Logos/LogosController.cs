using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ralphy.Api.Features.Tournaments.Setup;
using Ralphy.Api.Filters;
using Ralphy.Api.Helpers;
using Ralphy.Application.Common;

namespace Ralphy.Api.Features.Tournaments.Logos;

/// <summary>The logos of a tournament, its clubs and its teams. Only the organizer sets them.</summary>
[ApiController]
[Route("api/tournaments/{id:int}/logo")]
[Authorize(Policy = "Organizer")]
[ValidateDto]
public class LogosController(SaveLogo save) : ControllerBase
{
    [HttpPut]
    public async Task<IActionResult> Choose(int id, [FromBody] ChooseLogoRequest request, CancellationToken ct) =>
        Ok(ApiResponse<TournamentView>.Ok(
            await save.ChooseAsync(id, User.GetOrganizerId(), request, ct), "Logo saved"));

    [HttpPost("upload")]
    [RequestSizeLimit(SaveLogo.MaxBytes + 64 * 1024)]
    public async Task<IActionResult> Upload(
        int id, IFormFile file, [FromForm] string? name, CancellationToken ct) =>
        Ok(ApiResponse<TournamentView>.Ok(
            await save.UploadAsync(id, User.GetOrganizerId(), name, file, ct), "Logo saved"));
}
