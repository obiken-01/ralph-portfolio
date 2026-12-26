using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Ralphy.Api.Filters;
using Ralphy.Api.Helpers;
using Ralphy.Application.Common;

namespace Ralphy.Api.Features.Work.Tasks;

/// <summary>
/// "Task" everywhere a person reads it. Only the entity is called WorkItem,
/// because System.Threading.Tasks.Task already has the name.
/// </summary>
[ApiController]
[Route("api/work/tasks")]
[Authorize(Policy = "WorkRead")]
[EnableRateLimiting("work-api")]
[ValidateDto]
public class TasksController(ILogger<TasksController> logger) : ControllerBase
{
    private int UserId => User.GetWorkUserId();

    [HttpGet]
    public async Task<IActionResult> Query(
        [FromQuery] TaskQuery query, ListTasks list, CancellationToken ct) =>
        Ok(ApiResponse<PagedResult<TaskCard>>.Ok(await list.HandleAsync(UserId, query, ct)));

    [HttpGet("board")]
    public async Task<IActionResult> Board(
        [FromQuery] Guid? projectId, [FromQuery] string? assignee, GetBoard get, CancellationToken ct) =>
        Ok(ApiResponse<Board>.Ok(await get.HandleAsync(UserId, projectId, assignee, ct)));

    [HttpGet("export")]
    public async Task<IActionResult> Export(
        [FromQuery] TaskQuery query, ExportTasks export, CancellationToken ct) =>
        File(await export.HandleAsync(UserId, query, ct), "text/csv", $"work-items-{DateTime.UtcNow:yyyyMMdd}.csv");

    [HttpGet("{publicId:guid}")]
    public async Task<IActionResult> Get(Guid publicId, GetTask get, CancellationToken ct) =>
        Ok(ApiResponse<TaskDetail>.Ok(await get.HandleAsync(UserId, publicId, ct)));

    [Authorize(Policy = "WorkWrite")]
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateTaskRequest request, CreateTask create, CancellationToken ct)
    {
        var task = await create.HandleAsync(UserId, request, ct);
        logger.LogInformation("Work item created: {PublicId}", task.PublicId);
        return Ok(ApiResponse<TaskDetail>.Created(task, "Task created successfully"));
    }

    [Authorize(Policy = "WorkWrite")]
    [HttpPut("{publicId:guid}")]
    public async Task<IActionResult> Update(
        Guid publicId, [FromBody] UpdateTaskRequest request, UpdateTask update, CancellationToken ct)
    {
        var task = await update.HandleAsync(UserId, publicId, request, ct);
        logger.LogInformation("Work item updated: {PublicId}", publicId);
        return Ok(ApiResponse<TaskDetail>.Ok(task, "Task updated successfully"));
    }

    [Authorize(Policy = "WorkWrite")]
    [HttpPatch("{publicId:guid}/move")]
    public async Task<IActionResult> Move(
        Guid publicId, [FromBody] MoveTaskRequest request, MoveTask move, CancellationToken ct) =>
        Ok(ApiResponse<TaskCard>.Ok(await move.HandleAsync(UserId, publicId, request, ct), "Task moved"));

    [Authorize(Policy = "WorkWrite")]
    [HttpPatch("{publicId:guid}/status")]
    public async Task<IActionResult> SetStatus(
        Guid publicId, [FromBody] SetTaskStatusRequest request, SetTaskStatus set, CancellationToken ct) =>
        Ok(ApiResponse<TaskCard>.Ok(await set.HandleAsync(UserId, publicId, request, ct), "Status updated"));

    [Authorize(Policy = "WorkWrite")]
    [HttpPatch("{publicId:guid}/assignee")]
    public async Task<IActionResult> Assign(
        Guid publicId, [FromBody] AssignTaskRequest request, AssignTask assign, CancellationToken ct) =>
        Ok(ApiResponse<TaskCard>.Ok(await assign.HandleAsync(UserId, publicId, request, ct), "Assignee updated"));

    [Authorize(Policy = "WorkWrite")]
    [HttpDelete("{publicId:guid}")]
    public async Task<IActionResult> Delete(Guid publicId, DeleteTask delete, CancellationToken ct)
    {
        await delete.HandleAsync(UserId, publicId, ct);
        logger.LogInformation("Work item deleted: {PublicId}", publicId);
        return Ok(ApiResponse.OkMessage("Task deleted successfully"));
    }
}
