using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ralphy.Api.Features.Tournaments.Auth;
using Ralphy.Api.Filters;
using Ralphy.Application.Common;

namespace Ralphy.Api.Features.Tournaments.Organizers;

/// <summary>
/// Who may run tournaments. Only the site owner adds them, from the portfolio's
/// admin pages; there is no public sign-up for organizers.
/// </summary>
[ApiController]
[Route("api/tournaments/admin/organizers")]
[Authorize(Policy = "RalphyAdmin")]
[ValidateDto]
public class TournamentOrganizersController : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(ListOrganizers list, CancellationToken ct) =>
        Ok(ApiResponse<List<OrganizerView>>.Ok(await list.HandleAsync(ct)));

    [HttpPost]
    public async Task<IActionResult> Add(
        [FromBody] AddOrganizerRequest request, AddOrganizer add, CancellationToken ct) =>
        Ok(ApiResponse<OrganizerView>.Created(await add.HandleAsync(request, ct), "Organizer added"));

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(
        int id, [FromBody] UpdateOrganizerRequest request, UpdateOrganizer update, CancellationToken ct) =>
        Ok(ApiResponse<OrganizerView>.Ok(await update.HandleAsync(id, request, ct), "Organizer updated"));
}
