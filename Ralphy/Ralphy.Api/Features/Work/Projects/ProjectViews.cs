using Microsoft.EntityFrameworkCore;
using Ralphy.Domain.Entities.Work;
using Ralphy.Domain.Enums;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Projects;

public class ProjectListItem
{
    public Guid PublicId { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string? ColorHex { get; init; }
    public string Status { get; init; } = string.Empty;
    public DateOnly? StartDate { get; init; }
    public DateOnly? TargetEndDate { get; init; }
    public int TotalItems { get; init; }
    public int CompletedItems { get; init; }

    /// <summary>The caller's own role.</summary>
    public string MyRole { get; init; } = string.Empty;
}

public class ProjectDetail : ProjectListItem
{
    public DateOnly? ActualEndDate { get; init; }
    public Guid OwnerPublicId { get; init; }
    public string OwnerDisplayName { get; init; } = string.Empty;
    public List<MemberView> Members { get; init; } = [];
    public List<MilestoneView> Milestones { get; init; } = [];
}

public record MemberView(Guid UserPublicId, string DisplayName, string Role, bool IsOwner);

public record MilestoneView(Guid PublicId, string Name, DateOnly Date);

/// <summary>What the client is shown. Used by more than one handler, so it sits beside them.</summary>
internal static class ProjectViews
{
    public static async Task<ProjectDetail> ProjectDetailAsync(
        this AppDbContext db, int userId, Guid publicId, CancellationToken ct)
    {
        var project = await db.Projects.VisibleTo(userId)
            .Include(p => p.Owner)
            .Include(p => p.Members).ThenInclude(m => m.User)
            .Include(p => p.Milestones)
            .Include(p => p.WorkItems)
            .AsSplitQuery()
            .FirstOrDefaultAsync(p => p.PublicId == publicId, ct)
            ?? throw ProjectAccess.NotFound();

        return new ProjectDetail
        {
            PublicId = project.PublicId,
            Name = project.Name,
            Description = project.Description,
            ColorHex = project.ColorHex,
            Status = project.Status.ToString(),
            StartDate = project.StartDate,
            TargetEndDate = project.TargetEndDate,
            TotalItems = project.WorkItems.Count(w => w.Status != WorkItemStatus.Cancelled),
            CompletedItems = project.WorkItems.Count(w => w.Status == WorkItemStatus.Done),
            MyRole = project.Members.First(m => m.WorkUserId == userId).Role.ToString(),
            ActualEndDate = project.ActualEndDate,
            OwnerPublicId = project.Owner.PublicId,
            OwnerDisplayName = project.Owner.Username,
            Members = project.Members
                .Select(m => m.ToView(project))
                .OrderByDescending(m => m.IsOwner)
                .ThenBy(m => m.DisplayName)
                .ToList(),
            Milestones = project.Milestones.ToViews(),
        };
    }

    public static MemberView ToView(this ProjectMember member, Project project) => new(
        member.User.PublicId,
        member.User.Username,
        member.Role.ToString(),
        IsOwner: member.WorkUserId == project.OwnerUserId);

    public static List<MilestoneView> ToViews(this IEnumerable<Milestone> milestones) => milestones
        .OrderBy(m => m.Date)
        .Select(m => new MilestoneView(m.PublicId, m.Name, m.Date))
        .ToList();
}
