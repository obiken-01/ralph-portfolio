using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Api.Filters;
using Ralphy.Api.Helpers;
using Ralphy.Application.Common;

namespace Ralphy.Api.Features.Tournaments.Entries;

/// <summary>
/// Players, pairs and teams. Every action answers with the whole division, because
/// one change can move several things on the organizer's screen.
/// </summary>
[ApiController]
[Route("api/tournaments")]
[Authorize(Policy = "Organizer")]
[ValidateDto]
public class EntriesController : ControllerBase
{
    private IActionResult Division(DivisionView division, string message) =>
        Ok(ApiResponse<DivisionView>.Ok(division, message));

    [HttpPost("divisions/{id:int}/entries")]
    public async Task<IActionResult> Add(
        int id, [FromBody] AddEntriesRequest request, AddEntries add, CancellationToken ct) =>
        Division(await add.HandleAsync(id, User.GetOrganizerId(), request, ct), "Added");

    [HttpPut("entries/{id:int}")]
    public async Task<IActionResult> Update(
        int id, [FromBody] UpdateEntryRequest request, UpdateEntry update, CancellationToken ct) =>
        Division(await update.HandleAsync(id, User.GetOrganizerId(), request, ct), "Entry saved");

    [HttpDelete("entries/{id:int}")]
    public async Task<IActionResult> Remove(int id, RemoveEntry remove, CancellationToken ct) =>
        Division(await remove.HandleAsync(id, User.GetOrganizerId(), ct), "Entry removed");

    [HttpPost("entries/{id:int}/players")]
    public async Task<IActionResult> AddMember(
        int id, [FromBody] PlayerRequest request, AddTeamMember add, CancellationToken ct) =>
        Division(await add.HandleAsync(id, User.GetOrganizerId(), request, ct), "Member added");

    [HttpPost("entries/{id:int}/players/{playerId:int}")]
    public async Task<IActionResult> JoinTeam(int id, int playerId, JoinTeam join, CancellationToken ct) =>
        Division(await join.HandleAsync(id, playerId, User.GetOrganizerId(), ct), "Member added");

    [HttpPost("divisions/{id:int}/teams")]
    public async Task<IActionResult> FormTeam(
        int id, [FromBody] FormTeamRequest request, FormTeam form, CancellationToken ct) =>
        Division(await form.HandleAsync(id, User.GetOrganizerId(), request, ct), "Team made");

    [HttpPut("players/{id:int}")]
    public async Task<IActionResult> UpdatePlayer(
        int id, [FromBody] PlayerRequest request, UpdatePlayer update, CancellationToken ct) =>
        Division(await update.HandleAsync(id, User.GetOrganizerId(), request, ct), "Player saved");

    [HttpDelete("players/{id:int}")]
    public async Task<IActionResult> RemovePlayer(int id, RemovePlayer remove, CancellationToken ct) =>
        Division(await remove.HandleAsync(id, User.GetOrganizerId(), ct), "Player removed");

    [HttpPost("divisions/{id:int}/pairs/random")]
    public async Task<IActionResult> DrawPairs(int id, DrawPairs draw, CancellationToken ct) =>
        Division(await draw.HandleAsync(id, User.GetOrganizerId(), ct), "Pairs drawn");

    [HttpPost("divisions/{id:int}/pairs")]
    public async Task<IActionResult> MakePair(
        int id, [FromBody] TwoPlayersRequest request, MakePair make, CancellationToken ct) =>
        Division(await make.HandleAsync(id, User.GetOrganizerId(), request, ct), "Pair made");

    [HttpPost("divisions/{id:int}/pairs/swap")]
    public async Task<IActionResult> SwapPartners(
        int id, [FromBody] TwoPlayersRequest request, SwapPartners swap, CancellationToken ct) =>
        Division(await swap.HandleAsync(id, User.GetOrganizerId(), request, ct), "Partners swapped");
}
