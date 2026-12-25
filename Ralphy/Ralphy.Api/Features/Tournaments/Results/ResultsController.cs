using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Api.Filters;
using Ralphy.Api.Helpers;
using Ralphy.Application.Common;

namespace Ralphy.Api.Features.Tournaments.Results;

[ApiController]
[Route("api/tournaments/matches/{id:int}")]
[Authorize(Policy = "Organizer")]
[ValidateDto]
public class ResultsController : ControllerBase
{
    private IActionResult Division(DivisionView division, string message) =>
        Ok(ApiResponse<DivisionView>.Ok(division, message));

    [HttpPut("result")]
    public async Task<IActionResult> Save(
        int id, [FromBody] ResultRequest request, [FromQuery] bool force, SaveResult save, CancellationToken ct) =>
        Division(await save.HandleAsync(id, User.GetOrganizerId(), request, force, ct), "Result saved");

    [HttpDelete("result")]
    public async Task<IActionResult> Clear(
        int id, [FromQuery] bool force, ClearResult clear, CancellationToken ct) =>
        Division(await clear.HandleAsync(id, User.GetOrganizerId(), force, ct), "Result cleared");

    [HttpPut("lineups")]
    public async Task<IActionResult> SaveLineups(
        int id, [FromBody] SaveLineupsRequest request, SaveLineups save, CancellationToken ct) =>
        Division(await save.HandleAsync(id, User.GetOrganizerId(), request, ct), "Line-ups saved");

    [HttpPut("lines/{number:int}/result")]
    public async Task<IActionResult> SaveLine(
        int id, int number, [FromBody] ResultRequest request, [FromQuery] bool force,
        SaveLineResult save, CancellationToken ct) =>
        Division(await save.HandleAsync(id, number, User.GetOrganizerId(), request, force, ct), "Result saved");

    [HttpDelete("lines/{number:int}/result")]
    public async Task<IActionResult> ClearLine(
        int id, int number, [FromQuery] bool force, ClearLineResult clear, CancellationToken ct) =>
        Division(await clear.HandleAsync(id, number, User.GetOrganizerId(), force, ct), "Result cleared");
}
