using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Ralphy.Api.Filters;
using Ralphy.Application.Common;
using Ralphy.Application.DTOs.Work.Labels;

namespace Ralphy.Api.Features.Work.Labels;

/// <summary>
/// Labels are workspace-wide, so any authenticated work user manages them.
/// Scoping them per user would let three people create "urgent" in three
/// colours and break cross-project filtering.
/// </summary>
[ApiController]
[Route("api/work/labels")]
[Authorize(Policy = "WorkRead")]
[EnableRateLimiting("work-api")]
[ValidateDto]
public class LabelsController : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(ListLabels list, CancellationToken ct) =>
        Ok(ApiResponse<IEnumerable<LabelDto>>.Ok(await list.HandleAsync(ct)));

    [Authorize(Policy = "WorkWrite")]
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] SaveLabelRequest request, CreateLabel create, CancellationToken ct) =>
        Ok(ApiResponse<LabelDto>.Created(await create.HandleAsync(request, ct), "Label created"));

    [Authorize(Policy = "WorkWrite")]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(
        int id, [FromBody] SaveLabelRequest request, UpdateLabel update, CancellationToken ct) =>
        Ok(ApiResponse<LabelDto>.Ok(await update.HandleAsync(id, request, ct), "Label updated"));

    [Authorize(Policy = "WorkWrite")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, DeleteLabel delete, CancellationToken ct)
    {
        await delete.HandleAsync(id, ct);
        return Ok(ApiResponse.OkMessage("Label deleted"));
    }
}
