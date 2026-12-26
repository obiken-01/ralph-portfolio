using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ralphy.Api.Features.Tournaments.Rules;
using Ralphy.Api.Features.Tournaments.Shared;
using Ralphy.Api.Filters;
using Ralphy.Api.Helpers;
using Ralphy.Api.Common;
using Ralphy.Api.Data;

namespace Ralphy.Api.Features.Tournaments.Setup;

/// <summary>An organizer's own tournaments and the divisions in them.</summary>
[ApiController]
[Route("api/tournaments")]
[Authorize(Policy = "Organizer")]
[ValidateDto]
public class TournamentsController : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(ListTournaments list, CancellationToken ct) =>
        Ok(ApiResponse<List<TournamentView>>.Ok(await list.HandleAsync(User.GetOrganizerId(), ct)));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, [FromServices] AppDbContext db, CancellationToken ct) =>
        Ok(ApiResponse<TournamentView>.Ok(
            (await db.OwnedTournamentAsync(id, User.GetOrganizerId(), ct)).ToView()));

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] SaveTournamentRequest request, CreateTournament create, CancellationToken ct) =>
        Ok(ApiResponse<TournamentView>.Created(
            await create.HandleAsync(User.GetOrganizerId(), request, ct), "Tournament created"));

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(
        int id, [FromBody] SaveTournamentRequest request, UpdateTournament update, CancellationToken ct) =>
        Ok(ApiResponse<TournamentView>.Ok(
            await update.HandleAsync(id, User.GetOrganizerId(), request, ct), "Tournament saved"));

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(
        int id, [FromQuery] bool force, DeleteTournament delete, CancellationToken ct)
    {
        await delete.HandleAsync(id, User.GetOrganizerId(), force, ct);
        return Ok(ApiResponse.OkMessage("Tournament deleted"));
    }

    /// <summary>Asks first while matches have no result.</summary>
    [HttpPost("{id:int}/finish")]
    public async Task<IActionResult> Finish(
        int id, [FromQuery] bool force, FinishTournament finish, CancellationToken ct) =>
        Ok(ApiResponse<TournamentView>.Ok(
            await finish.HandleAsync(id, User.GetOrganizerId(), force, ct), "Tournament finished"));

    [HttpDelete("{id:int}/finish")]
    public async Task<IActionResult> Reopen(int id, ReopenTournament reopen, CancellationToken ct) =>
        Ok(ApiResponse<TournamentView>.Ok(
            await reopen.HandleAsync(id, User.GetOrganizerId(), ct), "Tournament reopened"));

    /// <summary>The choices for a division's scoring. The first of each sport is its default.</summary>
    [HttpGet("scoring-rules")]
    public IActionResult GetScoringRules() =>
        Ok(ApiResponse<List<ScoringView>>.Ok(ScoringRules.All.Select(r => r.ToView()).ToList()));

    [HttpPost("{id:int}/divisions")]
    public async Task<IActionResult> CreateDivision(
        int id, [FromBody] SaveDivisionRequest request, CreateDivision create, CancellationToken ct) =>
        Ok(ApiResponse<DivisionView>.Created(
            await create.HandleAsync(id, User.GetOrganizerId(), request, ct), "Division created"));

    [HttpGet("divisions/{id:int}")]
    public async Task<IActionResult> GetDivision(int id, [FromServices] AppDbContext db, CancellationToken ct) =>
        Ok(ApiResponse<DivisionView>.Ok(
            (await db.OwnedDivisionAsync(id, User.GetOrganizerId(), ct)).ToView()));

    [HttpPut("divisions/{id:int}")]
    public async Task<IActionResult> UpdateDivision(
        int id, [FromBody] SaveDivisionRequest request, UpdateDivision update, CancellationToken ct) =>
        Ok(ApiResponse<DivisionView>.Ok(
            await update.HandleAsync(id, User.GetOrganizerId(), request, ct), "Division saved"));

    [HttpDelete("divisions/{id:int}")]
    public async Task<IActionResult> DeleteDivision(
        int id, [FromQuery] bool force, DeleteDivision delete, CancellationToken ct)
    {
        await delete.HandleAsync(id, User.GetOrganizerId(), force, ct);
        return Ok(ApiResponse.OkMessage("Division deleted"));
    }
}
