using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Ralphy.Api.Filters;
using Ralphy.Api.Helpers;
using Ralphy.Application.Common;
using Ralphy.Domain.Enums;

namespace Ralphy.Api.Features.Work.Projects;

[ApiController]
[Route("api/work/projects")]
[Authorize(Policy = "WorkRead")]
[EnableRateLimiting("work-api")]
[ValidateDto]
public class ProjectsController(ILogger<ProjectsController> logger) : ControllerBase
{
    private int UserId => User.GetWorkUserId();

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] ProjectStatus? status, [FromQuery] string? search,
        ListProjects list, CancellationToken ct) =>
        Ok(ApiResponse<List<ProjectListItem>>.Ok(await list.HandleAsync(UserId, status, search, ct)));

    [HttpGet("{publicId:guid}")]
    public async Task<IActionResult> Get(Guid publicId, GetProject get, CancellationToken ct) =>
        Ok(ApiResponse<ProjectDetail>.Ok(await get.HandleAsync(UserId, publicId, ct)));

    [HttpGet("{publicId:guid}/timeline")]
    public async Task<IActionResult> Timeline(Guid publicId, GetTimeline get, CancellationToken ct) =>
        Ok(ApiResponse<ProjectTimeline>.Ok(await get.HandleAsync(UserId, publicId, ct)));

    [Authorize(Policy = "WorkWrite")]
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateProjectRequest request, CreateProject create, CancellationToken ct)
    {
        var project = await create.HandleAsync(UserId, request, ct);
        logger.LogInformation("Project created: {PublicId}", project.PublicId);
        return Ok(ApiResponse<ProjectDetail>.Created(project, "Project created successfully"));
    }

    [Authorize(Policy = "WorkWrite")]
    [HttpPut("{publicId:guid}")]
    public async Task<IActionResult> Update(
        Guid publicId, [FromBody] UpdateProjectRequest request, UpdateProject update, CancellationToken ct)
    {
        var project = await update.HandleAsync(UserId, publicId, request, ct);
        logger.LogInformation("Project updated: {PublicId}", publicId);
        return Ok(ApiResponse<ProjectDetail>.Ok(project, "Project updated successfully"));
    }

    [Authorize(Policy = "WorkWrite")]
    [HttpDelete("{publicId:guid}")]
    public async Task<IActionResult> Delete(Guid publicId, DeleteProject delete, CancellationToken ct)
    {
        await delete.HandleAsync(UserId, publicId, ct);
        logger.LogInformation("Project deleted: {PublicId}", publicId);
        return Ok(ApiResponse.OkMessage("Project deleted successfully"));
    }

    // ── membership ───────────────────────────────────────────────────

    [HttpGet("{publicId:guid}/members")]
    public async Task<IActionResult> GetMembers(Guid publicId, ListMembers list, CancellationToken ct) =>
        Ok(ApiResponse<List<MemberView>>.Ok(await list.HandleAsync(UserId, publicId, ct)));

    [Authorize(Policy = "WorkWrite")]
    [HttpPost("{publicId:guid}/members")]
    public async Task<IActionResult> AddMember(
        Guid publicId, [FromBody] AddMemberRequest request, AddMember add, CancellationToken ct)
    {
        var member = await add.HandleAsync(UserId, publicId, request, ct);
        logger.LogInformation("Member added to project {PublicId}", publicId);
        return Ok(ApiResponse<MemberView>.Created(member, "Member added"));
    }

    [Authorize(Policy = "WorkWrite")]
    [HttpPatch("{publicId:guid}/members/{userPublicId:guid}")]
    public async Task<IActionResult> ChangeMemberRole(
        Guid publicId, Guid userPublicId, [FromBody] ChangeMemberRoleRequest request,
        ChangeMemberRole change, CancellationToken ct) =>
        Ok(ApiResponse<MemberView>.Ok(
            await change.HandleAsync(UserId, publicId, userPublicId, request, ct), "Role updated"));

    [Authorize(Policy = "WorkWrite")]
    [HttpDelete("{publicId:guid}/members/{userPublicId:guid}")]
    public async Task<IActionResult> RemoveMember(
        Guid publicId, Guid userPublicId, RemoveMember remove, CancellationToken ct)
    {
        await remove.HandleAsync(UserId, publicId, userPublicId, ct);
        return Ok(ApiResponse.OkMessage("Member removed"));
    }
}
