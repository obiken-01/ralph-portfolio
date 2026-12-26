using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Ralphy.Api.Filters;
using Ralphy.Api.Helpers;
using Ralphy.Application.Common;

namespace Ralphy.Api.Features.Work.TimeLogs;

[ApiController]
[Route("api/work/logs")]
// Deprecated alias from before the Work module. Remove it once nothing calls it.
[Route("api/timekeeping/logs")]
[Authorize(Policy = "WorkRead")]
[EnableRateLimiting("work-api")]
[ValidateDto]
public class TimeLogsController(ILogger<TimeLogsController> logger) : ControllerBase
{
    private int UserId => User.GetWorkUserId();

    [HttpGet]
    public async Task<IActionResult> Query(
        [FromQuery] TimeLogQuery query, ListTimeLogs list, CancellationToken ct) =>
        Ok(ApiResponse<PagedResult<TimeLogView>>.Ok(await list.HandleAsync(UserId, query, ct)));

    [HttpGet("export")]
    public async Task<IActionResult> Export(
        [FromQuery] TimeLogQuery query, ExportTimeLogs export, CancellationToken ct)
    {
        var from = query.From?.ToString("yyyy-MM-dd") ?? "all";
        var to = query.To?.ToString("yyyy-MM-dd") ?? "all";
        return File(await export.HandleAsync(UserId, query, ct), "text/csv", $"timelogs-{from}-{to}.csv");
    }

    [Authorize(Policy = "WorkWrite")]
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateTimeLogRequest request, CreateTimeLog create, CancellationToken ct)
    {
        var log = await create.HandleAsync(UserId, request, ct);
        logger.LogInformation("Time log created: {Id}", log.Id);
        return Ok(ApiResponse<TimeLogView>.Ok(log, "Time log created successfully"));
    }

    [Authorize(Policy = "WorkWrite")]
    [HttpPut("{id}")]
    public async Task<IActionResult> Update(
        int id, [FromBody] UpdateTimeLogRequest request, UpdateTimeLog update, CancellationToken ct)
    {
        var log = await update.HandleAsync(UserId, id, request, ct);
        logger.LogInformation("Time log updated: {Id}", id);
        return Ok(ApiResponse<TimeLogView>.Ok(log, "Time log updated successfully"));
    }

    [Authorize(Policy = "WorkWrite")]
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id, DeleteTimeLog delete, CancellationToken ct)
    {
        await delete.HandleAsync(UserId, id, ct);
        logger.LogInformation("Time log deleted: {Id}", id);
        return Ok(ApiResponse.OkMessage("Time log deleted successfully"));
    }
}
