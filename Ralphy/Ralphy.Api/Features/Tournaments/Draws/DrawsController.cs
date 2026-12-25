using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Api.Filters;
using Ralphy.Api.Helpers;
using Ralphy.Application.Common;

namespace Ralphy.Api.Features.Tournaments.Draws;

[ApiController]
[Route("api/tournaments/divisions/{id:int}")]
[Authorize(Policy = "Organizer")]
[ValidateDto]
public class DrawsController : ControllerBase
{
    private IActionResult Division(DivisionView division, string message) =>
        Ok(ApiResponse<DivisionView>.Ok(division, message));

    [HttpPost("draw")]
    public async Task<IActionResult> Make(
        int id, [FromQuery] bool force, MakeDraw make, CancellationToken ct) =>
        Division(await make.HandleAsync(id, User.GetOrganizerId(), force, ct), "Draw made");

    [HttpDelete("draw")]
    public async Task<IActionResult> Remove(
        int id, [FromQuery] bool force, RemoveDraw remove, CancellationToken ct) =>
        Division(await remove.HandleAsync(id, User.GetOrganizerId(), force, ct), "Draw removed");

    [HttpPost("draw/swap")]
    public async Task<IActionResult> Swap(
        int id, [FromBody] SwapPlacesRequest request, SwapPlaces swap, CancellationToken ct) =>
        Division(await swap.HandleAsync(id, User.GetOrganizerId(), request, ct), "Places swapped");

    [HttpPost("draw/publish")]
    public async Task<IActionResult> Publish(int id, PublishDraw publish, CancellationToken ct) =>
        Division(await publish.HandleAsync(id, User.GetOrganizerId(), ct), "Draw published");

    [HttpPut("lots")]
    public async Task<IActionResult> SetLots(
        int id, [FromBody] SetLotsRequest request, SetLots set, CancellationToken ct) =>
        Division(await set.HandleAsync(id, User.GetOrganizerId(), request, ct), "Order saved");
}
