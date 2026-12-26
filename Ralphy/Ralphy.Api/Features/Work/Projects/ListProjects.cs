using Microsoft.EntityFrameworkCore;
using Ralphy.Domain.Entities.Work;
using Ralphy.Domain.Enums;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Projects;

public class ListProjects(AppDbContext db)
{
    public Task<List<ProjectListItem>> HandleAsync(
        int userId, ProjectStatus? status, string? search, CancellationToken ct)
    {
        var projects = db.Projects.VisibleTo(userId);

        if (status is not null)
            projects = projects.Where(p => p.Status == status);

        if (!string.IsNullOrWhiteSpace(search))
            projects = Matching(projects, search.Trim());

        // The database does the counting, so no task is loaded for it.
        return projects
            .OrderBy(p => p.DisplayOrder)
            .ThenByDescending(p => p.CreatedAt)
            .Select(p => new ProjectListItem
            {
                PublicId = p.PublicId,
                Name = p.Name,
                Description = p.Description,
                ColorHex = p.ColorHex,
                Status = p.Status.ToString(),
                StartDate = p.StartDate,
                TargetEndDate = p.TargetEndDate,
                TotalItems = p.WorkItems.Count(w => w.Status != WorkItemStatus.Cancelled),
                CompletedItems = p.WorkItems.Count(w => w.Status == WorkItemStatus.Done),
                MyRole = p.Members.First(m => m.WorkUserId == userId).Role.ToString(),
            })
            .ToListAsync(ct);
    }

    /// <summary>ILike is Npgsql-only; SQLite (the test provider) needs the fallback.</summary>
    private IQueryable<Project> Matching(IQueryable<Project> projects, string search)
    {
        if (db.Database.IsNpgsql())
        {
            var term = $"%{search}%";
            return projects.Where(p => EF.Functions.ILike(p.Name, term)
                                    || EF.Functions.ILike(p.Description ?? "", term));
        }

        var lower = search.ToLower();
        return projects.Where(p => p.Name.ToLower().Contains(lower)
                                || (p.Description ?? "").ToLower().Contains(lower));
    }
}
